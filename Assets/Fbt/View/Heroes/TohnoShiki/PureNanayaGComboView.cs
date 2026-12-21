using System.Collections.Generic;
using Fbt.Core;
using Fbt.Vfx;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Exact 1-to-1 presentation controller for Pure Nanaya Shiki's G counter combo (<c>pure_nanaya_combo</c>,
    /// WC3 <c>A0AW</c> / <c>Trig_QY_G2</c> + <c>Trig_QY_G2_Duang</c> — Kyokushi·Nanaya / 极死·七夜, <c>2.72 s</c>).
    /// Uses the authentic <c>nanaya shiki.mdx</c> (<c>e01N</c>) <c>SEQ[0]</c> backstep-spin-raise opener rendered
    /// with <c>qiye1.fbx</c>'s exact PBR material (<c>UnitScale = 0.74</c>, zero black backdrop), <c>qiye1.fbx</c>
    /// clones (<c>spell_slam_three</c>, upside-down <c>spell_channel_three</c> / <c>spell_channel_four</c> at Z=230,
    /// kneeling <c>spell_throw_six</c> + fading aerial ghost), exact WC3 MDX VFX, CameraMasks, and SFX.
    /// </summary>
    internal sealed class PureNanayaGComboView
    {
        const float Wc3ToMeters = PureNanayaCombo.Wc3ToSim * WorldScale.MetersPerUnit; // 0.0065 m/WC3u
        const float OpenerMdxUnitScale = 0.74f; // Verified millimeter match to qiye1.fbx standing height (1.905 m)

        const string MdxOpenerModel = AbilityVisual.PureNanayaOpenerModelMdx;
        const string MdxStanceFlash = AbilityVisual.PureNanayaStanceMdx;
        const string MdxThrowSlash = AbilityVisual.PureNanayaThrowSlashMdx;
        const string MdxHitSpark = "war3mapimported/qqqqq.mdx";
        const string MdxBloodSpray = "garena/blood_by_wood_effect_blood_biaoxue_2.mdx";
        const string MdxBloodBoom = "war3mapimported/blood-boom.mdx";
        const string MdxStarFlash = "war3mapimported/hero_skeletonking_n2s_e_star.mdx";
        const string MdxLandBurst = "war3mapimported/bbb.mdx";

        const string MaskDiagonalSlash = "Hud/CameraMasks/diagonal_slash_mask";
        const string MaskDreamFilter = "Hud/CameraMasks/dream_filter_mask";

        const string SfxStanceVoice = "TohnoShiki/Nanaya_Guse";
        const string SfxStanceFlash = "TohnoShiki/Kof-P";
        const string SfxOpenerVoice = "TohnoShiki/QY-G3";
        const string SfxKnifeThrow = "TohnoShiki/4D-Q";
        const string SfxLaunchWhoosh = "TohnoShiki/YY-F2";
        const string SfxImpactZq = "TohnoShiki/ZQ";
        const string SfxFinishBurst = "TohnoShiki/YY-F3";
        const string SfxFinishVoice = "TohnoShiki/QY-G4";
        const string SfxNeckSnap = "TohnoShiki/YUEYE-F22PX";
        const string SfxFlashExg = "TohnoShiki/YY-EXG";

        const string ClipThrowSlash = "spell_slam_three";     // WC3 qiye1 index 12 (1.000 s)
        const string ClipAerialHold = "spell_channel_three";  // WC3 qiye1 index 28 (upside-down shoulder press)
        const string ClipAerialSnap = "spell_channel_four";   // WC3 qiye1 index 29 (upside-down neck-snap twist)
        const string ClipLandPose = "spell_throw_six";        // WC3 qiye1 index 22 (ground kneeling landing)

        const float Cut1StartSec = (PureNanayaCombo.OpenerTicks + PureNanayaCombo.ThrowCutRelTicks) * Simulation.TickDt;   // 0.817 s
        const float Clone2FadeStartSec = (PureNanayaCombo.OpenerTicks + PureNanayaCombo.Clone2FadeRelTicks) * Simulation.TickDt; // 1.017 s
        const float Cut2StartSec = (PureNanayaCombo.OpenerTicks + PureNanayaCombo.ThrowSetupTicks) * Simulation.TickDt;    // 1.033 s
        const float NeckSnapStartSec = (PureNanayaCombo.OpenerTicks + PureNanayaCombo.ThrowSetupTicks + PureNanayaCombo.AerialHoldTicks) * Simulation.TickDt; // 1.717 s
        const float FlashSfxStartSec = NeckSnapStartSec + PureNanayaCombo.FlashSfxRelTicks * Simulation.TickDt;            // 2.017 s
        const float LandStartSec = NeckSnapStartSec + PureNanayaCombo.NeckSnapTicks * Simulation.TickDt;                   // 2.117 s

        // Exact WC3 fade durations: -10 / 0.02 s = 255 -> 0 in 0.51 s; aerial ghost 150 -> 0 by -5 / 0.02 s in 0.60 s.
        const float FadeFastDuration = 0.51f;
        const float AerialGhostStartAlpha = 150f / 255f;
        const float AerialGhostFadeDuration = 0.60f;

        static readonly Color SlashMagenta = new Color(1.00f, 0.00f, 1.00f, 1.00f);
        static readonly Color FlashRed75 = new Color(1.00f, 0.00f, 0.00f, 0.75f);
        static readonly Color FlashRedClear = new Color(0.00f, 0.00f, 0.00f, 0.00f);

        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");

        static MdxDefinition cachedOpenerDef;
        static bool openerDefAttempted;
        static MaterialPropertyBlock openerFadeBlock;

        /// <summary>
        /// Renders the exact <c>war3mapimported/nanaya shiki.mdx</c> (<c>e01N</c>) <c>SEQ[0]</c> backstep-spin-raise
        /// opener directly from <see cref="MdxInstance"/> onto a live URP <see cref="MeshRenderer"/> sharing
        /// <c>qiye1.fbx</c>'s exact PBR material (identical lighting, scale, and smooth <c>Fbt/ParticleModel</c> fade).
        /// </summary>
        sealed class OpenerMdxRig
        {
            public GameObject Root;
            Mesh mesh;
            MeshRenderer renderer;
            Material opaqueMat;
            Material fadeMat;
            MdxInstance instance;
            readonly List<Wc3DrawCommand> draws = new List<Wc3DrawCommand>(4);
            Wc3Vertex[] vertBuf = new Wc3Vertex[16384];
            Vector3[] meshVerts;
            Vector3[] meshNormals;
            Vector2[] meshUvs;
            int[] meshTris;
            float lastSampleTime = -1f;
            bool usingFade;
            float appliedAlpha = 1f;

            public static OpenerMdxRig Spawn(GameObject qiyePrefab)
            {
                var def = LoadOpenerDef();
                if (def == null) return null;

                Material srcMat = null;
                if (qiyePrefab != null)
                {
                    var smr = qiyePrefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    if (smr != null) srcMat = smr.sharedMaterial;
                }
                if (srcMat == null) return null;

                var go = new GameObject("PureNanayaG_OpenerE01N") { hideFlags = HideFlags.DontSave };
                var mf = go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();
                var m = new Mesh { name = "PureNanayaG_OpenerMesh", hideFlags = HideFlags.DontSave };
                m.MarkDynamic();
                mf.sharedMesh = m;
                mr.sharedMaterial = srcMat;

                var inst = new MdxInstance(def, 1) { UnitScale = OpenerMdxUnitScale };
                inst.SetSequence(0);

                return new OpenerMdxRig
                {
                    Root = go,
                    mesh = m,
                    renderer = mr,
                    opaqueMat = srcMat,
                    instance = inst,
                };
            }

            static MdxDefinition LoadOpenerDef()
            {
                if (!openerDefAttempted)
                {
                    openerDefAttempted = true;
                    string stem = MdxPath.StripExtension(MdxOpenerModel);
                    var ta = Resources.Load<TextAsset>($"wc3/{stem}.mdx") ?? Resources.Load<TextAsset>($"wc3/{stem}");
                    if (ta != null && ta.bytes != null && ta.bytes.Length > 0)
                        cachedOpenerDef = MdxDefinition.Parse(MdxOpenerModel, ta.bytes);
                }
                return cachedOpenerDef;
            }

            public void Sample(float sampleTime)
            {
                if (instance == null || mesh == null) return;
                sampleTime = Mathf.Clamp(sampleTime, 0f, 0.30f);
                if (Mathf.Abs(sampleTime - lastSampleTime) < 1e-4f)
                    return;

                if (lastSampleTime < 0f || sampleTime < lastSampleTime - 1e-4f)
                {
                    instance.Reset(1);
                    instance.UnitScale = OpenerMdxUnitScale;
                    instance.SetSequence(0);
                    if (sampleTime > 1e-5f) instance.Step(sampleTime);
                }
                else
                {
                    float delta = sampleTime - lastSampleTime;
                    if (delta > 1e-5f) instance.Step(delta);
                }
                lastSampleTime = sampleTime;

                draws.Clear();
                int vcount = 0;
                var rv = default(RenderView);
                instance.Fill(in rv, 1f, ref vertBuf, ref vcount, draws, false, false, false);

                int totalVerts = 0;
                for (int i = 0; i < draws.Count; i++)
                {
                    if (!draws[i].IsEmitter && draws[i].VertexCount >= 3)
                        totalVerts += draws[i].VertexCount;
                }
                if (totalVerts < 3) return;

                if (meshVerts == null || meshVerts.Length != totalVerts)
                {
                    meshVerts = new Vector3[totalVerts];
                    meshNormals = new Vector3[totalVerts];
                    meshUvs = new Vector2[totalVerts];
                    meshTris = new int[totalVerts];
                    for (int k = 0; k + 2 < totalVerts; k += 3)
                    {
                        meshTris[k] = k;
                        meshTris[k + 1] = k + 2;
                        meshTris[k + 2] = k + 1;
                    }
                }

                int dst = 0;
                for (int i = 0; i < draws.Count; i++)
                {
                    var d = draws[i];
                    if (d.IsEmitter || d.VertexCount < 3) continue;
                    for (int k = 0; k < d.VertexCount; k++)
                    {
                        var sv = vertBuf[d.VertexStart + k];
                        meshVerts[dst] = new Vector3(-sv.Position.Y * 0.01f, sv.Position.Z * 0.01f, sv.Position.X * 0.01f);
                        var n = new Vector3(-sv.Normal.Y, sv.Normal.Z, sv.Normal.X);
                        meshNormals[dst] = n.sqrMagnitude > 1e-6f ? n.normalized : Vector3.up;
                        meshUvs[dst] = new Vector2(sv.Uv.X, 1f - sv.Uv.Y);
                        dst++;
                    }
                }

                mesh.Clear();
                mesh.vertices = meshVerts;
                mesh.normals = meshNormals;
                mesh.uv = meshUvs;
                mesh.triangles = meshTris;
                mesh.RecalculateBounds();
            }

            public void SetAlpha(float alpha)
            {
                alpha = Mathf.Clamp01(alpha);
                if (Root == null || renderer == null) return;
                if (Mathf.Abs(alpha - appliedAlpha) < 0.004f) return;
                appliedAlpha = alpha;

                bool show = alpha > 0.01f;
                if (Root.activeSelf != show) Root.SetActive(show);
                if (!show) return;

                if (alpha < 0.985f)
                {
                    if (fadeMat == null)
                    {
                        var shader = ViewRuntimeUtils.ResolveShader(null, "Fbt/ParticleModel");
                        if (shader != null)
                        {
                            fadeMat = VfxModelDrawer.CreateParticleModelMaterial(shader, opaqueMat, "PureNanayaOpenerFade ");
                            if (fadeMat != null) fadeMat.hideFlags = HideFlags.DontSave;
                        }
                    }
                    if (fadeMat == null) return;
                    if (!usingFade)
                    {
                        usingFade = true;
                        renderer.sharedMaterial = fadeMat;
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                    }
                    if (openerFadeBlock == null) openerFadeBlock = new MaterialPropertyBlock();
                    openerFadeBlock.Clear();
                    openerFadeBlock.SetColor(TintId, Color.white);
                    openerFadeBlock.SetColor(GlowColorId, Color.clear);
                    openerFadeBlock.SetFloat(AlphaId, alpha);
                    renderer.SetPropertyBlock(openerFadeBlock);
                }
                else if (usingFade)
                {
                    usingFade = false;
                    renderer.SetPropertyBlock(null);
                    renderer.sharedMaterial = opaqueMat;
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                }
            }

            public void DestroyRig()
            {
                ViewRuntimeUtils.DestroySafe(ref fadeMat);
                ViewRuntimeUtils.DestroySafe(ref mesh);
                ViewRuntimeUtils.DestroySafe(ref Root);
                renderer = null;
                opaqueMat = null;
                instance = null;
                lastSampleTime = -1f;
                usingFade = false;
                appliedAlpha = 1f;
            }
        }

        readonly PureNanayaGComboCam camDirector = new PureNanayaGComboCam();

        OpenerMdxRig openerRig;
        TohnoComboCloneRig throwCloneRig;
        TohnoComboCloneRig aerialLandRig;
        TohnoComboCloneRig aerialGhostRig;
        TohnoComboCloneRig victimRig;

        string victimIdleClip;
        string victimHitClip;
        string victimDeathClip;
        int clonedVictimId = -1;

        bool active;
        bool ownsScreenFlash;

        bool cueOpenerFired;
        bool cueAerialCatchFired;
        bool cueNeckSnapFired;
        bool cueFlashSfxFired;
        bool cueLandFired;

        public bool HidesCasterMesh => active;

        public void Reset(bool destroyImmediate)
        {
            if (ownsScreenFlash)
            {
                ownsScreenFlash = false;
                GameHud.ClearScreenFlash();
            }
            DestroyClones();
            active = false;
            cueOpenerFired = false;
            cueAerialCatchFired = false;
            cueNeckSnapFired = false;
            cueFlashSfxFired = false;
            cueLandFired = false;
            camDirector.Reset();
        }

        public void OnPauseChanged(bool paused)
        {
            camDirector.SetPaused(paused);
        }

        public void OnModelSwapped(UnitViews owner, UnitViews.Entry prev, UnitViews.Entry next)
        {
            // Cutscene clones own independent qiye1 / nanaya shiki instances.
        }

        public void OnLateUpdate(UnitViews owner, UnitViews.Entry e, int entryIndex)
        {
            // All clone transforms and sampled poses are driven deterministically in Step().
        }

        public bool Step(
            UnitViews owner,
            UnitViews.Entry e,
            int entryIndex,
            Simulation drawnWorld,
            Unit unit,
            bool hidden,
            bool ownHeroUnit)
        {
            var combo = unit != null ? PureNanayaCombo.Of(unit) : null;
            if (combo == null || !combo.IsCutsceneStage || !unit.IsAlive)
            {
                if (active)
                    Reset(destroyImmediate: false);
                return false;
            }

            if (!active)
            {
                Reset(destroyImmediate: false);
                active = true;
            }

            float total = combo.TotalElapsed;
            var stage = combo.Stage;

            Vector3 groundCaster = WorldScale.ToWorld(combo.CasterAnchorPos);
            Vector3 groundVictim = WorldScale.ToWorld(combo.VictimPos);
            Vector3 groundLanding = WorldScale.ToWorld(combo.LandingPos);
            Vector3 fwd = ResolveFacing(combo);

            int viewerId = owner.ActiveOwnUnit != null ? owner.ActiveOwnUnit.Id : -1;
            bool isParticipant = ownHeroUnit || (viewerId >= 0 && viewerId == combo.VictimId);
            bool sceneVisible = isParticipant || !hidden;

            if (isParticipant)
                owner.HideCinematicChromeFor(unit.Id, hideBar: true, hideOutline: true);
            if (combo.VictimId >= 0)
            {
                owner.HideCinematicMeshFor(combo.VictimId);
                if (isParticipant)
                    owner.HideCinematicChromeFor(combo.VictimId, hideBar: true, hideOutline: true);
            }

            EnsureClones(owner, combo.VictimId);
            UpdateOpenerClone(groundCaster, fwd, total, stage, sceneVisible);
            UpdateThrowClone(groundCaster, fwd, total, stage, combo.PhaseFlags, sceneVisible);
            UpdateAerialAndLandingClones(groundVictim, groundLanding, fwd, total, stage, combo.StageElapsed, sceneVisible);
            UpdateVictimClone(groundVictim, fwd, total, stage, sceneVisible);

            TriggerTimelineCues(owner, unit, combo, groundCaster, groundVictim, groundLanding, fwd, total, sceneVisible, isParticipant);

            camDirector.QueueCamera(owner, combo, groundCaster, groundVictim, groundLanding, fwd, isParticipant);
            return true;
        }

        public void OnAbilityCue(UnitViews owner, UnitViews.Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (ev.SecondaryId == PureNanayaCombo.CueStanceStart)
            {
                if (!hidden && unit != null)
                {
                    Vector3 basePos = WorldScale.ToWorld(unit.Position);
                    Vector3 fwd = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                    if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                    else fwd.Normalize();
                    Vector3 left = new Vector3(-fwd.z, 0f, fwd.x);
                    Quaternion fwdRot = Quaternion.LookRotation(fwd, Vector3.up);
                    // Exact WC3 L134775-134783: BY_Wood_BaShenAn_JuQi_2_2 KOF super-flash beside caster (+90° left * 30u,
                    // SetUnitScale 0.20 -> fx.Scale = 0.20f preserves full-size PRE2 concentric rings while scaling geoset/spread;
                    // Z=100u on 249u WC3 qiye1 maps proportionally to 0.85m chest/waist height on 1.905m qiye1.fbx).
                    Vector3 fxPos = basePos + left * (30f * Wc3ToMeters) + Vector3.up * 0.85f;
                    var fx = owner.SpawnTimed(MdxStanceFlash, unit, -1, null, 0.85f, fxPos, fwdRot, destroyImmediate: false);
                    if (fx != null) fx.Scale = 0.20f;
                    Play2DOrPositional(owner, unit, SfxStanceVoice, basePos, own, 1.00f);
                    Play2DOrPositional(owner, unit, SfxStanceFlash, basePos, own, 0.90f);
                }
                return;
            }

            if (ev.SecondaryId == PureNanayaCombo.CueEnd && active)
                Reset(destroyImmediate: false);
        }

        void EnsureClones(UnitViews owner, int victimId)
        {
            var qiyePrefab = owner.ResolveTohnoShikiModel(1);
            if (openerRig == null)
                openerRig = OpenerMdxRig.Spawn(qiyePrefab);
            if (throwCloneRig == null)
                throwCloneRig = TohnoComboCloneRig.Spawn(qiyePrefab, "PureNanayaG_ThrowClone", isTohnoCaster: false);
            if (aerialLandRig == null)
                aerialLandRig = TohnoComboCloneRig.Spawn(qiyePrefab, "PureNanayaG_AerialLand", isTohnoCaster: false);
            if (aerialGhostRig == null)
                aerialGhostRig = TohnoComboCloneRig.Spawn(qiyePrefab, "PureNanayaG_AerialGhost", isTohnoCaster: false);

            if (victimId >= 0 && (victimRig == null || clonedVictimId != victimId))
            {
                victimRig?.DestroyRig();
                victimRig = null;
                clonedVictimId = victimId;
                var vPrefab = owner.GetUnitModelPrefab(victimId) ?? owner.ResolveTohnoShikiModel(0);
                victimRig = TohnoComboCloneRig.Spawn(vPrefab, "PureNanayaG_VictimClone", isTohnoCaster: false);
                victimIdleClip = null;
                victimHitClip = null;
                victimDeathClip = null;
                if (victimRig?.Anim != null)
                {
                    victimIdleClip = TohnoComboCloneRig.PickClip(victimRig.Anim, "stand", "stand_ready", "idle");
                    victimHitClip = TohnoComboCloneRig.PickClip(victimRig.Anim, "stand_hit", "stand_hit_1", "stand_hit_2", victimIdleClip);
                    victimDeathClip = TohnoComboCloneRig.PickClip(victimRig.Anim, "death", victimHitClip, victimIdleClip);
                }
            }
        }

        void UpdateOpenerClone(Vector3 groundCaster, Vector3 fwd, float total, PureNanayaComboStage stage, bool visible)
        {
            if (openerRig == null || openerRig.Root == null) return;
            float fadeElapsed = total - Cut1StartSec;
            float alpha = !visible ? 0f
                : (fadeElapsed <= 0f ? 1f : Mathf.Clamp01(1f - fadeElapsed / FadeFastDuration));
            if (alpha <= 0.01f)
            {
                openerRig.SetAlpha(0f);
                return;
            }
            openerRig.Root.transform.position = groundCaster;
            openerRig.Root.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
            // Exact WC3 L134846 + L134892: plays at 1.0x for 0.02 s, then 0.50x until 0.52 s (= 0.27 s), then frozen.
            float clamped = stage == PureNanayaComboStage.Opener ? Mathf.Min(total, 0.52f) : 0.52f;
            float animTime = clamped <= 0.02f ? clamped : 0.02f + (clamped - 0.02f) * 0.50f;
            openerRig.Sample(animTime);
            openerRig.SetAlpha(alpha);
        }

        void UpdateThrowClone(Vector3 groundCaster, Vector3 fwd, float total, PureNanayaComboStage stage, uint flags, bool visible)
        {
            if (throwCloneRig == null || throwCloneRig.Root == null) return;
            bool spawned = stage > PureNanayaComboStage.ThrowSetup
                || (stage == PureNanayaComboStage.ThrowSetup && (flags & PureNanayaCombo.FlagThrowCut) != 0);
            if (!visible || !spawned)
            {
                if (throwCloneRig.Root.activeSelf) throwCloneRig.Root.SetActive(false);
                return;
            }

            float fadeElapsed = total - Clone2FadeStartSec;
            float alpha = fadeElapsed <= 0f ? 1f : Mathf.Clamp01(1f - fadeElapsed / FadeFastDuration);
            if (alpha <= 0.01f)
            {
                throwCloneRig.SetAlpha(0f);
                return;
            }

            if (!throwCloneRig.Root.activeSelf) throwCloneRig.Root.SetActive(true);
            throwCloneRig.Root.transform.position = groundCaster;
            throwCloneRig.Root.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
            throwCloneRig.Sample(ClipThrowSlash, Mathf.Max(0f, total - Cut1StartSec));
            throwCloneRig.SetAlpha(alpha);
        }

        void UpdateAerialAndLandingClones(
            Vector3 groundVictim,
            Vector3 groundLanding,
            Vector3 fwd,
            float total,
            PureNanayaComboStage stage,
            float stageElapsed,
            bool visible)
        {
            Quaternion fwdRot = Quaternion.LookRotation(fwd, Vector3.up);
            Vector3 aerialPos = groundVictim + Vector3.up * (PureNanayaCombo.AerialHeightWc3 * Wc3ToMeters);

            if (aerialLandRig != null && aerialLandRig.Root != null)
            {
                bool showMain = visible && stage >= PureNanayaComboStage.AerialHold;
                if (aerialLandRig.Root.activeSelf != showMain) aerialLandRig.Root.SetActive(showMain);
                if (showMain)
                {
                    if (stage == PureNanayaComboStage.AerialHold)
                    {
                        aerialLandRig.Root.transform.position = aerialPos;
                        aerialLandRig.Root.transform.rotation = fwdRot;
                        aerialLandRig.Sample(ClipAerialHold, 0f);
                    }
                    else if (stage == PureNanayaComboStage.NeckSnap)
                    {
                        aerialLandRig.Root.transform.position = aerialPos;
                        aerialLandRig.Root.transform.rotation = fwdRot;
                        aerialLandRig.Sample(ClipAerialSnap, 0f);
                    }
                    else
                    {
                        aerialLandRig.Root.transform.position = groundLanding;
                        aerialLandRig.Root.transform.rotation = fwdRot;
                        aerialLandRig.Sample(ClipLandPose, Mathf.Max(0f, stageElapsed));
                    }
                    aerialLandRig.SetAlpha(1f);
                }
            }

            if (aerialGhostRig != null && aerialGhostRig.Root != null)
            {
                bool showGhost = visible && stage == PureNanayaComboStage.LandFinish;
                if (!showGhost)
                {
                    if (aerialGhostRig.Root.activeSelf) aerialGhostRig.Root.SetActive(false);
                }
                else
                {
                    float alpha = AerialGhostStartAlpha * Mathf.Clamp01(1f - stageElapsed / AerialGhostFadeDuration);
                    if (alpha <= 0.01f)
                    {
                        aerialGhostRig.SetAlpha(0f);
                    }
                    else
                    {
                        if (!aerialGhostRig.Root.activeSelf) aerialGhostRig.Root.SetActive(true);
                        aerialGhostRig.Root.transform.position = aerialPos;
                        aerialGhostRig.Root.transform.rotation = fwdRot;
                        aerialGhostRig.Sample(ClipAerialSnap, 0f);
                        aerialGhostRig.SetAlpha(alpha);
                    }
                }
            }
        }

        void UpdateVictimClone(Vector3 groundVictim, Vector3 fwd, float total, PureNanayaComboStage stage, bool visible)
        {
            if (victimRig == null || victimRig.Root == null) return;
            if (victimRig.Root.activeSelf != visible) victimRig.Root.SetActive(visible);
            if (!visible) return;

            victimRig.Root.transform.position = groundVictim;
            victimRig.Root.transform.rotation = Quaternion.LookRotation(-fwd, Vector3.up);

            if (stage < PureNanayaComboStage.AerialHold)
                victimRig.Sample(victimIdleClip, total % 1.0f);
            else if (stage == PureNanayaComboStage.AerialHold)
                // Exact WC3 L134963 + L135097: plays "stand hit" at 1.52 s and freezes timescale at 1.56 s (= 0.04 s).
                victimRig.Sample(victimHitClip, Mathf.Min(0.04f, Mathf.Max(0f, total - Cut2StartSec)));
            else
                victimRig.Sample(victimDeathClip, Mathf.Max(0f, total - NeckSnapStartSec));
        }

        void TriggerTimelineCues(
            UnitViews owner,
            Unit unit,
            PureNanayaCombo combo,
            Vector3 groundCaster,
            Vector3 groundVictim,
            Vector3 groundLanding,
            Vector3 fwd,
            float total,
            bool sceneVisible,
            bool isParticipant)
        {
            Quaternion fwdRot = Quaternion.LookRotation(fwd, Vector3.up);
            float baseAngleDeg = Mathf.Atan2(fwd.z, fwd.x) * Mathf.Rad2Deg;

            // 0.00 s: Opener voice QY-G3 + DiagonalSlash_mask red flash (war3map.j:135320, 135380).
            if (!cueOpenerFired)
            {
                cueOpenerFired = true;
                if (sceneVisible)
                    Play2DOrPositional(owner, unit, SfxOpenerVoice, groundCaster, isParticipant, 1.00f);
                if (isParticipant)
                {
                    ownsScreenFlash = true;
                    GameHud.TriggerScreenFlash(FlashRed75, FlashRedClear, 1.00f, MaskDiagonalSlash);
                }
            }

            // 1.04 s (WC3 1.52): Purple throw slash VFX + QQQQQ chest sparks + 4D-Q / YY-F2 / ZQ + red flash (war3map.j:134918-134974).
            if (!cueAerialCatchFired && (combo.Stage >= PureNanayaComboStage.AerialHold || total >= Cut2StartSec - 1e-4f))
            {
                cueAerialCatchFired = true;
                if (sceneVisible)
                {
                    Vector3 slashPos = groundCaster + fwd * (10f * Wc3ToMeters) + Vector3.up * (135f * Wc3ToMeters);
                    Quaternion slashRot = Wc3E01FRotation(baseAngleDeg + 180f, 180f);
                    var slash = owner.SpawnTimed(MdxThrowSlash, unit, -1, null, 0.60f, slashPos, slashRot, destroyImmediate: false);
                    if (slash != null)
                    {
                        slash.Scale = 1.75f;
                        slash.SetTint(SlashMagenta);
                    }
                    var spark = owner.SpawnTimed(MdxHitSpark, unit, -1, null, 1.00f, groundVictim + Vector3.up * 1.15f, fwdRot, destroyImmediate: false);
                    if (spark != null) spark.Scale = 1.00f;
                    Play2DOrPositional(owner, unit, SfxKnifeThrow, groundCaster, isParticipant, 0.95f);
                    Play2DOrPositional(owner, unit, SfxLaunchWhoosh, groundVictim, isParticipant, 0.95f);
                    Play2DOrPositional(owner, unit, SfxImpactZq, groundVictim, isParticipant, 0.95f);
                }
                if (isParticipant)
                {
                    ownsScreenFlash = true;
                    GameHud.TriggerScreenFlash(FlashRed75, FlashRedClear, 1.00f);
                }
            }

            // 1.72 s (WC3 2.20): Neck snap — blood spray + 3x blood-boom + star flash + YY-F3/QY-G4/YUEYE-F22PX + DreamFilter + shake (war3map.j:135010-135092).
            if (!cueNeckSnapFired && (combo.Stage >= PureNanayaComboStage.NeckSnap || total >= NeckSnapStartSec - 1e-4f))
            {
                cueNeckSnapFired = true;
                if (sceneVisible)
                {
                    // Exact WC3 L135042-135074: SetUnitScale (fx.Scale, not SetUniformScale) preserves crisp PRE2 quad
                    // sizes while scaling blood spread 2x/3x so death_cloud never floods the lens or buries the star/landing.
                    float yaw = fwdRot.eulerAngles.y;
                    var spray = owner.SpawnTimed(MdxBloodSpray, unit, -1, null, 2.20f, groundVictim + Vector3.up * (180f * Wc3ToMeters), fwdRot, destroyImmediate: false);
                    if (spray != null) spray.Scale = 2.00f;
                    var boom1 = owner.SpawnTimed(MdxBloodBoom, unit, -1, null, 3.00f, groundVictim, Quaternion.Euler(0f, yaw - 180f, 0f), destroyImmediate: false);
                    if (boom1 != null) boom1.Scale = 3.00f;
                    var boom2 = owner.SpawnTimed(MdxBloodBoom, unit, -1, null, 3.00f, groundVictim, Quaternion.Euler(0f, yaw - 90f, 0f), destroyImmediate: false);
                    if (boom2 != null) boom2.Scale = 3.00f;
                    var boom3 = owner.SpawnTimed(MdxBloodBoom, unit, -1, null, 3.00f, groundVictim, Quaternion.Euler(0f, yaw - 45f, 0f), destroyImmediate: false);
                    if (boom3 != null) boom3.Scale = 3.00f;
                    var star = owner.SpawnTimed(MdxStarFlash, unit, -1, null, 1.40f, groundVictim + Vector3.up * 1.15f, fwdRot, destroyImmediate: false);
                    if (star != null) star.Scale = 1.00f;
                    Play2DOrPositional(owner, unit, SfxFinishBurst, groundVictim, isParticipant, 1.00f);
                    Play2DOrPositional(owner, unit, SfxFinishVoice, groundVictim, isParticipant, 1.00f);
                    Play2DOrPositional(owner, unit, SfxNeckSnap, groundVictim, isParticipant, 0.95f);
                }
                if (isParticipant)
                {
                    ownsScreenFlash = true;
                    GameHud.TriggerScreenFlash(FlashRed75, FlashRedClear, 1.00f, MaskDreamFilter);
                    FollowCamera.Shake(3.8f, 0.50f);
                }
            }

            // 2.02 s (WC3 2.50): YY-EXG flash sound (war3map.j:135122).
            if (!cueFlashSfxFired && ((combo.PhaseFlags & PureNanayaCombo.FlagFlashSfx) != 0 || total >= FlashSfxStartSec - 1e-4f))
            {
                cueFlashSfxFired = true;
                if (sceneVisible)
                    Play2DOrPositional(owner, unit, SfxFlashExg, groundVictim, isParticipant, 0.95f);
            }

            // 2.12 s (WC3 2.60): Ground landing bbb.mdx burst at landing position (war3map.j:135156-135160; +0.04m clears uneven pavement).
            if (!cueLandFired && (combo.Stage >= PureNanayaComboStage.LandFinish || total >= LandStartSec - 1e-4f))
            {
                cueLandFired = true;
                if (sceneVisible)
                {
                    var landFx = owner.SpawnTimed(MdxLandBurst, unit, -1, null, 1.00f, groundLanding + Vector3.up * 0.04f, fwdRot, destroyImmediate: false);
                    if (landFx != null) landFx.Scale = 0.98f;
                }
            }
        }

        void DestroyClones()
        {
            openerRig?.DestroyRig();
            openerRig = null;
            throwCloneRig?.DestroyRig();
            throwCloneRig = null;
            aerialLandRig?.DestroyRig();
            aerialLandRig = null;
            aerialGhostRig?.DestroyRig();
            aerialGhostRig = null;
            victimRig?.DestroyRig();
            victimRig = null;
            victimIdleClip = null;
            victimHitClip = null;
            victimDeathClip = null;
            clonedVictimId = -1;
        }

        static Quaternion Wc3E01FRotation(float wc3YawDeg, float wc3PitchDeg) =>
            Quaternion.Euler(0f, 90f - wc3YawDeg, 0f) * Quaternion.Euler(-wc3PitchDeg, 0f, 0f);

        static Vector3 ResolveFacing(PureNanayaCombo combo)
        {
            var f = combo.FacingDir;
            var v = new Vector3(f.X, 0f, f.Y);
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
        }

        static void Play2DOrPositional(UnitViews owner, Unit unit, string clipPath, Vector3 worldPos, bool isParticipant, float volume)
        {
            owner.PlayPositionalSound(clipPath, worldPos, unit != null ? unit.TimeScale : 1f, unit != null ? unit.Id : -1,
                volumeScale: volume, spatial: !isParticipant, bypassEnvironmentMuffle: isParticipant);
        }
    }
}
