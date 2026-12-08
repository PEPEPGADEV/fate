using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        // Two-beat throw timing over LiShuwenR's 0.50s cast:
        //   0.00..0.72 frac (0.00..0.36s): wuerda 0.00->0.45s (left hand grabs glasses off face)
        //   0.72..1.00 frac (0.36..0.50s): zp2 0.08->0.20s (left arm whips forward to full extension lh.z=+0.65 at release)
        const float LiShuwenGlassesWhipFrac = 0.72f;
        const float LiShuwenGlassesWuerdaEndTime = 0.45f;
        const float LiShuwenGlassesZp2StartTime = 0.08f;
        const float LiShuwenGlassesZp2ReleaseTime = 0.20f;
        const float LiShuwenGlassesFlightHeight = 1.35f;
        const float LiShuwenGlassesFlightScale = 4.25f;
        const float LiShuwenGlassesHandScale = 1.35f;
        const float LiShuwenGlassesSpinDegPerSec = 900f;
        const float LiShuwenGlassesTiltUpDeg = -55f;
        const float LiShuwenGlassesTipOuter = 0.092f;
        const float LiShuwenGlassesTipInner = 0.068f;
        const float LiShuwenGlassesTipZ = 0.035f;

        static Mesh sharedLiShuwenGlassesMesh;
        static Material sharedLiShuwenGlassesMaterial;

        static void DisposeSharedLiShuwenGlassesAssets()
        {
            DestroyRuntimeObject(ref sharedLiShuwenGlassesMesh);
            DestroyRuntimeObject(ref sharedLiShuwenGlassesMaterial);
        }

        static void DestroyRuntimeObject<T>(ref T obj) where T : Object
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
            obj = null;
        }

        static bool EnsureSharedLiShuwenGlassesAssets(GameObject prefab)
        {
            if (sharedLiShuwenGlassesMesh != null && sharedLiShuwenGlassesMaterial != null)
                return true;
            if (prefab == null) return false;

            var temp = Instantiate(prefab);
            temp.SetActive(false);
            try
            {
                // Bake in pristine bind pose (no stand head turn) so left/right halves Geoset_5 & Geoset_48 are perfectly symmetric.
                var smrs = temp.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var combines = new List<CombineInstance>(2);
                var bakedMeshes = new List<Mesh>(2);
                Material sourceMat = null;
                var rootInv = temp.transform.worldToLocalMatrix;

                for (int i = 0; i < smrs.Length; i++)
                {
                    var smr = smrs[i];
                    if (smr == null || (smr.name != "Geoset_5" && smr.name != "Geoset_48")) continue;
                    var baked = new Mesh();
                    smr.BakeMesh(baked, useScale: true);
                    if (baked.vertexCount == 0)
                    {
                        DestroyImmediate(baked);
                        continue;
                    }
                    if (sourceMat == null) sourceMat = smr.sharedMaterial;
                    bakedMeshes.Add(baked);
                    combines.Add(new CombineInstance
                    {
                        mesh = baked,
                        transform = rootInv * smr.transform.localToWorldMatrix,
                    });
                }

                if (combines.Count == 0) return false;

                var combined = new Mesh { name = "LiShuwenGlassesRuntime" };
                combined.CombineMeshes(combines.ToArray(), mergeSubMeshes: true, useMatrices: true);
                for (int i = 0; i < bakedMeshes.Count; i++) DestroyImmediate(bakedMeshes[i]);

                // Recenter vertices around bounds center so spinning & hand attachment pivot cleanly.
                combined.RecalculateBounds();
                var center = combined.bounds.center;
                var verts = combined.vertices;
                for (int i = 0; i < verts.Length; i++) verts[i] -= center;
                combined.vertices = verts;
                combined.RecalculateBounds();
                combined.UploadMeshData(markNoLongerReadable: true);

                sharedLiShuwenGlassesMesh = combined;

                if (sourceMat != null)
                {
                    var mat = new Material(sourceMat) { name = "LiShuwenGlassesRuntimeMat" };
                    if (mat.HasProperty("_BaseMap") && mat.HasProperty("_EmissionMap"))
                        mat.SetTexture("_EmissionMap", mat.GetTexture("_BaseMap"));
                    if (mat.HasProperty("_EmissionColor"))
                    {
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", new Color(0.28f, 0.32f, 0.40f, 1f));
                    }
                    sharedLiShuwenGlassesMaterial = mat;
                }
                else
                {
                    var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
                    sharedLiShuwenGlassesMaterial = new Material(shader) { color = new Color(0.12f, 0.14f, 0.18f, 1f) };
                }

                return true;
            }
            finally
            {
                DestroyImmediate(temp);
            }
        }

        static GameObject CreateLiShuwenGlassesMeshObject(string goName, GameObject prefab)
        {
            if (!EnsureSharedLiShuwenGlassesAssets(prefab)) return null;
            var go = new GameObject(goName);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = sharedLiShuwenGlassesMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = sharedLiShuwenGlassesMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            return go;
        }

        static GameObject CreateLiShuwenFlyingGlassesRig(
            int unitId,
            GameObject prefab,
            out Transform spinPivot,
            out VfxPlayer.BladeRibbon ribbonLeft,
            out VfxPlayer.BladeRibbon ribbonRight)
        {
            spinPivot = null;
            ribbonLeft = null;
            ribbonRight = null;
            var meshGo = CreateLiShuwenGlassesMeshObject($"LiShuwenGlassesMesh {unitId}", prefab);
            if (meshGo == null) return null;

            var carrier = new GameObject($"LiShuwenFlyingGlasses {unitId}");
            meshGo.transform.SetParent(carrier.transform, false);
            meshGo.SetActive(true);
            spinPivot = meshGo.transform;

            // Two razor-thin translucent air-cut wisps attached to the spinning left/right rims of the sunglasses,
            // forming a subtle double-helix spin wake instead of a thick solid bar.
            ribbonLeft = AttachSpinTipRibbon(spinPivot, "LeftTip", -LiShuwenGlassesTipInner, -LiShuwenGlassesTipOuter);
            ribbonRight = AttachSpinTipRibbon(spinPivot, "RightTip", LiShuwenGlassesTipInner, LiShuwenGlassesTipOuter);

            carrier.SetActive(false);
            return carrier;
        }

        static VfxPlayer.BladeRibbon AttachSpinTipRibbon(Transform spinPivot, string prefix, float innerX, float outerX)
        {
            var a = new GameObject(prefix + "In").transform;
            var b = new GameObject(prefix + "Out").transform;
            a.SetParent(spinPivot, false);
            b.SetParent(spinPivot, false);
            a.localPosition = new Vector3(innerX, 0f, LiShuwenGlassesTipZ);
            b.localPosition = new Vector3(outerX, 0f, LiShuwenGlassesTipZ);
            var r = VfxPlayer.CreateBladeRibbon(
                a, b,
                texturePath: "textures/ribbonblur1",
                lifeSpan: 0.13f,
                emissionRate: 120f,
                alpha: 0.22f,
                baseLerp: 0f,
                tipLerp: 1f);
            if (r != null) r.Emitting = false;
            return r;
        }

        static void EnsureLiShuwenGlassesBindings(Entry e, LiShuwenLoadoutView lv)
        {
            if (lv.GlassesBindingsSearched) return;
            lv.GlassesBindingsSearched = true;
            if (e.Renderers != null)
            {
                var face = new List<Renderer>(2);
                var pocket = new List<Renderer>(3);
                for (int i = 0; i < e.Renderers.Length; i++)
                {
                    var rend = e.Renderers[i];
                    if (rend == null) continue;
                    if (rend.name == "Geoset_5" || rend.name == "Geoset_48")
                        face.Add(rend);
                    else if (rend.name == "Geoset_1" || rend.name == "Geoset_40" || rend.name == "Geoset_89")
                        pocket.Add(rend);
                }
                if (face.Count > 0) lv.FaceGlassesRenderers = face.ToArray();
                if (pocket.Count > 0) lv.PocketGlassesRenderers = pocket.ToArray();
            }
            if (e.Transform != null)
            {
                var trs = e.Transform.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < trs.Length; i++)
                {
                    if (trs[i].name == "Hand Left Ref") { lv.LeftHandBone = trs[i]; break; }
                    if (trs[i].name == "Bip001 L Hand" && lv.LeftHandBone == null) lv.LeftHandBone = trs[i];
                }
            }
        }

        static void SyncLiShuwenGlassesRenderers(Entry e, Unit unit)
        {
            if (!(e.LoadoutView is LiShuwenLoadoutView lv)) return;
            bool showFace = !e.MeshHidden && !lv.HideFaceGlasses;
            bool showPocket = !e.MeshHidden && !lv.HidePocketGlasses;
            if (lv.FaceGlassesRenderers != null)
                for (int i = 0; i < lv.FaceGlassesRenderers.Length; i++)
                    if (lv.FaceGlassesRenderers[i] != null && lv.FaceGlassesRenderers[i].enabled != showFace)
                        lv.FaceGlassesRenderers[i].enabled = showFace;
            if (lv.PocketGlassesRenderers != null)
                for (int i = 0; i < lv.PocketGlassesRenderers.Length; i++)
                    if (lv.PocketGlassesRenderers[i] != null && lv.PocketGlassesRenderers[i].enabled != showPocket)
                        lv.PocketGlassesRenderers[i].enabled = showPocket;
        }

        bool ShowLiShuwenGlassesThrow(
            Entry e,
            LiShuwenLoadoutView lv,
            Simulation drawnWorld,
            Unit unit,
            LiShuwenR r,
            bool usePredicted,
            bool hidden,
            Unit viewer,
            float interpT)
        {
            EnsureLiShuwenGlassesBindings(e, lv);

            bool castingThrow = unit.IsAlive && r.IsCastingGlassesThrow(unit);
            bool inWhipBeat = false;
            bool acting = false;

            if (castingThrow)
            {
                float total = r.CastTimeFor(unit);
                float frac = total > 1e-4f ? Mathf.Clamp01(1f - unit.CastRemaining / total) : 1f;
                if (frac < LiShuwenGlassesWhipFrac)
                {
                    lv.GlassesThrowWhipStarted = false;
                    // Pace wuerda so 0.45s (glasses pulled off face, still in left hand) aligns with the start of Beat 2.
                    float beat1Dur = Mathf.Max(0.05f, total * LiShuwenGlassesWhipFrac);
                    float wuerdaRate = LiShuwenGlassesWuerdaEndTime / beat1Dur;
                    if (!hidden && e.Animation != null && e.Animation["wuerda"] is AnimationState ws)
                    {
                        if (e.Clip != "wuerda")
                            PlayFromStart(e, "wuerda", wuerdaRate * unit.TimeScale, unit.TimeScale);
                        else
                            ws.speed = wuerdaRate * unit.TimeScale;
                        e.ActionBaseRate = wuerdaRate;
                        e.ActionRemaining = unit.CastRemaining + 0.16f;
                    }
                    acting = true;
                }
                else
                {
                    inWhipBeat = true;
                    if (!lv.GlassesThrowWhipStarted)
                    {
                        lv.GlassesThrowWhipStarted = true;
                        if (!hidden && e.Animation != null && e.Animation["zp2"] is AnimationState zs)
                        {
                            float remain = Mathf.Max(0.05f, unit.CastRemaining);
                            float rate = (LiShuwenGlassesZp2ReleaseTime - LiShuwenGlassesZp2StartTime) / remain;
                            zs.speed = rate * unit.TimeScale;
                            zs.time = LiShuwenGlassesZp2StartTime;
                            e.Bodygroups?.ApplyAt(zs.clip, LiShuwenGlassesZp2StartTime);
                            e.Animation.CrossFade("zp2", ViewClock.ScaledCrossFade(0.04f, unit.TimeScale));
                            e.Clip = "zp2";
                            e.ActionBaseRate = rate;
                            e.ActionRemaining = remain + 0.16f;
                            e.PlayOutRate = 1.25f;
                        }
                    }
                    else if (!hidden && e.Animation != null && e.Clip == "zp2" && e.Animation["zp2"] is AnimationState zs)
                    {
                        zs.speed = e.ActionBaseRate * unit.TimeScale;
                    }
                    acting = true;
                }
            }
            else
            {
                lv.GlassesThrowWhipStarted = false;
            }

            if (r.GlassesThrowSeq == 0 || (!usePredicted && r.GlassesThrowSeq < lv.SeenGlassesThrowSeq))
                lv.SeenGlassesThrowSeq = r.GlassesThrowSeq;
            if (r.GlassesThrowSeq > lv.SeenGlassesThrowSeq)
            {
                lv.SeenGlassesThrowSeq = r.GlassesThrowSeq;
                if (!hidden && unit.IsAlive)
                {
                    PlaySound(e, LiShuwenFProcSound, 0.85f);
                    if (e.Animation != null && e.Clip == "zp2" && e.Animation["zp2"] is AnimationState zs)
                    {
                        float followScale = r.GlassesSpeedMultiplier;
                        e.ActionBaseRate = 1.25f * followScale;
                        zs.speed = e.ActionBaseRate * unit.TimeScale;
                        e.ActionRemaining = 0.14f / followScale;
                        e.PlayOutRate = 1.25f * followScale;
                    }
                }
            }

            // Locate active flying glasses projectile
            Projectile proj = null;
            if (r.ActiveProjectileId >= 0)
            {
                var list = drawnWorld.Projectiles;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].Id == r.ActiveProjectileId)
                    {
                        proj = list[i];
                        break;
                    }
                }
            }

            // Hide face/pocket glasses on Li Shuwen's rig while whipping or while glasses are in flight
            lv.HideFaceGlasses = inWhipBeat || proj != null;
            lv.HidePocketGlasses = castingThrow || proj != null;
            SyncLiShuwenGlassesRenderers(e, unit);

            // Show 3D glasses in left hand during Beat 2 whip right before release
            bool showHandGlasses = inWhipBeat && !hidden && !e.MeshHidden && lv.LeftHandBone != null;
            if (showHandGlasses)
            {
                if (lv.HandGlasses == null)
                {
                    var prefab = e.ModelPrefab != null ? e.ModelPrefab : (liShuwenModel != null ? liShuwenModel : unitModel);
                    lv.HandGlasses = CreateLiShuwenGlassesMeshObject($"LiShuwenHandGlasses {unit.Id}", prefab);
                }
                if (lv.HandGlasses != null)
                {
                    if (!lv.HandGlasses.activeSelf) lv.HandGlasses.SetActive(true);
                    lv.HandGlasses.transform.position = lv.LeftHandBone.position;
                    lv.HandGlasses.transform.rotation = e.Transform != null ? e.Transform.rotation : lv.LeftHandBone.rotation;
                    lv.HandGlasses.transform.localScale = Vector3.one * LiShuwenGlassesHandScale;
                }
            }
            else if (lv.HandGlasses != null && lv.HandGlasses.activeSelf)
            {
                lv.HandGlasses.SetActive(false);
            }

            // Render spinning 3D sunglasses projectile in flight with soft additive WC3 ribbon wake
            bool showFlying = false;
            if (proj != null)
            {
                float scale = unit.TimeScale * proj.Clock.Scale;
                float tick = Simulation.TickDt * scale;
                bool ownProj = boundClient != null && IsLocalOwned(drawnWorld, drawnWorld.GetUnit(proj.SourceId), boundClient.OwnUnitId);
                var simPos = SampleTrackedProjectileSimPos(proj, drawnWorld, interpT, ownProj, out _, out _);
                bool projVisible = viewer == null || proj.Team == viewer.Team || IsPointVisible(simPos);
                if (projVisible)
                {
                    if (lv.FlyingGlasses == null)
                    {
                        var prefab = e.ModelPrefab != null ? e.ModelPrefab : (liShuwenModel != null ? liShuwenModel : unitModel);
                        lv.FlyingGlasses = CreateLiShuwenFlyingGlassesRig(unit.Id, prefab,
                            out lv.FlyingGlassesSpinPivot, out lv.FlyingGlassesRibbonLeft, out lv.FlyingGlassesRibbonRight);
                    }
                    if (lv.FlyingGlasses != null)
                    {
                        float groundY = SampleGroundY(simPos, proj.Direction);
                        var worldPos = WorldScale.ToWorldFlat(simPos) + Vector3.up * (groundY + LiShuwenGlassesFlightHeight);
                        var dir3 = new Vector3(proj.Direction.X, 0f, proj.Direction.Y);
                        var baseRot = dir3.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir3) : Quaternion.identity;
                        float spinDeg = (proj.Elapsed + tick * interpT) * LiShuwenGlassesSpinDegPerSec;

                        bool justActivated = !lv.FlyingGlasses.activeSelf || lv.LastFlyingProjectileId != proj.Id;
                        lv.FlyingGlasses.transform.SetPositionAndRotation(worldPos, baseRot);
                        if (lv.FlyingGlassesSpinPivot != null)
                        {
                            // Tilt lenses upward toward top-down camera while spinning so the frames stay clearly readable at every angle.
                            lv.FlyingGlassesSpinPivot.localRotation = Quaternion.Euler(0f, spinDeg, 0f) * Quaternion.Euler(LiShuwenGlassesTiltUpDeg, 0f, 0f);
                            lv.FlyingGlassesSpinPivot.localScale = Vector3.one * LiShuwenGlassesFlightScale;
                        }
                        if (!lv.FlyingGlasses.activeSelf) lv.FlyingGlasses.SetActive(true);
                        SyncGlassesRibbon(lv.FlyingGlassesRibbonLeft, justActivated, scale, emitting: true);
                        SyncGlassesRibbon(lv.FlyingGlassesRibbonRight, justActivated, scale, emitting: true);
                        lv.LastFlyingProjectileId = proj.Id;
                        showFlying = true;
                    }
                }

                // Cache Li Shuwen's pre-teleport pose so Strike 0 spawns a clean departure afterimage on hit
                if (!hidden && e.Transform != null && unit.IsAlive)
                {
                    string curClip = !string.IsNullOrEmpty(e.Clip) ? e.Clip : "stand";
                    lv.LastPos = e.Transform.position;
                    lv.LastRot = e.Transform.rotation;
                    lv.CastClip = curClip;
                    lv.CastClipTime = e.Animation != null && e.Animation[curClip] is AnimationState st ? st.time : 0f;
                    lv.HasCastPose = true;
                }
            }
            if (!showFlying)
            {
                lv.LastFlyingProjectileId = -1;
                if (lv.FlyingGlassesRibbonLeft != null) lv.FlyingGlassesRibbonLeft.Emitting = false;
                if (lv.FlyingGlassesRibbonRight != null) lv.FlyingGlassesRibbonRight.Emitting = false;
                if (lv.FlyingGlasses != null && lv.FlyingGlasses.activeSelf)
                    lv.FlyingGlasses.SetActive(false);
            }

            return acting;
        }

        static void SyncGlassesRibbon(VfxPlayer.BladeRibbon ribbon, bool breakStrip, float timeScale, bool emitting)
        {
            if (ribbon == null) return;
            if (breakStrip) ribbon.BreakStrip();
            ribbon.TimeScale = timeScale;
            ribbon.Emitting = emitting;
        }
    }
}
