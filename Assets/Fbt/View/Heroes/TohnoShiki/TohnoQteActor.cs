using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    internal enum TohnoQteRigKind : byte
    {
        Tohno = 0,
        Nanaya = 1,
    }

    /// <summary>
    /// Isolated Mindscape actor wrapper for WC3-imported Tohno/Nanaya rigs:
    /// snapshots bone bind-pose transforms and restores them on hard clip switches so unkeyed bones never lag or detach,
    /// enforces glasses geosets on <c>toono_shiki2.fbx</c>, and manages clean <c>Fbt/ParticleModel</c> fade materials.
    /// </summary>
    internal sealed class TohnoQteActor
    {
        public GameObject Root;
        public GameObject Prefab;
        public TohnoQteRigKind RigKind;
        public Animation Anim;
        public Bodygroups Bodygroups;
        public Renderer[] Renderers;
        public Material[][] OpaqueMats;
        public Material[][] FadeMats;
        public Transform[] Bones;
        public Vector3[] RestPos;
        public Quaternion[] RestRot;
        public Vector3[] RestScale;
        public Vector3[] BlendFromPos;
        public Quaternion[] BlendFromRot;
        public Vector3[] BlendFromScale;
        public float BlendElapsed;
        public float BlendDuration;
        public bool HasPoseSampled;
        public Renderer GlassesOn;
        public Renderer GlassesOff;
        public Renderer GlassesProp;
        public Transform ChestBone;
        public Transform RightHandBone;
        public Transform HeadBone;
        public bool ManualClockMode;
        public bool CustomPoseActive;
        public bool UsingFade;
        public float AppliedAlpha = 1f;
        public string CurrentClip;
        public Vector3 WorldPos;
        public Vector3 LocalPos;
        public Vector3 VisualChestWorld;
        public Vector3 VisualHandWorld;
        public Vector3 VisualHeadWorld;

        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static Shader fadeShader;
        static MaterialPropertyBlock propBlock;

        public static TohnoQteActor Spawn(GameObject prefab, string name, TohnoQteRigKind rigKind, bool paused)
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
                anim.enabled = !paused;
            }

            // Clips baked by VmdlModelImporter emit 'Bodygroup' AnimationEvents on the Animation GameObject.
            var animHost = anim != null ? anim.gameObject : go;
            var bodygroups = animHost.GetComponent<Bodygroups>() ?? animHost.AddComponent<Bodygroups>();

            // Snapshot every bone's clean bind/rest transform so hard clip switches never leave unkeyed bones detached.
            var allBones = go.GetComponentsInChildren<Transform>(true);
            int boneCount = allBones.Length > 1 ? allBones.Length - 1 : 0;
            var bones = new Transform[boneCount];
            var rPos = new Vector3[boneCount];
            var rRot = new Quaternion[boneCount];
            var rScale = new Vector3[boneCount];
            Transform chestBone = null;
            Transform rightHandBone = null;
            Transform fallbackHandBone = null;
            Transform headBone = null;
            for (int i = 0; i < boneCount; i++)
            {
                var tr = allBones[i + 1];
                bones[i] = tr;
                rPos[i] = tr.localPosition;
                rRot[i] = tr.localRotation;
                rScale[i] = tr.localScale;
                string bn = tr.name.ToLowerInvariant();
                if (chestBone == null && bn.Contains("chest")) chestBone = tr;
                if (headBone == null && bn.Contains("head") && !bn.Contains("over")) headBone = tr;
                if (rightHandBone == null && (bn.Contains("right hand") || bn.Contains("weapon ref"))) rightHandBone = tr;
                if (fallbackHandBone == null && bn.Contains("hand")) fallbackHandBone = tr;
            }
            if (rightHandBone == null) rightHandBone = fallbackHandBone;

            var renderers = go.GetComponentsInChildren<Renderer>(true);
            var opaque = new Material[renderers.Length][];
            Renderer glassesOn = null;
            Renderer glassesOff = null;
            Renderer glassesProp = null;

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (r is SkinnedMeshRenderer smr)
                {
                    smr.updateWhenOffscreen = true;
                    smr.forceMatrixRecalculationPerRender = true;
                }
                opaque[i] = r.sharedMaterials;
                if (rigKind == TohnoQteRigKind.Tohno)
                {
                    if (r.name.IndexOf("Geoset_2", System.StringComparison.OrdinalIgnoreCase) >= 0) glassesOn = r;
                    else if (r.name.IndexOf("Geoset_4", System.StringComparison.OrdinalIgnoreCase) >= 0) glassesOff = r;
                    else if (r.name.IndexOf("Geoset_5", System.StringComparison.OrdinalIgnoreCase) >= 0) glassesProp = r;
                }
            }

            var actor = new TohnoQteActor
            {
                Root = go,
                Prefab = prefab,
                RigKind = rigKind,
                Anim = anim,
                Bodygroups = bodygroups,
                Renderers = renderers,
                OpaqueMats = opaque,
                Bones = bones,
                RestPos = rPos,
                RestRot = rRot,
                RestScale = rScale,
                BlendFromPos = new Vector3[boneCount],
                BlendFromRot = new Quaternion[boneCount],
                BlendFromScale = new Vector3[boneCount],
                GlassesOn = glassesOn,
                GlassesOff = glassesOff,
                GlassesProp = glassesProp,
                ChestBone = chestBone,
                RightHandBone = rightHandBone,
                HeadBone = headBone,
                WorldPos = TohnoQteArenaView.StageOrigin,
                VisualChestWorld = TohnoQteArenaView.StageOrigin + Vector3.up * 1.15f,
                VisualHandWorld = TohnoQteArenaView.StageOrigin + Vector3.up * 1.15f,
                VisualHeadWorld = TohnoQteArenaView.StageOrigin + Vector3.up * 1.56f,
            };
            actor.ApplyHeadGear(sealsRemoved: false);
            return actor;
        }

        public void RestoreRestPose()
        {
            if (Bones == null) return;
            for (int i = 0; i < Bones.Length; i++)
            {
                var b = Bones[i];
                if (b == null) continue;
                b.localPosition = RestPos[i];
                b.localRotation = RestRot[i];
                b.localScale = RestScale[i];
            }
        }

        public void ApplyHeadGear(bool sealsRemoved, bool allowMorphProp = false)
        {
            if (RigKind == TohnoQteRigKind.Tohno)
            {
                if (allowMorphProp && CurrentClip == "morph")
                {
                    float t = CurrentClipTime;
                    bool eyesRevealed = sealsRemoved || t >= 0.82f;
                    bool showHandGlasses = t >= 0.66f && t <= 1.08f;
                    if (GlassesOn != null) GlassesOn.enabled = !eyesRevealed;
                    if (GlassesOff != null) GlassesOff.enabled = eyesRevealed;
                    if (GlassesProp != null) GlassesProp.enabled = showHandGlasses;
                    return;
                }
                if (GlassesOn != null) GlassesOn.enabled = !sealsRemoved;
                if (GlassesOff != null) GlassesOff.enabled = sealsRemoved;
                if (GlassesProp != null) GlassesProp.enabled = false;
            }
        }

        public void SetPaused(bool paused)
        {
            if (Anim != null)
                Anim.enabled = !paused && !ManualClockMode;
        }

        public void StepPoseBlend(float dt)
        {
            if (dt > 0f && BlendDuration > 1e-4f && BlendElapsed < BlendDuration)
                BlendElapsed = Mathf.Min(BlendDuration, BlendElapsed + dt);
        }

        public void ResetPoseBlend()
        {
            BlendElapsed = 0f;
            BlendDuration = 0f;
            HasPoseSampled = false;
        }

        /// <summary>
        /// Deterministic single-clock choreography sampler: disables Unity's independent <see cref="Animation"/>
        /// timer, samples <paramref name="clip"/> at exact <paramref name="clipTime"/>, smoothly bone-crossfades
        /// across clip switches (<paramref name="blendSec"/>) so fighters never hard-snap like puppets,
        /// optionally cancels built-in WC3 horizontal root-bone drift so the actor's chest stays glued to exact
        /// <paramref name="localPos"/>, and updates live <see cref="VisualChestWorld"/>/<see cref="VisualHandWorld"/>.
        /// </summary>
        public void SampleChoreoPose(
            string clip,
            float clipTime,
            Vector3 localPos,
            Vector3 lookLocal,
            float pitchDeg = 0f,
            float rollDeg = 0f,
            bool wrapLoop = false,
            bool lockHorizontalRoot = true,
            bool sealsRemoved = false,
            bool allowMorphProp = false,
            float blendSec = 0.10f)
        {
            ManualClockMode = true;
            CustomPoseActive = false;
            if (Anim != null && Anim.enabled)
                Anim.enabled = false;

            LocalPos = localPos;
            WorldPos = TohnoQteArenaView.StageOrigin + localPos;
            if (Root == null) return;

            Root.transform.position = WorldPos;
            Vector3 dir = lookLocal - localPos;
            dir.y = 0f;
            Quaternion yaw = dir.sqrMagnitude > 1e-5f
                ? Quaternion.LookRotation(dir.normalized, Vector3.up)
                : Root.transform.rotation;
            Root.transform.rotation = (Mathf.Abs(pitchDeg) > 0.01f || Mathf.Abs(rollDeg) > 0.01f)
                ? yaw * Quaternion.Euler(pitchDeg, 0f, rollDeg)
                : yaw;

            if (Anim != null)
            {
                string resolved = ResolveClip(clip);
                if (!string.IsNullOrEmpty(resolved) && Anim[resolved] is AnimationState st)
                {
                    st.wrapMode = wrapLoop ? WrapMode.Loop : WrapMode.ClampForever;
                    if (CurrentClip != resolved || !Anim.IsPlaying(resolved))
                    {
                        if (HasPoseSampled && blendSec > 0.005f && Bones != null)
                        {
                            for (int i = 0; i < Bones.Length; i++)
                            {
                                var b = Bones[i];
                                if (b == null) continue;
                                BlendFromPos[i] = b.localPosition;
                                BlendFromRot[i] = b.localRotation;
                                BlendFromScale[i] = b.localScale;
                            }
                            BlendElapsed = 0f;
                            BlendDuration = blendSec;
                        }
                        else
                        {
                            BlendElapsed = 0f;
                            BlendDuration = 0f;
                        }
                        RestoreRestPose();
                        CurrentClip = resolved;
                        Anim.Play(resolved, PlayMode.StopAll);
                    }
                    float len = Mathf.Max(0.01f, st.length);
                    float sampledT = wrapLoop
                        ? Mathf.Repeat(Mathf.Max(0f, clipTime), len)
                        : Mathf.Clamp(clipTime, 0f, Mathf.Max(0f, len - 0.008f));
                    st.time = sampledT;
                    st.speed = 0f;
                    Anim.Sample();

                    if (BlendDuration > 1e-4f && BlendElapsed < BlendDuration && Bones != null)
                    {
                        float u = Mathf.Clamp01(BlendElapsed / BlendDuration);
                        float w = u * u * (3f - 2f * u);
                        for (int i = 0; i < Bones.Length; i++)
                        {
                            var b = Bones[i];
                            if (b == null) continue;
                            b.localPosition = Vector3.Lerp(BlendFromPos[i], b.localPosition, w);
                            b.localRotation = Quaternion.Slerp(BlendFromRot[i], b.localRotation, w);
                            b.localScale = Vector3.Lerp(BlendFromScale[i], b.localScale, w);
                        }
                    }

                    if (lockHorizontalRoot && ChestBone != null)
                    {
                        Vector3 chestNow = ChestBone.position;
                        Vector3 xzDrift = new Vector3(chestNow.x - WorldPos.x, 0f, chestNow.z - WorldPos.z);
                        if (xzDrift.sqrMagnitude > 1e-6f)
                            Root.transform.position -= xzDrift;
                    }

                    Bodygroups?.ApplyAt(st.clip, sampledT);
                    ApplyHeadGear(sealsRemoved, allowMorphProp);
                    HasPoseSampled = true;
                }
            }

            RefreshVisualAnchors();
        }

        public void RefreshVisualAnchors()
        {
            VisualChestWorld = ChestBone != null ? ChestBone.position : WorldPos + Vector3.up * 1.15f;
            VisualHandWorld = RightHandBone != null ? RightHandBone.position : VisualChestWorld;
            VisualHeadWorld = HeadBone != null ? HeadBone.position : WorldPos + Vector3.up * 1.56f;
        }

        public void CopyLiveBonesTo(Transform targetRoot)
        {
            if (targetRoot == null || Bones == null || Bones.Length == 0) return;
            var dst = targetRoot.GetComponentsInChildren<Transform>(true);
            int count = Mathf.Min(Bones.Length, dst.Length - 1);
            for (int i = 0; i < count; i++)
            {
                var s = Bones[i];
                var d = dst[i + 1];
                if (s == null || d == null) continue;
                d.localPosition = s.localPosition;
                d.localRotation = s.localRotation;
                d.localScale = s.localScale;
            }
        }

        public Vector3 GetLocalBonePos(Transform bone, float fallbackY = 1.15f)
        {
            return bone != null
                ? bone.position - TohnoQteArenaView.StageOrigin
                : LocalPos + Vector3.up * fallbackY;
        }

        public void SetPose(Vector3 localPos, Vector3 lookLocal)
        {
            LocalPos = localPos;
            WorldPos = TohnoQteArenaView.StageOrigin + localPos;
            if (Root == null) return;
            Root.transform.position = WorldPos;
            Vector3 dir = lookLocal - localPos;
            dir.y = 0f;
            if (dir.sqrMagnitude > 1e-5f)
                Root.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        public void SetPoseWithTilt(Vector3 localPos, Vector3 lookLocal, float pitchDeg, float rollDeg = 0f)
        {
            LocalPos = localPos;
            WorldPos = TohnoQteArenaView.StageOrigin + localPos;
            if (Root == null) return;
            Root.transform.position = WorldPos;
            Vector3 dir = lookLocal - localPos;
            dir.y = 0f;
            Quaternion yaw = dir.sqrMagnitude > 1e-5f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : Root.transform.rotation;
            Root.transform.rotation = yaw * Quaternion.Euler(pitchDeg, 0f, rollDeg);
        }

        public void SetClip(string clip, float rate, float startTime = 0f, WrapMode wrap = WrapMode.ClampForever,
            float fade = 0.04f, bool forceRestart = false, bool sealsRemoved = false, bool allowMorphProp = false)
        {
            if (Anim == null) return;
            string resolved = ResolveClip(clip);
            if (string.IsNullOrEmpty(resolved)) return;
            var st = Anim[resolved];
            if (st == null) return;
            st.wrapMode = wrap;
            if (forceRestart || CurrentClip != resolved || !Anim.IsPlaying(resolved))
            {
                bool useFade = fade > 0.001f && !forceRestart && !string.IsNullOrEmpty(CurrentClip) && CurrentClip != resolved && Anim.IsPlaying(CurrentClip);
                if (!useFade)
                    RestoreRestPose();
                CurrentClip = resolved;
                if (useFade)
                {
                    st.time = Mathf.Clamp(startTime, 0f, Mathf.Max(0f, st.length - 0.01f));
                    st.speed = rate;
                    Anim.CrossFade(resolved, fade, PlayMode.StopAll);
                }
                else
                {
                    Anim.Play(resolved, PlayMode.StopAll);
                    st.time = Mathf.Clamp(startTime, 0f, Mathf.Max(0f, st.length - 0.01f));
                    st.speed = rate;
                    Anim.Sample();
                }
                Bodygroups?.ApplyAt(st.clip, st.time);
                ApplyHeadGear(sealsRemoved, allowMorphProp);
            }
            else
            {
                st.speed = rate;
            }
        }

        public void SetFrozenPose(string clip, float timeSec, bool sealsRemoved)
        {
            if (Anim == null) return;
            string resolved = ResolveClip(clip);
            if (string.IsNullOrEmpty(resolved)) return;
            var st = Anim[resolved];
            if (st == null) return;
            st.wrapMode = WrapMode.ClampForever;
            if (CurrentClip != resolved || !Anim.IsPlaying(resolved))
            {
                RestoreRestPose();
                CurrentClip = resolved;
                Anim.Play(resolved, PlayMode.StopAll);
            }
            st.time = Mathf.Clamp(timeSec, 0f, Mathf.Max(0f, st.length - 0.01f));
            st.speed = 0f;
            Anim.Sample();
            Bodygroups?.ApplyAt(st.clip, st.time);
            ApplyHeadGear(sealsRemoved);
        }

        public void SetSpeed(float rate)
        {
            if (Anim == null || string.IsNullOrEmpty(CurrentClip)) return;
            if (Anim[CurrentClip] is AnimationState st)
                st.speed = rate;
        }

        public float CurrentClipTime =>
            Anim != null && !string.IsNullOrEmpty(CurrentClip) && Anim[CurrentClip] is AnimationState st ? st.time : 0f;

        string ResolveClip(string preferred)
        {
            if (Anim == null) return null;
            if (RigKind == TohnoQteRigKind.Nanaya && preferred == "walk" && Anim["walk"] == null && Anim["spell_slam_three"] != null)
                return "spell_slam_three";
            if (!string.IsNullOrEmpty(preferred) && Anim[preferred] != null) return preferred;
            if (Anim["stand_ready"] != null) return "stand_ready";
            if (Anim["stand"] != null) return "stand";
            if (Anim["attack_1"] != null) return "attack_1";
            return Anim.clip != null ? Anim.clip.name : null;
        }

        void EnsureFadeMaterials()
        {
            if (FadeMats != null || Renderers == null) return;
            if (fadeShader == null) fadeShader = Shader.Find("Fbt/ParticleModel");
            if (fadeShader == null) return;
            FadeMats = new Material[Renderers.Length][];
            for (int i = 0; i < Renderers.Length; i++)
            {
                var src = OpaqueMats[i];
                if (src == null) continue;
                var dst = new Material[src.Length];
                for (int m = 0; m < src.Length; m++)
                {
                    if (src[m] == null) continue;
                    var mat = VfxModelDrawer.CreateParticleModelMaterial(fadeShader, src[m], "TohnoQteFade ");
                    if (mat != null) mat.hideFlags = HideFlags.DontSave;
                    dst[m] = mat;
                }
                FadeMats[i] = dst;
            }
        }

        public void SetAlpha(float alpha, Color? tintOverride = null)
        {
            alpha = Mathf.Clamp01(alpha);
            AppliedAlpha = alpha;
            if (Root == null || Renderers == null) return;

            bool show = alpha > 0.01f;
            if (Root.activeSelf != show)
                Root.SetActive(show);
            if (!show) return;

            bool needFade = alpha < 0.99f || tintOverride.HasValue;
            if (needFade)
            {
                EnsureFadeMaterials();
                if (FadeMats != null)
                {
                    if (!UsingFade)
                    {
                        for (int i = 0; i < Renderers.Length; i++)
                            if (Renderers[i] != null && FadeMats[i] != null)
                                Renderers[i].sharedMaterials = FadeMats[i];
                        UsingFade = true;
                    }
                    propBlock ??= new MaterialPropertyBlock();
                    Color tint = tintOverride ?? Color.white;
                    for (int i = 0; i < Renderers.Length; i++)
                    {
                        var r = Renderers[i];
                        if (r == null) continue;
                        propBlock.Clear();
                        propBlock.SetColor(TintId, tint);
                        propBlock.SetColor(GlowColorId, tintOverride.HasValue ? tint * 0.45f : Color.black);
                        propBlock.SetFloat(AlphaId, alpha);
                        r.SetPropertyBlock(propBlock);
                    }
                }
            }
            else if (UsingFade)
            {
                for (int i = 0; i < Renderers.Length; i++)
                {
                    var r = Renderers[i];
                    if (r == null) continue;
                    if (OpaqueMats[i] != null)
                        r.sharedMaterials = OpaqueMats[i];
                    r.SetPropertyBlock(null);
                }
                UsingFade = false;
            }
        }

        public void Dispose(bool immediate)
        {
            if (FadeMats != null)
            {
                for (int i = 0; i < FadeMats.Length; i++)
                {
                    var arr = FadeMats[i];
                    if (arr == null) continue;
                    for (int m = 0; m < arr.Length; m++)
                        if (arr[m] != null) DestroyObj(arr[m], immediate);
                }
                FadeMats = null;
            }
            if (Root != null)
            {
                DestroyObj(Root, immediate);
                Root = null;
            }
        }

        static void DestroyObj(Object obj, bool immediate) => TohnoQteChoreographyShared.DestroyQteObj(obj, immediate);
    }
}
