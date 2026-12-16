using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const float BillyFreeFpGunFov = 54f;
        const float BillyFreeFpGunFallbackScale = 1.18f;
        const float BillyRevolverWpnScale = 0.78f;
        const float RevolverInspectFallbackDur = 0.68f;
        const string BillyClickOnSfx = "Billy/billy_d_on";
        const string BillyClickOffSfx = "Billy/billy_d_off";
        const string RevolverHandsPrefabPath = "BillyFps/cs2_revolver_hands";
        const string GlovesPackPrefabPath = "BillyFps/cs2_gloves_pack";

        static readonly Vector3 BillyKnifeVmOffset = new Vector3(0.015f, 0.048f, -0.025f);
        static readonly Vector3 BillyRevolverVmOffset = new Vector3(0.024f, 0.022f, 0.012f);
        static readonly Quaternion BillyRevolverWpnLocalRot = Quaternion.Euler(0f, 90f, 90f);
        static readonly Vector3 BillyRevolverWpnLocalPos = BillyRevolverWpnLocalRot * new Vector3(0.0f, -0.021f, -0.026f);

        // NoirGunMatParams: x = metallic, y = smoothness, z = albedoBoost, w = rimStrength.
        static readonly Vector4 BillyGloveMatParams = new Vector4(0.10f, 0.44f, 1.32f, 0.28f);
        static readonly Vector4 BillyLightGloveMatParams = new Vector4(0.08f, 0.40f, 1.06f, 0.20f);
        static readonly Vector4 BillySportGloveMatParams = new Vector4(0.06f, 0.36f, 1.04f, 0.20f);
        static readonly Vector4 BillySpecialistDarkGloveMatParams = new Vector4(0.12f, 0.38f, 1.24f, 0.24f);
        static readonly Vector4 BillySpecialistLightGloveMatParams = new Vector4(0.10f, 0.40f, 1.08f, 0.22f);
        static readonly Vector4 BillyMotoGloveMatParams = new Vector4(0.16f, 0.54f, 1.06f, 0.28f);
        static readonly Vector4 BillyHandWrapMatParams = new Vector4(0.02f, 0.18f, 1.18f, 0.14f);
        static readonly Vector4 BillyBareArmMatParams = new Vector4(0.0f, 0.24f, 1.12f, 0.14f);
        static readonly Vector4 BillyKnifeBladeMatParams = new Vector4(0.84f, 0.78f, 1.22f, 0.42f);
        static readonly Vector4 BillyKnifeAnodizedMatParams = new Vector4(0.90f, 0.86f, 1.16f, 0.48f);
        static readonly Vector4 BillyKnifeLoreMatParams = new Vector4(0.85f, 0.76f, 1.12f, 0.42f);
        static readonly Vector4 BillyKnifeEnamelMatParams = new Vector4(0.42f, 0.62f, 1.15f, 0.30f);
        static readonly Vector4 BillyRevolverMatParams = new Vector4(0.60f, 0.56f, 0.96f, 0.22f);

        static readonly string[] KnifePrefabPaths =
        {
            "BillyFps/cs2_butterfly",
            "BillyFps/cs2_karambit",
            "BillyFps/cs2_m9",
            "BillyFps/cs2_talon",
            "BillyFps/cs2_skeleton",
            "BillyFps/cs2_bowie",
            "BillyFps/cs2_push",
        };

        static readonly string[] KnifeStyleTags =
        {
            "butterfly", "karambit", "m9", "talon", "skeleton", "bowie", "push",
        };

        static readonly string[] KnifeTexturePaths =
        {
            "BillyFps/Textures/knife_butterfly",
            "BillyFps/Textures/knife_karambit",
            "BillyFps/Textures/knife_m9",
            "BillyFps/Textures/knife_talon",
            "BillyFps/Textures/knife_skeleton",
            "BillyFps/Textures/knife_bowie",
            "BillyFps/Textures/knife_push",
        };

        static readonly string[] KnifeSkinTags =
        {
            null, "doppler_ruby", "doppler_sapphire", "gamma_doppler",
            "crimson_web", "lore", "fade", "marble_fade", "tiger_tooth",
        };

        static readonly string[] GloveSkinTags =
        {
            null, "black_tie", "king_snake", "imperial_plaid", "vice",
            "emerald_web", "fade", "moto_spearmint", "handwrap_slaughter",
        };

        static readonly string[][] KnifeInspectOrders =
        {
            new[] { "lookat01", "lookat02", "lookat03" }, // Butterfly
            new[] { "lookat01" },                         // Karambit
            new[] { "lookat02", "lookat01" },             // M9Bayonet
            new[] { "lookat02" },                         // Talon (always iconic finger-ring spin)
            new[] { "lookat02" },                         // Skeleton (always finger-hole spin)
            new[] { "lookat01" },                         // Bowie
            new[] { "lookat01" },                         // ShadowDaggers
        };

        enum BillyVmAction : byte { Idle, Draw, Inspect, Slash, Backstab, Shoot, Reload }
        enum RigSlotKind : byte { GloveLeft, GloveRight, BareArm, KnifeBlade }
        enum BillyGloveModel : byte { Slick = 0, Sporty = 1, Specialist = 2, Motorcycle = 3, HandWrap = 4 }

        const int BillyGloveModelCount = 5;

        static BillyGloveModel GloveModelFor(FirstPersonGloveSkin skin) => skin switch
        {
            FirstPersonGloveSkin.Vice => BillyGloveModel.Sporty,
            FirstPersonGloveSkin.EmeraldWeb or FirstPersonGloveSkin.Fade => BillyGloveModel.Specialist,
            FirstPersonGloveSkin.MotoSpearmint => BillyGloveModel.Motorcycle,
            FirstPersonGloveSkin.HandWrapsSlaughter => BillyGloveModel.HandWrap,
            _ => BillyGloveModel.Slick,
        };

        static Vector4 KnifeBladeMatParamsFor(FirstPersonKnifeSkin skin) => skin switch
        {
            FirstPersonKnifeSkin.Vanilla => BillyKnifeBladeMatParams,
            FirstPersonKnifeSkin.CrimsonWeb => BillyKnifeEnamelMatParams,
            FirstPersonKnifeSkin.Lore => BillyKnifeLoreMatParams,
            _ => BillyKnifeAnodizedMatParams,
        };

        static Vector4 GloveMatParamsFor(FirstPersonGloveSkin skin) => skin switch
        {
            FirstPersonGloveSkin.BlackTie or FirstPersonGloveSkin.KingSnake => BillyLightGloveMatParams,
            FirstPersonGloveSkin.Vice => BillySportGloveMatParams,
            FirstPersonGloveSkin.EmeraldWeb => BillySpecialistDarkGloveMatParams,
            FirstPersonGloveSkin.Fade => BillySpecialistLightGloveMatParams,
            FirstPersonGloveSkin.MotoSpearmint => BillyMotoGloveMatParams,
            FirstPersonGloveSkin.HandWrapsSlaughter => BillyHandWrapMatParams,
            _ => BillyGloveMatParams,
        };

        sealed class RigMeshSlot
        {
            public SkinnedMeshRenderer Smr;
            public Mesh Baked;
            public RigSlotKind[] SubmeshKinds;
            public Matrix4x4 LocalToRoot = Matrix4x4.identity;
        }

        sealed class GloveModelTemplate
        {
            public Mesh Mesh;
            public bool OwnsMesh;
            public string[] BoneNames;
            public string RootBoneName;
            public RigSlotKind[] SubmeshKinds;
        }

        sealed class RiggedViewmodelRig
        {
            public GameObject Root;
            public Animation Anim;
            public Transform WpnBone;
            public RigMeshSlot[] Slots;
            public string ActiveClip;
            public float ActiveSpeed = 1f;
            public BillyGloveModel ActiveGloveModel = BillyGloveModel.Slick;

            RigMeshSlot gloveSlot;
            Dictionary<string, Transform> bonesByName;
            AnimationState activeState;
            Transform[] trackedTransforms;
            Vector3[] lastBakedLocalPos;
            Quaternion[] lastBakedLocalRot;
            Vector3[] lastBakedLocalScale;
            bool isPaused;
            bool poseBakedOnce;
            bool poseDirty = true;
            string lastBakedClip;
            float lastBakedClipTime = float.NaN;
            float crossFadeRemaining;
            float lastSampleTime = -1f;
            BillyGloveModel lastBakedGloveModel = BillyGloveModel.Slick;

            public bool IsValid => Root != null && Anim != null && Slots != null && Slots.Length > 0;
            public bool HasClip(string clipName) => Anim != null && !string.IsNullOrEmpty(clipName) && Anim[clipName] != null;
            public float CurrentTime => activeState != null ? activeState.time : (Anim != null && !string.IsNullOrEmpty(ActiveClip) && Anim[ActiveClip] is AnimationState s ? s.time : 0f);
            public float CurrentLength => activeState != null ? activeState.length : (Anim != null && !string.IsNullOrEmpty(ActiveClip) && Anim[ActiveClip] is AnimationState s ? s.length : 0f);
            public float GetClipLength(string clipName) =>
                Anim != null && !string.IsNullOrEmpty(clipName) && Anim[clipName] is AnimationState s ? s.length : 0f;

            public void SetActive(bool active)
            {
                if (Root != null && Root.activeSelf != active)
                {
                    Root.SetActive(active);
                    if (active) poseDirty = true;
                }
            }

            public void SetPaused(bool paused)
            {
                isPaused = paused;
                var s = activeState ?? (Anim != null && !string.IsNullOrEmpty(ActiveClip) ? Anim[ActiveClip] : null);
                if (s != null) s.speed = paused ? 0f : ActiveSpeed;
            }

            public void SetCurrentTime(float time)
            {
                var s = activeState ?? (Anim != null && !string.IsNullOrEmpty(ActiveClip) ? Anim[ActiveClip] : null);
                if (s != null)
                {
                    s.time = time;
                    Anim.Sample();
                    poseDirty = true;
                }
            }

            public void ApplyGloveModel(BillyGloveModel model, BillyFpRigCache rigs)
            {
                if (ActiveGloveModel == model || gloveSlot == null || gloveSlot.Smr == null || rigs == null || bonesByName == null)
                    return;
                var template = rigs.GetGloveTemplate(model);
                if (template == null || template.Mesh == null || template.BoneNames == null || template.BoneNames.Length == 0)
                    return;

                bonesByName.TryGetValue("hand_R", out var handR);
                bonesByName.TryGetValue("hand_L", out var handL);
                Transform defaultFallback = handR != null ? handR : (handL != null ? handL : Root.transform);

                var mappedBones = new Transform[template.BoneNames.Length];
                for (int i = 0; i < template.BoneNames.Length; i++)
                {
                    string boneName = template.BoneNames[i];
                    if (!string.IsNullOrEmpty(boneName) && bonesByName.TryGetValue(boneName, out var found) && found != null)
                    {
                        mappedBones[i] = found;
                    }
                    else
                    {
                        bool isLeft = !string.IsNullOrEmpty(boneName)
                            && (boneName.EndsWith("_L", StringComparison.OrdinalIgnoreCase)
                                || boneName.IndexOf("_L_", StringComparison.OrdinalIgnoreCase) >= 0);
                        mappedBones[i] = isLeft && handL != null ? handL : defaultFallback;
                    }
                }

                Transform mappedRootBone = null;
                if (!string.IsNullOrEmpty(template.RootBoneName))
                    bonesByName.TryGetValue(template.RootBoneName, out mappedRootBone);
                if (mappedRootBone == null)
                    mappedRootBone = gloveSlot.Smr.rootBone != null ? gloveSlot.Smr.rootBone : defaultFallback;

                gloveSlot.Smr.sharedMesh = template.Mesh;
                gloveSlot.Smr.bones = mappedBones;
                gloveSlot.Smr.rootBone = mappedRootBone;
                gloveSlot.Smr.localBounds = template.Mesh.bounds;
                gloveSlot.SubmeshKinds = template.SubmeshKinds;
                ActiveGloveModel = model;
                poseDirty = true;
            }

            public void PlayClipSmooth(string baseClip, float fadeSec = 0.08f, float startTime = 0f, float speed = 1f)
            {
                if (Anim == null || string.IsNullOrEmpty(baseClip)) return;
                string target = baseClip;
                if (ActiveClip == baseClip && HasClip(baseClip + "_alt"))
                    target = baseClip + "_alt";
                if (!HasClip(target)) return;

                SetActive(true);
                var state = Anim[target];
                state.speed = isPaused ? 0f : speed;
                bool crossFaded = !(fadeSec <= 0.001f || ActiveClip == target);
                if (!crossFaded)
                {
                    Anim.Stop();
                    Anim.Play(target, PlayMode.StopAll);
                }
                else
                {
                    Anim.CrossFade(target, fadeSec, PlayMode.StopAll);
                }
                // Set time AFTER Play/CrossFade so Unity never resets a previously-stopped state back to 0.
                state.time = startTime;
                ActiveClip = target;
                ActiveSpeed = speed;
                activeState = state;
                crossFadeRemaining = crossFaded ? fadeSec + 0.06f : 0f;
                poseDirty = true;
                Anim.Sample();
            }

            public void PlayClip(string clipName, float fadeSec = 0.08f, float startTime = 0f, float speed = 1f, bool forceRestart = false)
            {
                if (Anim == null || string.IsNullOrEmpty(clipName)) return;
                var state = Anim[clipName];
                if (state == null) return;

                SetActive(true);
                bool sameClip = ActiveClip == clipName && Anim.IsPlaying(clipName);
                state.speed = isPaused ? 0f : speed;
                bool crossFaded = !(forceRestart || sameClip || fadeSec <= 0.001f);
                if (!crossFaded)
                {
                    Anim.Stop();
                    Anim.Play(clipName, PlayMode.StopAll);
                }
                else
                {
                    Anim.CrossFade(clipName, fadeSec, PlayMode.StopAll);
                }
                state.time = startTime;
                ActiveClip = clipName;
                ActiveSpeed = speed;
                activeState = state;
                crossFadeRemaining = crossFaded ? fadeSec + 0.06f : 0f;
                poseDirty = true;
                Anim.Sample();
            }

            bool HasAnyTransformChanged()
            {
                var trs = trackedTransforms;
                if (trs == null) return true;
                const float posScaleEpsSq = 1e-8f; // 0.1 mm
                const float rotDotThresh = 0.9999995f; // ~0.11 deg
                for (int i = 0; i < trs.Length; i++)
                {
                    var tr = trs[i];
                    if (tr == null) continue;
                    if ((tr.localPosition - lastBakedLocalPos[i]).sqrMagnitude > posScaleEpsSq) return true;
                    if (Mathf.Abs(Quaternion.Dot(tr.localRotation, lastBakedLocalRot[i])) < rotDotThresh) return true;
                    if ((tr.localScale - lastBakedLocalScale[i]).sqrMagnitude > posScaleEpsSq) return true;
                }
                return false;
            }

            void SnapshotTrackedTransforms()
            {
                var trs = trackedTransforms;
                if (trs == null) return;
                for (int i = 0; i < trs.Length; i++)
                {
                    var tr = trs[i];
                    if (tr == null) continue;
                    lastBakedLocalPos[i] = tr.localPosition;
                    lastBakedLocalRot[i] = tr.localRotation;
                    lastBakedLocalScale[i] = tr.localScale;
                }
            }

            public void BakeToParts(
                Matrix4x4 vmRootMatrix,
                Texture2D weaponTex, Vector4 weaponMatParams,
                Texture2D gloveLeft, Texture2D gloveRight, Vector4 gloveMatParams,
                Texture2D bareArm,
                List<HoverOutlineRenderFeature.NoirGunPart> outParts)
            {
                if (!IsValid || outParts == null || !Root.activeInHierarchy) return;

                float now = Time.time;
                if (lastSampleTime >= 0f && !isPaused && crossFadeRemaining > 0f)
                    crossFadeRemaining = Mathf.Max(0f, crossFadeRemaining - Mathf.Max(0f, now - lastSampleTime));
                lastSampleTime = now;

                var state = activeState ?? (!string.IsNullOrEmpty(ActiveClip) ? Anim[ActiveClip] : null);
                float effTime = 0f;
                if (state != null)
                {
                    float len = state.length;
                    effTime = len > 1e-4f
                        ? (state.wrapMode == WrapMode.Loop ? Mathf.Repeat(state.time, len) : Mathf.Clamp(state.time, 0f, len))
                        : 0f;
                }

                bool sameClipAndGlove = poseBakedOnce && !poseDirty && ActiveGloveModel == lastBakedGloveModel
                    && string.Equals(ActiveClip, lastBakedClip, StringComparison.Ordinal);
                bool canSkipSample = sameClipAndGlove
                    && (isPaused || (crossFadeRemaining <= 0f && Mathf.Abs(effTime - lastBakedClipTime) <= 1e-5f));

                if (!canSkipSample)
                {
                    Anim.Sample();
                    bool needBake = !poseBakedOnce || poseDirty || ActiveGloveModel != lastBakedGloveModel || HasAnyTransformChanged();
                    if (needBake)
                    {
                        SnapshotTrackedTransforms();
                        Matrix4x4 rootInv = Root.transform.worldToLocalMatrix;
                        for (int i = 0; i < Slots.Length; i++)
                        {
                            var slot = Slots[i];
                            if (slot.Smr == null || slot.Baked == null) continue;
                            slot.Smr.BakeMesh(slot.Baked, true);
                            slot.LocalToRoot = rootInv * slot.Smr.transform.localToWorldMatrix;
                        }
                        poseBakedOnce = true;
                        poseDirty = false;
                        lastBakedGloveModel = ActiveGloveModel;
                    }
                    lastBakedClip = ActiveClip;
                    lastBakedClipTime = effTime;
                }

                for (int i = 0; i < Slots.Length; i++)
                {
                    var slot = Slots[i];
                    if (slot.Smr == null || slot.Baked == null) continue;
                    Matrix4x4 partMat = vmRootMatrix * slot.LocalToRoot;
                    int subCount = Mathf.Max(1, slot.Baked.subMeshCount);
                    for (int s = 0; s < subCount; s++)
                    {
                        var kind = s < slot.SubmeshKinds.Length ? slot.SubmeshKinds[s] : slot.SubmeshKinds[slot.SubmeshKinds.Length - 1];
                        Texture2D tex;
                        Vector4 mp;
                        switch (kind)
                        {
                            case RigSlotKind.GloveLeft: tex = gloveLeft; mp = gloveMatParams; break;
                            case RigSlotKind.GloveRight: tex = gloveRight; mp = gloveMatParams; break;
                            case RigSlotKind.BareArm: tex = bareArm; mp = BillyBareArmMatParams; break;
                            default: tex = weaponTex; mp = weaponMatParams; break;
                        }
                        outParts.Add(new HoverOutlineRenderFeature.NoirGunPart
                        {
                            Mesh = slot.Baked,
                            Matrix = partMat,
                            Submesh = s,
                            Texture = tex,
                            MatParams = mp,
                        });
                    }
                }
            }

            public bool TryGetWpnLocalMatrix(out Matrix4x4 wpnPoseNoScale)
            {
                if (Root == null || WpnBone == null) { wpnPoseNoScale = Matrix4x4.identity; return false; }
                Vector3 pos = Root.transform.InverseTransformPoint(WpnBone.position);
                Quaternion rot = Quaternion.Inverse(Root.transform.rotation) * WpnBone.rotation;
                wpnPoseNoScale = Matrix4x4.TRS(pos, rot, Vector3.one);
                return true;
            }

            public void Dispose()
            {
                if (Slots != null)
                {
                    for (int i = 0; i < Slots.Length; i++) DestroyBakedMesh(ref Slots[i].Baked);
                    Slots = null;
                }
                gloveSlot = null;
                bonesByName = null;
                activeState = null;
                trackedTransforms = null;
                lastBakedLocalPos = null;
                lastBakedLocalRot = null;
                lastBakedLocalScale = null;
                poseBakedOnce = false;
                poseDirty = true;
                isPaused = false;
                lastBakedClip = null;
                lastBakedClipTime = float.NaN;
                crossFadeRemaining = 0f;
                lastSampleTime = -1f;
                if (Root != null)
                {
                    if (Application.isPlaying) Destroy(Root);
                    else DestroyImmediate(Root);
                    Root = null;
                }
                Anim = null;
                WpnBone = null;
                ActiveClip = null;
                ActiveGloveModel = BillyGloveModel.Slick;
            }

            public static RiggedViewmodelRig Load(string resourcePath)
            {
                var prefab = Resources.Load<GameObject>(resourcePath);
                if (prefab == null) return null;

                var root = Instantiate(prefab);
                root.name = "BillyFpRig_" + prefab.name;
                root.hideFlags = HideFlags.HideAndDontSave;
                root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                root.transform.localScale = Vector3.one;

                var anim = root.GetComponentInChildren<Animation>(true);
                if (anim == null)
                {
                    if (Application.isPlaying) Destroy(root); else DestroyImmediate(root);
                    return null;
                }

                anim.playAutomatically = false;
                anim.cullingType = AnimationCullingType.AlwaysAnimate;
                anim.animatePhysics = false;
                var inspectDupes = new List<(AnimationClip clip, string alias)>(3);
                foreach (AnimationState state in anim)
                {
                    if (state == null) continue;
                    state.wrapMode = string.Equals(state.name, "idle", StringComparison.OrdinalIgnoreCase)
                        ? WrapMode.Loop : WrapMode.ClampForever;
                    if (state.clip != null && state.name.StartsWith("lookat", StringComparison.OrdinalIgnoreCase))
                        inspectDupes.Add((state.clip, state.name + "_alt"));
                }
                for (int d = 0; d < inspectDupes.Count; d++)
                {
                    var (c, alias) = inspectDupes[d];
                    if (anim[alias] == null)
                    {
                        anim.AddClip(c, alias);
                        if (anim[alias] is AnimationState dupState) dupState.wrapMode = WrapMode.ClampForever;
                    }
                }

                var allTransforms = root.GetComponentsInChildren<Transform>(true);
                var bonesMap = new Dictionary<string, Transform>(allTransforms.Length, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < allTransforms.Length; i++)
                {
                    var tr = allTransforms[i];
                    if (tr != null && !string.IsNullOrEmpty(tr.name) && !bonesMap.ContainsKey(tr.name))
                        bonesMap[tr.name] = tr;
                }

                var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var slotList = new List<RigMeshSlot>(smrs.Length);
                RigMeshSlot foundGloveSlot = null;
                for (int i = 0; i < smrs.Length; i++)
                {
                    var smr = smrs[i];
                    if (smr == null || smr.sharedMesh == null) continue;
                    smr.enabled = false;
                    smr.updateWhenOffscreen = true;

                    var baked = new Mesh
                    {
                        name = "BillyFpBake_" + prefab.name + "_" + smr.name,
                        hideFlags = HideFlags.HideAndDontSave,
                    };
                    baked.MarkDynamic();

                    bool isWeaponSmr = smr.name.IndexOf("weapon", StringComparison.OrdinalIgnoreCase) >= 0;
                    var kinds = ClassifySmrSubmeshes(smr, isWeaponSmr);
                    var slot = new RigMeshSlot { Smr = smr, Baked = baked, SubmeshKinds = kinds };
                    slotList.Add(slot);
                    if (!isWeaponSmr && (foundGloveSlot == null || smr.name.IndexOf("glove", StringComparison.OrdinalIgnoreCase) >= 0))
                        foundGloveSlot = slot;
                }

                bonesMap.TryGetValue("wpn", out var wpnBone);
                var rig = new RiggedViewmodelRig
                {
                    Root = root,
                    Anim = anim,
                    WpnBone = wpnBone,
                    Slots = slotList.ToArray(),
                    gloveSlot = foundGloveSlot,
                    bonesByName = bonesMap,
                    trackedTransforms = allTransforms,
                    lastBakedLocalPos = new Vector3[allTransforms.Length],
                    lastBakedLocalRot = new Quaternion[allTransforms.Length],
                    lastBakedLocalScale = new Vector3[allTransforms.Length],
                    ActiveGloveModel = BillyGloveModel.Slick,
                };
                if (rig.HasClip("idle")) rig.PlayClip("idle", fadeSec: 0f, startTime: 0f, speed: 1f, forceRestart: true);
                rig.SetActive(false);
                return rig;
            }

            public static RigSlotKind[] ClassifySmrSubmeshes(SkinnedMeshRenderer smr, bool isWeaponSmr)
            {
                var sharedMats = smr.sharedMaterials;
                int subCount = Mathf.Max(1, Mathf.Max(smr.sharedMesh.subMeshCount, sharedMats != null ? sharedMats.Length : 1));
                var kinds = new RigSlotKind[subCount];
                for (int s = 0; s < subCount; s++)
                {
                    string matName = sharedMats != null && s < sharedMats.Length && sharedMats[s] != null
                        ? sharedMats[s].name : string.Empty;
                    kinds[s] = ClassifyRigSubmesh(matName, isWeaponSmr, s);
                }
                return kinds;
            }

            public static RigSlotKind ClassifyRigSubmesh(string matName, bool isWeaponSmr, int submeshIndex)
            {
                if (matName.IndexOf("glove_left", StringComparison.OrdinalIgnoreCase) >= 0) return RigSlotKind.GloveLeft;
                if (matName.IndexOf("glove_right", StringComparison.OrdinalIgnoreCase) >= 0) return RigSlotKind.GloveRight;
                if (matName.IndexOf("bare_arm", StringComparison.OrdinalIgnoreCase) >= 0) return RigSlotKind.BareArm;
                if (isWeaponSmr || matName.IndexOf("knife", StringComparison.OrdinalIgnoreCase) >= 0) return RigSlotKind.KnifeBlade;
                return submeshIndex == 0 ? RigSlotKind.GloveLeft : submeshIndex == 1 ? RigSlotKind.GloveRight : RigSlotKind.BareArm;
            }
        }

        sealed class BillyFpRigCache
        {
            public bool TexturesLoaded;
            public Texture2D GloveLeft, GloveRight, BareArm;
            public readonly Texture2D[] KnifeTextures = new Texture2D[KnifePrefabPaths.Length];
            readonly Texture2D[,] knifeSkinTextures = new Texture2D[KnifePrefabPaths.Length, KnifeSkinTags.Length];
            readonly bool[,] knifeSkinAttempted = new bool[KnifePrefabPaths.Length, KnifeSkinTags.Length];
            readonly Texture2D[] gloveSkinTextures = new Texture2D[GloveSkinTags.Length];
            readonly bool[] gloveSkinAttempted = new bool[GloveSkinTags.Length];
            readonly GloveModelTemplate[] gloveTemplates = new GloveModelTemplate[BillyGloveModelCount];
            bool glovesPackAttempted;
            public readonly RiggedViewmodelRig[] KnifeRigs = new RiggedViewmodelRig[KnifePrefabPaths.Length];
            public readonly bool[] KnifeAttempted = new bool[KnifePrefabPaths.Length];
            public RiggedViewmodelRig RevolverHandsRig;
            public bool RevolverAttempted;

            public static int StyleIndex(FirstPersonKnifeStyle style) =>
                (uint)style < (uint)KnifePrefabPaths.Length ? (int)style : 0;

            public void EnsureTextures()
            {
                if (TexturesLoaded) return;
                TexturesLoaded = true;
                GloveLeft = Resources.Load<Texture2D>("BillyFps/Textures/glove_slick_left");
                GloveRight = Resources.Load<Texture2D>("BillyFps/Textures/glove_slick_right");
                BareArm = Resources.Load<Texture2D>("BillyFps/Textures/bare_arm");
                for (int i = 0; i < KnifeTexturePaths.Length; i++)
                    KnifeTextures[i] = Resources.Load<Texture2D>(KnifeTexturePaths[i]);
            }

            public GloveModelTemplate GetGloveTemplate(BillyGloveModel model)
            {
                EnsureGlovesPack();
                int idx = (int)model;
                return (uint)idx < (uint)gloveTemplates.Length ? gloveTemplates[idx] : null;
            }

            public void PrewarmGlovesPack() => EnsureGlovesPack();

            void EnsureGlovesPack()
            {
                if (glovesPackAttempted) return;
                glovesPackAttempted = true;
                var packPrefab = Resources.Load<GameObject>(GlovesPackPrefabPath);
                if (packPrefab == null) return;

                var smrs = packPrefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Dictionary<string, Matrix4x4> slickBindposes = null;
                for (int i = 0; i < smrs.Length; i++)
                {
                    var smr = smrs[i];
                    if (smr == null || smr.sharedMesh == null) continue;
                    if (!TryParseGloveModelName(smr.name, out var m) || m != BillyGloveModel.Slick) continue;
                    var srcBones = smr.bones;
                    var srcBps = smr.sharedMesh.bindposes;
                    if (srcBones == null || srcBps == null) break;
                    int count = Mathf.Min(srcBones.Length, srcBps.Length);
                    slickBindposes = new Dictionary<string, Matrix4x4>(count, StringComparer.OrdinalIgnoreCase);
                    for (int b = 0; b < count; b++)
                        if (srcBones[b] != null && !string.IsNullOrEmpty(srcBones[b].name) && !slickBindposes.ContainsKey(srcBones[b].name))
                            slickBindposes[srcBones[b].name] = srcBps[b];
                    break;
                }

                for (int i = 0; i < smrs.Length; i++)
                {
                    var smr = smrs[i];
                    if (smr == null || smr.sharedMesh == null) continue;
                    if (!TryParseGloveModelName(smr.name, out var model)) continue;

                    var srcBones = smr.bones;
                    var boneNames = new string[srcBones != null ? srcBones.Length : 0];
                    for (int b = 0; b < boneNames.Length; b++)
                        boneNames[b] = srcBones[b] != null ? srcBones[b].name : string.Empty;

                    Mesh mesh = smr.sharedMesh;
                    bool ownsMesh = false;
                    // Non-Slick meshes in cs2_gloves_pack.fbx were exported with scale=(1,1,1) rot=(270,0,0)
                    // while vertices live in Gloves_slick's inch space, baking ~39.37x bindposes that blow up
                    // the gloves off-screen when mounted on the 0.0254-scaled knife/revolver SMRs.
                    if (model != BillyGloveModel.Slick && slickBindposes != null && NeedsGloveBindposeFix(mesh))
                    {
                        var origBps = mesh.bindposes;
                        var fixedBps = new Matrix4x4[origBps.Length];
                        for (int b = 0; b < origBps.Length; b++)
                        {
                            string bn = b < boneNames.Length ? boneNames[b] : string.Empty;
                            fixedBps[b] = !string.IsNullOrEmpty(bn) && slickBindposes.TryGetValue(bn, out var bp)
                                ? bp : origBps[b];
                        }
                        mesh = Instantiate(mesh);
                        mesh.name = smr.sharedMesh.name + "_NormalizedBp";
                        mesh.hideFlags = HideFlags.HideAndDontSave;
                        mesh.bindposes = fixedBps;
                        ownsMesh = true;
                    }

                    gloveTemplates[(int)model] = new GloveModelTemplate
                    {
                        Mesh = mesh,
                        OwnsMesh = ownsMesh,
                        BoneNames = boneNames,
                        RootBoneName = smr.rootBone != null ? smr.rootBone.name : string.Empty,
                        SubmeshKinds = RiggedViewmodelRig.ClassifySmrSubmeshes(smr, isWeaponSmr: false),
                    };
                }
            }

            static bool NeedsGloveBindposeFix(Mesh mesh)
            {
                if (mesh == null) return false;
                var bps = mesh.bindposes;
                if (bps == null || bps.Length == 0) return false;
                var bp0 = bps[0];
                float col0LenSq = bp0.m00 * bp0.m00 + bp0.m10 * bp0.m10 + bp0.m20 * bp0.m20;
                return col0LenSq > 4f;
            }

            static bool TryParseGloveModelName(string smrName, out BillyGloveModel model)
            {
                if (string.Equals(smrName, "Gloves_slick", StringComparison.OrdinalIgnoreCase)) { model = BillyGloveModel.Slick; return true; }
                if (string.Equals(smrName, "Gloves_sporty", StringComparison.OrdinalIgnoreCase)) { model = BillyGloveModel.Sporty; return true; }
                if (string.Equals(smrName, "Gloves_specialist", StringComparison.OrdinalIgnoreCase)) { model = BillyGloveModel.Specialist; return true; }
                if (string.Equals(smrName, "Gloves_motorcycle", StringComparison.OrdinalIgnoreCase)) { model = BillyGloveModel.Motorcycle; return true; }
                if (string.Equals(smrName, "Gloves_handwrap", StringComparison.OrdinalIgnoreCase)) { model = BillyGloveModel.HandWrap; return true; }
                model = BillyGloveModel.Slick;
                return false;
            }

            public Texture2D GetKnifeTexture(FirstPersonKnifeStyle style, FirstPersonKnifeSkin skin = FirstPersonKnifeSkin.Vanilla)
            {
                EnsureTextures();
                int sIdx = StyleIndex(style);
                int kIdx = (uint)skin < (uint)KnifeSkinTags.Length ? (int)skin : 0;
                if (kIdx == 0) return KnifeTextures[sIdx];
                if (!knifeSkinAttempted[sIdx, kIdx])
                {
                    knifeSkinAttempted[sIdx, kIdx] = true;
                    knifeSkinTextures[sIdx, kIdx] = Resources.Load<Texture2D>(
                        $"BillyFps/Textures/Skins/knife_{KnifeStyleTags[sIdx]}_{KnifeSkinTags[kIdx]}");
                }
                return knifeSkinTextures[sIdx, kIdx] != null ? knifeSkinTextures[sIdx, kIdx] : KnifeTextures[sIdx];
            }

            public void GetGloveTextures(FirstPersonGloveSkin skin, out Texture2D left, out Texture2D right)
            {
                EnsureTextures();
                int gIdx = (uint)skin < (uint)GloveSkinTags.Length ? (int)skin : 0;
                if (gIdx == 0) { left = GloveLeft; right = GloveRight; return; }
                if (!gloveSkinAttempted[gIdx])
                {
                    gloveSkinAttempted[gIdx] = true;
                    gloveSkinTextures[gIdx] = Resources.Load<Texture2D>($"BillyFps/Textures/Skins/glove_{GloveSkinTags[gIdx]}");
                }
                var tex = gloveSkinTextures[gIdx];
                left = tex != null ? tex : GloveLeft;
                right = tex != null ? tex : GloveRight;
            }

            public RiggedViewmodelRig GetKnifeRig(FirstPersonKnifeStyle style)
            {
                EnsureTextures();
                int idx = StyleIndex(style);
                if (!KnifeAttempted[idx])
                {
                    KnifeAttempted[idx] = true;
                    KnifeRigs[idx] = RiggedViewmodelRig.Load(KnifePrefabPaths[idx]);
                }
                return KnifeRigs[idx];
            }

            public RiggedViewmodelRig GetRevolverRig()
            {
                EnsureTextures();
                if (!RevolverAttempted)
                {
                    RevolverAttempted = true;
                    RevolverHandsRig = RiggedViewmodelRig.Load(RevolverHandsPrefabPath);
                }
                return RevolverHandsRig;
            }

            public void DeactivateAll(RiggedViewmodelRig keep = null)
            {
                for (int i = 0; i < KnifeRigs.Length; i++)
                    if (KnifeRigs[i] != null && KnifeRigs[i] != keep) KnifeRigs[i].SetActive(false);
                if (RevolverHandsRig != null && RevolverHandsRig != keep) RevolverHandsRig.SetActive(false);
            }

            public void Dispose()
            {
                for (int i = 0; i < KnifeRigs.Length; i++)
                {
                    KnifeRigs[i]?.Dispose();
                    KnifeRigs[i] = null;
                    KnifeAttempted[i] = false;
                }
                RevolverHandsRig?.Dispose();
                RevolverHandsRig = null;
                RevolverAttempted = false;
                glovesPackAttempted = false;
                for (int i = 0; i < gloveTemplates.Length; i++)
                {
                    var t = gloveTemplates[i];
                    if (t != null && t.OwnsMesh && t.Mesh != null)
                        DestroyBakedMesh(ref t.Mesh);
                }
                Array.Clear(gloveTemplates, 0, gloveTemplates.Length);
                TexturesLoaded = false;
                GloveLeft = GloveRight = BareArm = null;
                Array.Clear(KnifeTextures, 0, KnifeTextures.Length);
                Array.Clear(knifeSkinTextures, 0, knifeSkinTextures.Length);
                Array.Clear(knifeSkinAttempted, 0, knifeSkinAttempted.Length);
                Array.Clear(gloveSkinTextures, 0, gloveSkinTextures.Length);
                Array.Clear(gloveSkinAttempted, 0, gloveSkinAttempted.Length);
            }
        }

        static BillyFpRigCache billyFpRigs;

        static BillyFpRigCache EnsureBillyFpRigs() => billyFpRigs ?? (billyFpRigs = new BillyFpRigCache());
        static void DeactivateAllBillyViewmodelRigs() => billyFpRigs?.DeactivateAll(null);
        static void DisposeBillyKnifeAssets() { billyFpRigs?.Dispose(); billyFpRigs = null; }

        internal const int BillyFpPrewarmStageCount = 4;

        internal void PrewarmBillyFpRigStage(int stage)
        {
            switch (stage)
            {
                case 0:
                    PrewarmBillyGunMeshes();
                    break;
                case 1:
                {
                    var rigs = EnsureBillyFpRigs();
                    rigs.EnsureTextures();
                    rigs.GetKnifeTexture(GameSettings.Current.FirstPersonKnife, GameSettings.Current.FirstPersonKnifeSkin);
                    rigs.GetGloveTextures(GameSettings.Current.FirstPersonGloveSkin, out _, out _);
                    rigs.GetRevolverRig();
                    break;
                }
                case 2:
                {
                    var style = GameSettings.Current.FirstPersonKnife;
                    var skin = GameSettings.Current.FirstPersonKnifeSkin;
                    EnsureBillyFpRigs().GetKnifeRig(style);
                    GetOrBuildBilly3pKnifeMesh(style, out _, out _);
                    VfxPlayer.EnqueueMaterialWarmup(GetOrUpdateBilly3pKnifeMaterial(style, skin));
                    break;
                }
                case 3:
                {
                    var rigs = EnsureBillyFpRigs();
                    rigs.PrewarmGlovesPack();
                    var gloveModel = GloveModelFor(GameSettings.Current.FirstPersonGloveSkin);
                    if (gloveModel != BillyGloveModel.Slick)
                    {
                        rigs.RevolverHandsRig?.ApplyGloveModel(gloveModel, rigs);
                        int kIdx = BillyFpRigCache.StyleIndex(GameSettings.Current.FirstPersonKnife);
                        rigs.KnifeRigs[kIdx]?.ApplyGloveModel(gloveModel, rigs);
                    }
                    break;
                }
            }
        }

        static Matrix4x4 BuildBillyFpMotionMatrix(
            Vector3 baseOffset, float freeBlend, float phase, float swayX, float swayY,
            float walkBobPhase, float walkBobAmp, float jumpVelMps, float landingDip,
            Vector3 extraPos, Vector3 extraEuler)
        {
            float bobX = Mathf.Cos(walkBobPhase) * 0.0080f * walkBobAmp;
            float bobY = Mathf.Abs(Mathf.Sin(walkBobPhase)) * -0.0098f * walkBobAmp;
            float jumpLagY = Mathf.Clamp(-jumpVelMps * 0.0052f, -0.022f, 0.024f) - landingDip * 0.32f;
            float jumpLagPitch = Mathf.Clamp(-jumpVelMps * 0.80f, -4.2f, 5.2f) + landingDip * 22f;
            float entryDrop = (1f - freeBlend) * 0.22f;
            float entryPitch = (1f - freeBlend) * 32f;

            Vector3 pos = baseOffset + extraPos + new Vector3(
                swayX + Mathf.Sin(phase * 1.65f) * 0.0011f + bobX,
                swayY + Mathf.Sin(phase * 3.30f) * 0.0013f + bobY + jumpLagY - entryDrop,
                0f);
            Quaternion rot = Quaternion.Euler(
                entryPitch + jumpLagPitch + swayY * 185f + extraEuler.x,
                -swayX * 220f + extraEuler.y,
                -swayX * 320f + extraEuler.z);
            return Matrix4x4.TRS(pos, rot, Vector3.one);
        }

        Texture2D BuildBillyFpKnifeParts(
            FirstPersonKnifeStyle style, float freeBlend, float phase, float swayX, float swayY,
            float walkBobPhase, float walkBobAmp, float jumpVelMps, float landingDip,
            List<HoverOutlineRenderFeature.NoirGunPart> outParts)
        {
            var rigs = EnsureBillyFpRigs();
            var rig = rigs.GetKnifeRig(style);
            var knifeSkin = GameSettings.Current.FirstPersonKnifeSkin;
            var gloveSkin = GameSettings.Current.FirstPersonGloveSkin;
            Texture2D bladeTex = rigs.GetKnifeTexture(style, knifeSkin);
            if (freeBlend <= 0.04f || rig == null || !rig.IsValid || outParts == null) return bladeTex;

            rig.ApplyGloveModel(GloveModelFor(gloveSkin), rigs);
            rigs.GetGloveTextures(gloveSkin, out var gloveLeft, out var gloveRight);
            Matrix4x4 vmRoot = BuildBillyFpMotionMatrix(
                BillyKnifeVmOffset, freeBlend, phase, swayX, swayY,
                walkBobPhase, walkBobAmp, jumpVelMps, landingDip, Vector3.zero, Vector3.zero);
            rig.BakeToParts(vmRoot, bladeTex, KnifeBladeMatParamsFor(knifeSkin),
                gloveLeft, gloveRight, GloveMatParamsFor(gloveSkin), rigs.BareArm, outParts);
            return bladeTex;
        }

        bool TryBuildBillyFpRevolverHandsParts(
            BillyGunMeshCache gunCache, float freeBlend, List<HoverOutlineRenderFeature.NoirGunPart> outParts)
        {
            if (gunCache == null || gunCache.Gun == null || outParts == null) return false;
            var rigs = EnsureBillyFpRigs();
            var rig = rigs.GetRevolverRig();
            if (rig == null || !rig.IsValid || rig.WpnBone == null) return false;
            if (freeBlend <= 0.04f) return true;

            var st = billyComboState;
            var gloveSkin = GameSettings.Current.FirstPersonGloveSkin;
            rig.ApplyGloveModel(GloveModelFor(gloveSkin), rigs);
            rigs.GetGloveTextures(gloveSkin, out var gloveLeft, out var gloveRight);
            Vector3 extraPos = new Vector3(0f, st.RecoilKick * 0.004f, -st.RecoilKick * 0.012f);
            Vector3 extraEuler = new Vector3(-st.RecoilKick * 3.6f, 0f, st.RecoilRollKick * 2.2f);
            Matrix4x4 vmRoot = BuildBillyFpMotionMatrix(
                BillyRevolverVmOffset, freeBlend, st.Phase, st.SwayX, st.SwayY,
                st.WalkBobPhase, st.WalkBobAmp, st.JumpVelMps, st.LandingDip, extraPos, extraEuler);

            rig.BakeToParts(vmRoot, null, BillyKnifeBladeMatParams,
                gloveLeft, gloveRight, GloveMatParamsFor(gloveSkin), rigs.BareArm, outParts);
            if (!rig.TryGetWpnLocalMatrix(out Matrix4x4 wpnPose)) return false;

            Matrix4x4 gunRoot = vmRoot * wpnPose * Matrix4x4.TRS(
                BillyRevolverWpnLocalPos, BillyRevolverWpnLocalRot, Vector3.one * BillyRevolverWpnScale);
            EmitBillyThundererMeshes(gunCache, gunRoot, gunCache.BaseTex, BillyRevolverMatParams, outParts);
            return true;
        }
    }
}
