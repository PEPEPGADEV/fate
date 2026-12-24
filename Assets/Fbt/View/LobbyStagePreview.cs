using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Renders a live 3D Servant &amp; Master stage diorama on the Fuyuki riverside promenade while the Main Menu
    /// Play tab is active: spawns <see cref="HideFlags.HideAndDontSave"/> preview models with proper
    /// <see cref="Bodygroups"/> &amp; looping idle animation, places procedural glowing summoning crests beneath
    /// them, lights them with a style-adaptive 3-point rig, and cleanly restores <see cref="Camera.main"/>
    /// the instant a match, draft room, or Codex view takes over.
    /// </summary>
    internal sealed class LobbyStagePreview
    {
        GameObject stageRoot;
        GameObject heroInstance;
        GameObject masterInstance;
        Bodygroups heroBodygroups;
        Bodygroups masterBodygroups;
        Animation heroAnim;
        Animation masterAnim;
        AnimationClip heroIdleClip;
        AnimationClip masterIdleClip;

        Transform circleOuter;
        Transform circleInner;
        Transform masterCircle;
        Material circleOuterMat;
        Material circleInnerMat;
        Mesh ringMeshOuter;
        Mesh ringMeshInner;
        Mesh ringMeshMaster;
        Light keyLight;
        Light rimLight;
        Light fillLight;

        string shownHeroLoadout;
        string shownMasterLoadout;
        UnitViews boundViews;
        HudVisualStyle shownStyle = (HudVisualStyle)255;
        float heroYawOffset;
        float currentLookShiftX;
        float currentRoomPullback;
        bool cameraOverridden;
        float savedCamFov = 60f;
        Vector3 savedCamPos;
        Quaternion savedCamRot = Quaternion.identity;

        public void AddYaw(float deltaDegrees)
        {
            heroYawOffset = Mathf.Repeat(heroYawOffset + deltaDegrees + 180f, 360f) - 180f;
        }

        public void ResetYaw() => heroYawOffset = 0f;

        public void UpdateStage(
            Camera cam,
            UnitViews views,
            bool active,
            string heroLoadout,
            string masterLoadout,
            HudVisualStyle style,
            float lookShiftX = 0f,
            bool roomHeaderClearance = false)
        {
            if (!Application.isPlaying || cam == null || views == null || !active)
            {
                if (views != null) boundViews = views;
                SetStageVisible(false, cam);
                return;
            }
            boundViews = views;

            EnsureStageRoot();
            bool justActivated = !stageRoot.activeSelf;
            if (justActivated)
                stageRoot.SetActive(true);

            if (!cameraOverridden)
            {
                savedCamFov = cam.TryGetComponent<FollowCamera>(out var fc) ? fc.NormalFov : cam.fieldOfView;
                savedCamPos = cam.transform.position;
                savedCamRot = cam.transform.rotation;
                cameraOverridden = true;
                justActivated = true;
            }

            float targetPullback = roomHeaderClearance ? 1f : 0f;
            float blend = 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime);
            currentLookShiftX = justActivated ? lookShiftX : Mathf.Lerp(currentLookShiftX, lookShiftX, blend);
            currentRoomPullback = justActivated ? targetPullback : Mathf.Lerp(currentRoomPullback, targetPullback, blend);

            // Place Servant & Master on the wide open stone riverside promenade (west of the canal railing),
            // framing the crimson Fuyuki arch bridge & sakura blossoms behind them with zero fence obstruction.
            const float heroX = -1.78f;
            const float heroZ = -0.32f;
            const float masterX = -1.12f;
            const float masterZ = 0.62f;

            float heroGroundY = WorldScale.GroundY(heroX, heroZ);
            float masterGroundY = WorldScale.GroundY(masterX, masterZ);

            Vector3 heroPos = new Vector3(heroX, heroGroundY, heroZ);
            Vector3 masterPos = new Vector3(masterX, heroGroundY, masterZ);
            masterPos.y = masterGroundY;
            Vector3 camPos = new Vector3(
                -2.68f - 0.12f * currentRoomPullback,
                heroGroundY + 1.28f + 0.06f * currentRoomPullback,
                -4.18f - 0.48f * currentRoomPullback);
            Vector3 lookTarget = new Vector3(
                -1.58f + currentLookShiftX,
                heroGroundY + 0.86f + 0.05f * currentRoomPullback,
                0.22f);

            cam.transform.position = camPos;
            cam.transform.rotation = Quaternion.LookRotation((lookTarget - camPos).normalized, Vector3.up);
            cam.fieldOfView = 35f;
            if (MapWorld.Current != null)
                MapWorld.Current.UpdateView(camPos, heroPos, false, Time.unscaledDeltaTime);

            if (shownHeroLoadout != heroLoadout || heroInstance == null)
            {
                shownHeroLoadout = heroLoadout;
                heroYawOffset = 0f;
                views.ClearPreviewActorFx();
                if (heroInstance != null) Object.Destroy(heroInstance);
                heroInstance = SpawnStageActor(views.GetPreviewPrefab(heroLoadout), "StageHero", out heroBodygroups, out heroAnim, out heroIdleClip);
            }
            views.SetPreviewActorFx(heroLoadout, heroInstance, heroAnim, heroIdleClip);

            if (shownMasterLoadout != masterLoadout || masterInstance == null)
            {
                shownMasterLoadout = masterLoadout;
                if (masterInstance != null) Object.Destroy(masterInstance);
                masterInstance = SpawnStageActor(views.GetPreviewPrefab(masterLoadout), "StageMaster", out masterBodygroups, out masterAnim, out masterIdleClip);
            }

            StepStageActorAnim(heroBodygroups, heroAnim, heroIdleClip);
            StepStageActorAnim(masterBodygroups, masterAnim, masterIdleClip);

            Vector3 toCamHero = camPos - heroPos;
            toCamHero.y = 0f;
            float baseHeroYaw = toCamHero.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(toCamHero.normalized, Vector3.up).eulerAngles.y - 14f
                : 195f;

            if (heroInstance != null)
            {
                heroInstance.transform.position = heroPos;
                heroInstance.transform.rotation = Quaternion.Euler(0f, baseHeroYaw + heroYawOffset, 0f);
            }

            if (masterInstance != null)
            {
                Vector3 toCamMaster = camPos - masterPos;
                toCamMaster.y = 0f;
                float masterYaw = toCamMaster.sqrMagnitude > 0.001f
                    ? Quaternion.LookRotation(toCamMaster.normalized, Vector3.up).eulerAngles.y - 22f
                    : 185f;
                masterInstance.transform.position = masterPos;
                masterInstance.transform.rotation = Quaternion.Euler(0f, masterYaw, 0f);
            }

            if (circleOuter != null)
            {
                circleOuter.position = heroPos + new Vector3(0f, 0.030f, 0f);
                circleOuter.Rotate(Vector3.up, Time.unscaledDeltaTime * 14f, Space.World);
            }
            if (circleInner != null)
            {
                circleInner.position = heroPos + new Vector3(0f, 0.036f, 0f);
                circleInner.Rotate(Vector3.up, -Time.unscaledDeltaTime * 22f, Space.World);
            }
            if (masterCircle != null)
            {
                masterCircle.position = masterPos + new Vector3(0f, 0.028f, 0f);
                masterCircle.Rotate(Vector3.up, Time.unscaledDeltaTime * 10f, Space.World);
            }

            if (keyLight != null)
                keyLight.transform.position = heroPos + new Vector3(-1.5f, 2.3f, -1.9f);
            if (rimLight != null)
                rimLight.transform.position = heroPos + new Vector3(1.3f, 2.1f, 1.7f);
            if (fillLight != null)
                fillLight.transform.position = masterPos + new Vector3(-0.3f, 1.8f, -1.6f);

            if (shownStyle != style)
            {
                shownStyle = style;
                ApplyStyleLighting(style);
            }
        }

        static void StepStageActorAnim(Bodygroups bg, Animation anim, AnimationClip clip)
        {
            if (bg == null || anim == null || clip == null) return;
            AnimationState st = anim[clip.name];
            float t = st != null ? st.time : 0f;
            bg.ApplyAt(clip, t);
        }

        void SetStageVisible(bool visible, Camera cam, bool forceRestoreTransform = false)
        {
            if (!visible)
            {
                boundViews?.ClearPreviewActorFx();
                if (stageRoot != null && stageRoot.activeSelf)
                    stageRoot.SetActive(false);
                if (cameraOverridden && cam != null)
                {
                    FollowCamera fc = null;
                    bool followOwnsCamera = !forceRestoreTransform
                        && cam.TryGetComponent(out fc)
                        && fc.isActiveAndEnabled;
                    cam.fieldOfView = followOwnsCamera ? fc.NormalFov : savedCamFov;
                    if (!followOwnsCamera)
                    {
                        cam.transform.position = savedCamPos;
                        cam.transform.rotation = savedCamRot;
                    }
                }
                cameraOverridden = false;
            }
        }

        public void Dispose(Camera cam)
        {
            SetStageVisible(false, cam, forceRestoreTransform: true);
            if (stageRoot != null) Object.Destroy(stageRoot);
            if (circleOuterMat != null) Object.Destroy(circleOuterMat);
            if (circleInnerMat != null) Object.Destroy(circleInnerMat);
            if (ringMeshOuter != null) Object.Destroy(ringMeshOuter);
            if (ringMeshInner != null) Object.Destroy(ringMeshInner);
            if (ringMeshMaster != null) Object.Destroy(ringMeshMaster);
            stageRoot = null;
            heroInstance = null;
            masterInstance = null;
            heroBodygroups = null;
            masterBodygroups = null;
            heroAnim = null;
            masterAnim = null;
            heroIdleClip = null;
            masterIdleClip = null;
        }

        void EnsureStageRoot()
        {
            if (stageRoot != null) return;
            stageRoot = new GameObject("LobbyStagePreview") { hideFlags = HideFlags.HideAndDontSave };

            keyLight = CreatePointLight("StageKeyLight", range: 8.5f, intensity: 4.2f);
            rimLight = CreatePointLight("StageRimLight", range: 7.5f, intensity: 4.8f);
            fillLight = CreatePointLight("StageFillLight", range: 7.0f, intensity: 2.4f);

            var ringShader = Resources.Load<Shader>("SelectionRing") ?? Shader.Find("Sprites/Default");
            ringMeshOuter = BuildSummonRingMesh(outerRadius: 0.96f, innerRadius: 0.86f, spokes: 8);
            ringMeshInner = BuildSummonRingMesh(outerRadius: 0.66f, innerRadius: 0.60f, spokes: 4);
            ringMeshMaster = BuildSummonRingMesh(outerRadius: 0.56f, innerRadius: 0.50f, spokes: 4);

            circleOuterMat = new Material(ringShader) { hideFlags = HideFlags.HideAndDontSave };
            circleInnerMat = new Material(ringShader) { hideFlags = HideFlags.HideAndDontSave };

            circleOuter = CreateRingObject("SummonRingOuter", ringMeshOuter, circleOuterMat);
            circleInner = CreateRingObject("SummonRingInner", ringMeshInner, circleInnerMat);
            masterCircle = CreateRingObject("SummonRingMaster", ringMeshMaster, circleInnerMat);
        }

        Light CreatePointLight(string name, float range, float intensity)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(stageRoot.transform, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        Transform CreateRingObject(string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(stageRoot.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        GameObject SpawnStageActor(
            GameObject prefab,
            string name,
            out Bodygroups bg,
            out Animation anim,
            out AnimationClip idleClip)
        {
            bg = null;
            anim = null;
            idleClip = null;
            if (prefab == null) return null;

            var go = Object.Instantiate(prefab, stageRoot.transform);
            go.name = name;
            go.hideFlags = HideFlags.HideAndDontSave;

            bg = go.AddComponent<Bodygroups>();
            anim = go.GetComponent<Animation>();
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            bg.Init(renderers);

            if (anim != null)
            {
                anim.cullingType = AnimationCullingType.AlwaysAnimate;
                var calmIdle = anim["lancer2_idle_true"] ?? anim["snt_s03"] ?? anim["idle"] ?? anim["stand"];
                if (calmIdle != null && calmIdle.clip != null)
                {
                    idleClip = calmIdle.clip;
                }
                else
                {
                    idleClip = anim.clip;
                    foreach (AnimationState st in anim)
                    {
                        if (st == null || st.clip == null) continue;
                        string n = st.name.ToLowerInvariant();
                        if (n == "idle" || n.Contains("idle") || n == "stand" || n.Contains("stand"))
                        {
                            idleClip = st.clip;
                            break;
                        }
                    }
                }
                if (idleClip != null)
                {
                    idleClip.SampleAnimation(go, 0f);
                    bg.ApplyAt(idleClip, 0f);
                    anim.wrapMode = WrapMode.Loop;
                    idleClip.wrapMode = WrapMode.Loop;
                    anim.Play(idleClip.name);
                }
            }

            // Ensure SkinnedMeshRenderers never frustum-cull on imported bone-space localBounds
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] is SkinnedMeshRenderer smr)
                    smr.updateWhenOffscreen = true;
            }
            return go;
        }

        void ApplyStyleLighting(HudVisualStyle style)
        {
            Color outerCol, innerCol;
            if (style == HudVisualStyle.NocturneCrimson)
            {
                keyLight.color = new Color(1f, 0.84f, 0.62f);
                rimLight.color = new Color(1f, 0.16f, 0.28f);
                fillLight.color = new Color(1f, 0.62f, 0.22f);
                outerCol = new Color(1f, 0.20f, 0.32f, 0.86f);
                innerCol = new Color(1f, 0.78f, 0.32f, 0.82f);
            }
            else if (style == HudVisualStyle.NocturneSakura)
            {
                keyLight.color = new Color(1f, 0.86f, 0.96f);
                rimLight.color = new Color(0.76f, 0.36f, 1f);
                fillLight.color = new Color(1f, 0.44f, 0.72f);
                outerCol = new Color(1f, 0.40f, 0.72f, 0.84f);
                innerCol = new Color(0.72f, 0.38f, 1f, 0.80f);
            }
            else if (style == HudVisualStyle.Nocturne)
            {
                keyLight.color = new Color(0.66f, 0.90f, 1f);
                rimLight.color = new Color(1f, 0.20f, 0.38f);
                fillLight.color = new Color(0.28f, 0.82f, 1f);
                outerCol = new Color(0.22f, 0.88f, 1f, 0.85f);
                innerCol = new Color(1f, 0.20f, 0.36f, 0.78f);
            }
            else if (style == HudVisualStyle.Chaldea)
            {
                keyLight.color = new Color(0.95f, 0.97f, 1f);
                rimLight.color = new Color(0.98f, 0.78f, 0.40f);
                fillLight.color = new Color(0.48f, 0.82f, 1f);
                outerCol = new Color(0.92f, 0.96f, 1f, 0.55f);
                innerCol = new Color(0.96f, 0.76f, 0.34f, 0.70f);
            }
            else
            {
                keyLight.color = new Color(1f, 0.93f, 0.78f);
                rimLight.color = new Color(1f, 0.76f, 0.30f);
                fillLight.color = new Color(0.92f, 0.32f, 0.38f);
                outerCol = new Color(0.98f, 0.80f, 0.36f, 0.86f);
                innerCol = new Color(0.94f, 0.24f, 0.32f, 0.75f);
            }

            SetRingMaterialColor(circleOuterMat, outerCol);
            SetRingMaterialColor(circleInnerMat, innerCol);
        }

        static void SetRingMaterialColor(Material mat, Color col)
        {
            if (mat == null) return;
            if (mat.mainTexture == null) mat.mainTexture = Texture2D.whiteTexture;
            Color subtle = new Color(col.r, col.g, col.b, col.a * 0.38f);
            mat.color = subtle;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", subtle);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", subtle);
        }

        static Mesh BuildSummonRingMesh(float outerRadius, float innerRadius, int spokes)
        {
            const int segs = 64;
            int ringVerts = (segs + 1) * 2;
            int spokeVerts = spokes * 4;
            var verts = new Vector3[ringVerts + spokeVerts];
            var uvs = new Vector2[verts.Length];
            var colors = new Color[verts.Length];
            var tris = new int[segs * 6 + spokes * 6];

            for (int i = 0; i <= segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float cs = Mathf.Cos(a);
                float sn = Mathf.Sin(a);
                verts[i * 2] = new Vector3(cs * innerRadius, 0f, sn * innerRadius);
                verts[i * 2 + 1] = new Vector3(cs * outerRadius, 0f, sn * outerRadius);
                uvs[i * 2] = new Vector2(0.5f, 0.5f);
                uvs[i * 2 + 1] = new Vector2(0.5f, 0.5f);
                colors[i * 2] = Color.white;
                colors[i * 2 + 1] = Color.white;
            }

            int ti = 0;
            for (int i = 0; i < segs; i++)
            {
                int v0 = i * 2;
                tris[ti++] = v0;
                tris[ti++] = v0 + 1;
                tris[ti++] = v0 + 3;
                tris[ti++] = v0;
                tris[ti++] = v0 + 3;
                tris[ti++] = v0 + 2;
            }

            float spokeHalfW = 0.020f;
            float r0 = innerRadius * 0.62f;
            float r1 = outerRadius * 1.08f;
            for (int s = 0; s < spokes; s++)
            {
                float a = (s / (float)spokes) * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 perp = new Vector3(-dir.z, 0f, dir.x) * spokeHalfW;
                int bv = ringVerts + s * 4;
                verts[bv + 0] = dir * r0 - perp;
                verts[bv + 1] = dir * r0 + perp;
                verts[bv + 2] = dir * r1 + perp;
                verts[bv + 3] = dir * r1 - perp;
                for (int k = 0; k < 4; k++)
                {
                    uvs[bv + k] = new Vector2(0.5f, 0.5f);
                    colors[bv + k] = Color.white;
                }
                tris[ti++] = bv + 0;
                tris[ti++] = bv + 1;
                tris[ti++] = bv + 2;
                tris[ti++] = bv + 0;
                tris[ti++] = bv + 2;
                tris[ti++] = bv + 3;
            }

            var mesh = new Mesh { name = "LobbySummonRing", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
