using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Purely visual twin crimson eye-laser rig triggered when Lei Heng procs his D (Capo IIII) counter.
    /// Renders collimated 3-layer optical laser beams (opaque crimson outer aura, scarlet plasma shaft,
    /// blinding white-hot inner filament), traveling optical shockwave rings, blazing eye flares,
    /// tight crimson energy arcs, and a live ground-carving burn point (impact flash, molten scorch trench,
    /// splashing sparks, heat smoke, and dynamic crimson point light) anchored to Eye_L / Eye_R in LateUpdate.
    /// </summary>
    internal sealed class LeiHengEyeLaserRig
    {
        public const float DefaultDuration = 3.0f;

        const float BeamFallbackLength = 13.5f;
        const float TargetPitchY = -0.265f;
        const float MinPitchY = -0.34f;
        const float MaxPitchY = -0.19f;
        const float IgnitionSec = 0.060f;
        const float FlashSettleSec = 0.22f;
        const float FadeOutSec = 0.28f;
        const float BeamHalfSpreadDeg = 0.72f;

        const float BackHalfWidth = 0.175f;
        const float CoreHalfWidth = 0.096f;
        const float NeedleHalfWidth = 0.048f;

        const int BoltPoints = 12;
        const int BrowArcPoints = 7;
        const int ShockRingCount = 3;
        const float BoltReseedInterval = 0.042f;
        const float ScorchTrailLifetime = 0.85f;
        const float ImpactSparkRate = 88f;
        const float ImpactSmokeRate = 16f;

        // Collimated laser profile: crisp uniform optical beam all the way into the impact flare.
        static readonly float[] ZStops = { 0.00f, 0.025f, 0.50f, 0.96f, 1.00f };
        static readonly float[] WidthStops = { 0.72f, 1.00f, 1.00f, 1.00f, 0.94f };
        static readonly float[] AlphaStops = { 0.94f, 1.00f, 1.00f, 1.00f, 0.95f };
        static readonly float SpreadSin = Mathf.Sin(BeamHalfSpreadDeg * Mathf.Deg2Rad);

        static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        static readonly int NoiseTexId = Shader.PropertyToID("_NoiseTex");
        static readonly int DissolveTexId = Shader.PropertyToID("_DissolveTex");
        static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
        static readonly int MidColorId = Shader.PropertyToID("_MidColor");
        static readonly int OuterColorId = Shader.PropertyToID("_OuterColor");
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int PhaseId = Shader.PropertyToID("_Phase");
        static readonly int NoiseParamsId = Shader.PropertyToID("_NoiseParams");
        static readonly int WarpStrengthId = Shader.PropertyToID("_WarpStrength");
        static readonly int DissolveAmountId = Shader.PropertyToID("_DissolveAmount");
        static readonly int RingParamsId = Shader.PropertyToID("_RingParams");
        static readonly int UseLumaAlphaId = Shader.PropertyToID("_UseLumaAlpha");

        // Optical laser palette: opaque pure blood-red aura + scarlet wall + blinding white-hot center needle.
        static readonly Color BackCoreColor = new Color(1.60f, 0.006f, 0.008f, 1f);
        static readonly Color BackOuterColor = new Color(0.72f, 0.00f, 0.005f, 1f);
        static readonly Color MidCoreColor = new Color(3.80f, 0.10f, 0.06f, 1f);
        static readonly Color MidOuterColor = new Color(2.80f, 0.00f, 0.005f, 1f);
        static readonly Color NeedleCoreColor = new Color(8.50f, 6.40f, 5.90f, 1f);
        static readonly Color NeedleOuterColor = new Color(4.20f, 0.06f, 0.04f, 1f);

        static readonly Color FlareCoreColor = new Color(5.20f, 2.20f, 2.00f, 1f);
        static readonly Color FlareOuterColor = new Color(1.50f, 0.00f, 0.01f, 1f);
        static readonly Color StreakCoreColor = new Color(5.40f, 1.40f, 1.15f, 1f);
        static readonly Color StreakOuterColor = new Color(4.00f, 0.00f, 0.015f, 1f);
        static readonly Color BoltCoreColor = new Color(5.00f, 1.10f, 0.95f, 1f);
        static readonly Color BoltOuterColor = new Color(1.60f, 0.00f, 0.01f, 1f);

        static readonly Color RingCoreColor = new Color(3.90f, 0.32f, 0.20f, 1f);
        static readonly Color RingMidColor = new Color(3.20f, 0.02f, 0.02f, 1f);
        static readonly Color RingOuterColor = new Color(1.60f, 0.00f, 0.01f, 1f);

        static readonly Color ImpactScorchCoreColor = new Color(3.60f, 0.42f, 0.08f, 1f);
        static readonly Color ImpactScorchOuterColor = new Color(0.28f, 0.005f, 0.008f, 1f);
        static readonly Color ImpactHotCoreColor = new Color(8.20f, 5.40f, 4.20f, 1f);
        static readonly Color ImpactHotOuterColor = new Color(4.40f, 0.05f, 0.03f, 1f);

        static Mesh sharedBeamMesh;
        static Material sharedScorchTrailMat;
        static Material sharedSparkPsMat;
        static Material sharedSmokePsMat;
        static Gradient boltGradient;
        static Gradient browArcGradient;
        static Gradient scorchTrailGradient;
        static Gradient sparkColorGradient;
        static Gradient smokeColorGradient;
        static AnimationCurve scorchWidthCurve;
        static AnimationCurve sparkSizeCurve;
        static AnimationCurve smokeSizeCurve;

        GameObject root;
        MeshRenderer beamLBack, beamLMid, beamLNeedle;
        MeshRenderer beamRBack, beamRMid, beamRNeedle;
        MeshRenderer flareL, flareR, streakL, streakR;
        MeshRenderer[] shockRings;
        LineRenderer boltL, boltR, browArc;

        // Ground-carving burn rig
        Transform impactAnchor;
        MeshRenderer impactScorchMr, impactRingMr, impactCoreMr, impactStreakMr;
        TrailRenderer scorchTrail;
        ParticleSystem impactSparkPs, impactSmokePs;
        Light impactLight;

        readonly Vector2[] jitterL = new Vector2[BoltPoints];
        readonly Vector2[] jitterR = new Vector2[BoltPoints];
        readonly Vector2[] jitterBrow = new Vector2[BrowArcPoints];
        float boltLenFracL = 0.72f;
        float boltLenFracR = 0.68f;
        float boltReseedAccum;
        float sparkEmitAccum;
        float smokeEmitAccum;
        float elapsed;
        float duration;
        float phase;
        bool active;
        bool hasLastImpactPos;
        Vector3 lastImpactPos;

        public bool IsActive => active;

        public static void DisposeSharedAssets()
        {
            DestroyObj(ref sharedBeamMesh);
            DestroyObj(ref sharedScorchTrailMat);
            DestroyObj(ref sharedSparkPsMat);
            DestroyObj(ref sharedSmokePsMat);
        }

        static void DestroyObj<T>(ref T obj) where T : Object
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
            obj = null;
        }

        static Mesh EnsureBeamMesh()
        {
            if (sharedBeamMesh != null) return sharedBeamMesh;

            const int fins = 3;
            int slices = ZStops.Length;
            int vertsPerFin = slices * 2;
            int quadsPerFin = slices - 1;
            var verts = new Vector3[fins * vertsPerFin];
            var uvs = new Vector2[fins * vertsPerFin];
            var cols = new Color[fins * vertsPerFin];
            var tris = new int[fins * quadsPerFin * 6];

            for (int f = 0; f < fins; f++)
            {
                float ang = f * Mathf.PI / fins;
                var axis = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                int vBase = f * vertsPerFin;
                int tBase = f * quadsPerFin * 6;

                for (int s = 0; s < slices; s++)
                {
                    float z = ZStops[s];
                    float hw = WidthStops[s];
                    var c = new Color(1f, 1f, 1f, AlphaStops[s]);
                    int vi = vBase + s * 2;
                    verts[vi] = -axis * hw + Vector3.forward * z;
                    verts[vi + 1] = axis * hw + Vector3.forward * z;
                    uvs[vi] = new Vector2(z, 0f);
                    uvs[vi + 1] = new Vector2(z, 1f);
                    cols[vi] = c;
                    cols[vi + 1] = c;

                    if (s < quadsPerFin)
                    {
                        int ti = tBase + s * 6;
                        tris[ti] = vi;
                        tris[ti + 1] = vi + 2;
                        tris[ti + 2] = vi + 1;
                        tris[ti + 3] = vi + 1;
                        tris[ti + 4] = vi + 2;
                        tris[ti + 5] = vi + 3;
                    }
                }
            }

            var mesh = new Mesh { name = "LeiHengEyeLaserBeam", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(new Vector3(0f, 0f, 0.5f), new Vector3(3.0f, 3.0f, 1.1f));
            sharedBeamMesh = mesh;
            return mesh;
        }

        static void EnsureSharedMaterials(Material alphaTemplate)
        {
            if (sharedScorchTrailMat != null && sharedSparkPsMat != null && sharedSmokePsMat != null) return;
            var sh = alphaTemplate != null ? alphaTemplate.shader : Shader.Find("Fbt/LeiHengVfx");
            if (sh == null) return;

            if (sharedScorchTrailMat == null)
            {
                var m = new Material(sh) { name = "LeiHengLaserScorchTrail", hideFlags = HideFlags.HideAndDontSave, renderQueue = 3012 };
                m.SetFloat("_Mode", 3f);
                m.EnableKeyword("_LH_MODE_SPRITE");
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_UseLumaAlpha", 1f);
                m.SetFloat("_DissolveAmount", 0f);
                m.SetFloat("_WarpStrength", 0.14f);
                m.SetVector(NoiseParamsId, new Vector4(2.4f, 1.0f, 0f, 0f));
                m.SetTexture(MainTexId, UnitViews.LoadLeiHengTex("FX_Tex_Line2"));
                m.SetTexture(NoiseTexId, UnitViews.LoadLeiHengTex("fx_t_noise_16_hw"));
                m.SetColor(CoreColorId, new Color(2.80f, 0.62f, 0.14f, 1f));
                m.SetColor(OuterColorId, new Color(0.24f, 0.01f, 0.01f, 1f));
                m.SetFloat(IntensityId, 1.35f);
                m.SetFloat(AlphaId, 1.45f);
                sharedScorchTrailMat = m;
            }

            if (sharedSparkPsMat == null)
            {
                var m = new Material(sh) { name = "LeiHengLaserImpactSparks", hideFlags = HideFlags.HideAndDontSave, renderQueue = 3059 };
                m.SetFloat("_Mode", 3f);
                m.EnableKeyword("_LH_MODE_SPRITE");
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.One);
                m.SetFloat("_UseLumaAlpha", 1f);
                m.SetFloat("_DissolveAmount", 0f);
                m.SetFloat("_WarpStrength", 0f);
                m.SetTexture(MainTexId, UnitViews.LoadLeiHengTex("Fx_T_Shape_Dot_01_hw"));
                m.SetColor(CoreColorId, new Color(5.2f, 2.2f, 1.0f, 1f));
                m.SetColor(OuterColorId, new Color(3.4f, 0.08f, 0.02f, 1f));
                m.SetFloat(IntensityId, 1.60f);
                m.SetFloat(AlphaId, 1.0f);
                sharedSparkPsMat = m;
            }

            if (sharedSmokePsMat == null)
            {
                var m = new Material(sh) { name = "LeiHengLaserImpactSmoke", hideFlags = HideFlags.HideAndDontSave, renderQueue = 3046 };
                m.SetFloat("_Mode", 3f);
                m.EnableKeyword("_LH_MODE_SPRITE");
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_UseLumaAlpha", 1f);
                m.SetFloat("_DissolveAmount", 0f);
                m.SetFloat("_WarpStrength", 0f);
                m.SetTexture(MainTexId, UnitViews.LoadLeiHengTex("FX_Tex_Smoke3"));
                m.SetColor(CoreColorId, new Color(0.55f, 0.14f, 0.10f, 1f));
                m.SetColor(OuterColorId, new Color(0.16f, 0.06f, 0.06f, 1f));
                m.SetFloat(IntensityId, 0.95f);
                m.SetFloat(AlphaId, 0.72f);
                sharedSmokePsMat = m;
            }
        }

        static void EnsureCurvesAndGradients()
        {
            if (boltGradient == null)
            {
                boltGradient = new Gradient();
                boltGradient.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.75f, 0.65f), new GradientAlphaKey(0f, 1f) });
            }
            if (browArcGradient == null)
            {
                browArcGradient = new Gradient();
                browArcGradient.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.92f, 0.25f), new GradientAlphaKey(0.92f, 0.75f), new GradientAlphaKey(0f, 1f) });
            }
            if (scorchTrailGradient == null)
            {
                scorchTrailGradient = new Gradient();
                scorchTrailGradient.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(1.00f, 0.78f, 0.42f), 0f),
                        new GradientColorKey(new Color(1.00f, 0.22f, 0.06f), 0.22f),
                        new GradientColorKey(new Color(0.62f, 0.04f, 0.02f), 0.60f),
                        new GradientColorKey(new Color(0.14f, 0.02f, 0.02f), 1f),
                    },
                    new[]
                    {
                        new GradientAlphaKey(0.96f, 0f),
                        new GradientAlphaKey(0.88f, 0.28f),
                        new GradientAlphaKey(0.55f, 0.70f),
                        new GradientAlphaKey(0f, 1f),
                    });
            }
            if (sparkColorGradient == null)
            {
                sparkColorGradient = new Gradient();
                sparkColorGradient.SetKeys(
                    new[] { new GradientColorKey(new Color(1f, 0.92f, 0.72f), 0f), new GradientColorKey(new Color(1f, 0.24f, 0.06f), 0.55f), new GradientColorKey(new Color(0.8f, 0.04f, 0.02f), 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.90f, 0.55f), new GradientAlphaKey(0f, 1f) });
            }
            if (smokeColorGradient == null)
            {
                smokeColorGradient = new Gradient();
                smokeColorGradient.SetKeys(
                    new[] { new GradientColorKey(new Color(0.95f, 0.35f, 0.20f), 0f), new GradientColorKey(new Color(0.32f, 0.18f, 0.18f), 0.45f), new GradientColorKey(new Color(0.18f, 0.14f, 0.15f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.45f, 0.18f), new GradientAlphaKey(0.28f, 0.62f), new GradientAlphaKey(0f, 1f) });
            }
            if (scorchWidthCurve == null)
                scorchWidthCurve = new AnimationCurve(new Keyframe(0f, 0.44f), new Keyframe(0.18f, 0.38f), new Keyframe(0.75f, 0.26f), new Keyframe(1f, 0.10f));
            if (sparkSizeCurve == null)
                sparkSizeCurve = new AnimationCurve(new Keyframe(0f, 1.0f), new Keyframe(0.4f, 0.72f), new Keyframe(1f, 0.05f));
            if (smokeSizeCurve == null)
                smokeSizeCurve = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.5f, 1.15f), new Keyframe(1f, 1.85f));
        }

        void EnsureRig(Transform parent, Mesh quadMesh, Material alphaMat, Material addMat, Material ringAddMat)
        {
            if (root != null)
            {
                if (root.transform.parent != parent && parent != null)
                {
                    root.transform.SetParent(parent, false);
                    root.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    root.transform.localScale = Vector3.one;
                }
                return;
            }

            EnsureCurvesAndGradients();
            EnsureSharedMaterials(alphaMat);
            var beamMesh = EnsureBeamMesh();
            var ringMat = ringAddMat != null ? ringAddMat : addMat;

            root = new GameObject("LeiHengEyeLasers");
            root.hideFlags = HideFlags.DontSave;
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
                root.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                root.transform.localScale = Vector3.one;
            }

            // 3-layer twin collimated optical beams
            beamLBack = CreateMeshChild(root.transform, "BeamLBack", beamMesh, alphaMat);
            beamRBack = CreateMeshChild(root.transform, "BeamRBack", beamMesh, alphaMat);
            beamLMid = CreateMeshChild(root.transform, "BeamLMid", beamMesh, addMat);
            beamRMid = CreateMeshChild(root.transform, "BeamRMid", beamMesh, addMat);
            beamLNeedle = CreateMeshChild(root.transform, "BeamLNeedle", beamMesh, addMat);
            beamRNeedle = CreateMeshChild(root.transform, "BeamRNeedle", beamMesh, addMat);

            // Eye glow flares, additive optical lens streaks & traveling crimson energy pulse rings
            flareL = CreateMeshChild(root.transform, "EyeFlareL", quadMesh, alphaMat);
            flareR = CreateMeshChild(root.transform, "EyeFlareR", quadMesh, alphaMat);
            streakL = CreateMeshChild(root.transform, "EyeStreakL", quadMesh, addMat);
            streakR = CreateMeshChild(root.transform, "EyeStreakR", quadMesh, addMat);

            shockRings = new MeshRenderer[ShockRingCount];
            for (int i = 0; i < ShockRingCount; i++)
                shockRings[i] = CreateMeshChild(root.transform, $"LaserShockRing_{i}", quadMesh, ringMat);

            // Tight high-voltage crimson tendrils
            boltL = CreateBoltLine(root.transform, "LaserBoltL", BoltPoints, alphaMat, boltGradient);
            boltR = CreateBoltLine(root.transform, "LaserBoltR", BoltPoints, alphaMat, boltGradient);
            browArc = CreateBoltLine(root.transform, "EyeBrowArc", BrowArcPoints, alphaMat, browArcGradient);

            // Ground-carving impact rig
            var impactGo = new GameObject("LaserImpact");
            impactGo.hideFlags = HideFlags.DontSave;
            impactGo.transform.SetParent(root.transform, false);
            impactAnchor = impactGo.transform;

            impactScorchMr = CreateMeshChild(impactAnchor, "ImpactScorch", quadMesh, alphaMat);
            impactRingMr = CreateMeshChild(impactAnchor, "ImpactHeatRing", quadMesh, ringMat);
            impactCoreMr = CreateMeshChild(impactAnchor, "ImpactHotCore", quadMesh, addMat);
            impactStreakMr = CreateMeshChild(impactAnchor, "ImpactLensStreak", quadMesh, addMat);

            var trailGo = new GameObject("LaserScorchTrail");
            trailGo.hideFlags = HideFlags.DontSave;
            trailGo.transform.SetParent(impactAnchor, false);
            trailGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            scorchTrail = trailGo.AddComponent<TrailRenderer>();
            scorchTrail.time = ScorchTrailLifetime;
            scorchTrail.minVertexDistance = 0.08f;
            scorchTrail.numCornerVertices = 2;
            scorchTrail.numCapVertices = 2;
            scorchTrail.alignment = LineAlignment.TransformZ;
            scorchTrail.textureMode = LineTextureMode.Stretch;
            scorchTrail.widthCurve = scorchWidthCurve;
            scorchTrail.colorGradient = scorchTrailGradient;
            scorchTrail.emitting = false;
            ConfigureRenderer(scorchTrail, sharedScorchTrailMat != null ? sharedScorchTrailMat : alphaMat);

            impactSparkPs = CreateImpactSparksPs(impactAnchor, sharedSparkPsMat != null ? sharedSparkPsMat : addMat);
            impactSmokePs = CreateImpactSmokePs(impactAnchor, sharedSmokePsMat != null ? sharedSmokePsMat : alphaMat);

            var lightGo = new GameObject("LaserImpactLight");
            lightGo.hideFlags = HideFlags.DontSave;
            lightGo.transform.SetParent(impactAnchor, false);
            impactLight = lightGo.AddComponent<Light>();
            impactLight.type = LightType.Point;
            impactLight.color = new Color(1.0f, 0.10f, 0.04f);
            impactLight.intensity = 4.2f;
            impactLight.range = 4.5f;
            impactLight.shadows = LightShadows.None;
            impactLight.enabled = false;

            root.SetActive(false);
        }

        static ParticleSystem CreateImpactSparksPs(Transform parent, Material mat)
        {
            var go = new GameObject("LaserImpactSparks");
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.062f, 0.115f);
            main.gravityModifier = 1.45f;
            main.maxParticles = 140;
            var em = ps.emission;
            em.enabled = false;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = sparkColorGradient;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, sparkSizeCurve);
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            ConfigureRenderer(rend, mat);
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.velocityScale = 0.055f;
            rend.lengthScale = 1.65f;
            return ps;
        }

        static ParticleSystem CreateImpactSmokePs(Transform parent, Material mat)
        {
            var go = new GameObject("LaserImpactSmoke");
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.80f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.44f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.22f;
            main.maxParticles = 28;
            var em = ps.emission;
            em.enabled = false;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = smokeColorGradient;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, smokeSizeCurve);
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            ConfigureRenderer(rend, mat);
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        static MeshRenderer CreateMeshChild(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            ConfigureRenderer(mr, mat);
            return mr;
        }

        static LineRenderer CreateBoltLine(Transform parent, string name, int count, Material mat, Gradient grad)
        {
            var go = new GameObject(name);
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = count;
            lr.alignment = LineAlignment.View;
            lr.textureMode = LineTextureMode.Stretch;
            lr.numCornerVertices = 1;
            lr.numCapVertices = 1;
            lr.colorGradient = grad;
            ConfigureRenderer(lr, mat);
            return lr;
        }

        static void ConfigureRenderer(Renderer r, Material mat)
        {
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        public void Trigger(Transform parent, Mesh quadMesh, Material alphaMat, Material addMat, Material ringAddMat, float durationSec = DefaultDuration)
        {
            if (parent == null || quadMesh == null || alphaMat == null || addMat == null) return;
            EnsureRig(parent, quadMesh, alphaMat, addMat, ringAddMat);
            elapsed = 0f;
            duration = Mathf.Max(0.25f, durationSec);
            phase = 0f;
            boltReseedAccum = 0f;
            sparkEmitAccum = 0f;
            smokeEmitAccum = 0f;
            hasLastImpactPos = false;
            active = true;
            ReseedLightning();
            if (scorchTrail != null) { scorchTrail.emitting = false; scorchTrail.Clear(); }
            if (impactSparkPs != null) impactSparkPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (impactSmokePs != null) impactSmokePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        public void SetVisible(bool visible)
        {
            if (root == null) return;
            bool show = active && visible;
            if (!show)
            {
                if (scorchTrail != null) { scorchTrail.emitting = false; scorchTrail.Clear(); }
                if (impactSparkPs != null) impactSparkPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (impactSmokePs != null) impactSmokePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (impactLight != null) impactLight.enabled = false;
                hasLastImpactPos = false;
            }
            if (root.activeSelf != show) root.SetActive(show);
        }

        public void Stop()
        {
            active = false;
            elapsed = 0f;
            hasLastImpactPos = false;
            if (scorchTrail != null) { scorchTrail.emitting = false; scorchTrail.Clear(); }
            if (impactSparkPs != null) impactSparkPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (impactSmokePs != null) impactSmokePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (impactLight != null) impactLight.enabled = false;
            if (root != null && root.activeSelf) root.SetActive(false);
        }

        public void Destroy()
        {
            active = false;
            elapsed = 0f;
            hasLastImpactPos = false;
            if (root != null)
            {
                if (Application.isPlaying) Object.Destroy(root);
                else Object.DestroyImmediate(root);
                root = null;
            }
            beamLBack = beamLMid = beamLNeedle = null;
            beamRBack = beamRMid = beamRNeedle = null;
            flareL = flareR = streakL = streakR = null;
            shockRings = null;
            boltL = boltR = browArc = null;
            impactAnchor = null;
            impactScorchMr = impactRingMr = impactCoreMr = impactStreakMr = null;
            scorchTrail = null;
            impactSparkPs = impactSmokePs = null;
            impactLight = null;
        }

        void ReseedLightning()
        {
            boltLenFracL = Random.Range(0.55f, 0.88f);
            boltLenFracR = Random.Range(0.55f, 0.88f);

            jitterL[0] = Vector2.zero;
            jitterR[0] = Vector2.zero;
            for (int i = 1; i < BoltPoints; i++)
            {
                float t = i / (float)(BoltPoints - 1);
                float amp = Mathf.Lerp(0.045f, 0.165f, t) * (1f - 0.15f * t * t);
                float signL = (i % 2 == 0) ? 1f : -1f;
                float signR = (i % 2 == 0) ? -1f : 1f;
                jitterL[i] = new Vector2(signL * Random.Range(amp * 0.40f, amp), Random.Range(-amp * 0.70f, amp * 0.70f));
                jitterR[i] = new Vector2(signR * Random.Range(amp * 0.40f, amp), Random.Range(-amp * 0.70f, amp * 0.70f));
            }

            for (int i = 0; i < BrowArcPoints; i++)
            {
                float t = i / (float)(BrowArcPoints - 1);
                float edge = Mathf.Sin(t * Mathf.PI);
                float amp = 0.055f * (0.35f + 0.65f * edge);
                float sign = (i % 2 == 0) ? 1f : -1f;
                jitterBrow[i] = new Vector2(Random.Range(0.01f, amp), sign * Random.Range(amp * 0.35f, amp));
            }
        }

        public void Update(
            Transform unitTransform,
            Transform headBone,
            Transform eyeL,
            Transform eyeR,
            Vector3 fallbackForward,
            float fallbackHeadHeight,
            bool visible,
            Camera cam,
            Quaternion camRot,
            float dt,
            float clock,
            MaterialPropertyBlock mpb)
        {
            if (!active) return;

            elapsed += dt;
            if (elapsed >= duration)
            {
                Stop();
                return;
            }

            if (root == null || unitTransform == null)
            {
                Stop();
                return;
            }

            if (!visible)
            {
                SetVisible(false);
                return;
            }
            if (!root.activeSelf) root.SetActive(true);

            bool paused = dt <= 1e-6f;
            phase += dt;
            if (!paused)
            {
                boltReseedAccum += dt;
                if (boltReseedAccum >= BoltReseedInterval)
                {
                    boltReseedAccum %= BoltReseedInterval;
                    ReseedLightning();
                }
            }

            ResolveEyeGeometry(unitTransform, headBone, eyeL, eyeR, fallbackForward, fallbackHeadHeight,
                out Vector3 eyePosL, out Vector3 eyePosR, out Vector3 beamFwd, out Vector3 headUp, out Vector3 sideAxis);

            float ignitionT = elapsed < IgnitionSec ? Mathf.Clamp01(elapsed / IgnitionSec) : 1f;
            float lenFactor = ignitionT < 1f ? 1f - Mathf.Pow(1f - ignitionT, 2.4f) : 1f;
            float timeLeft = duration - elapsed;
            float fadeOut = timeLeft < FadeOutSec ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(timeLeft / FadeOutSec)) : 1f;
            float flashBoost = elapsed < FlashSettleSec
                ? Mathf.Lerp(1.50f, 1.0f, Mathf.SmoothStep(0f, 1f, elapsed / FlashSettleSec))
                : 1.0f;

            float pulse = 0.94f + 0.08f * Mathf.Sin(phase * 48f) + 0.04f * Mathf.Sin(phase * 89f + 1.1f);
            float widthMult = Mathf.Lerp(0.14f, 1.0f, fadeOut) * (0.95f + 0.07f * Mathf.Sin(phase * 58f))
                * Mathf.Lerp(1f, 1.32f, Mathf.Max(0f, flashBoost - 1f) / 0.50f);

            // Tight nearly-parallel twin laser directions converging slightly downward into the ground ahead.
            Vector3 dirL = (beamFwd - sideAxis * SpreadSin).normalized;
            Vector3 dirR = (beamFwd + sideAxis * SpreadSin).normalized;
            Quaternion rotL = Quaternion.LookRotation(dirL, headUp);
            Quaternion rotR = Quaternion.LookRotation(dirR, headUp);

            float fallbackGroundY = unitTransform.position.y;
            bool hitL = TraceGroundImpact(eyePosL, dirL, BeamFallbackLength, fallbackGroundY, out Vector3 hitPosL, out float distL);
            bool hitR = TraceGroundImpact(eyePosR, dirR, BeamFallbackLength, fallbackGroundY, out Vector3 hitPosR, out float distR);
            float curLenL = Mathf.Max(0.25f, distL * lenFactor);
            float curLenR = Mathf.Max(0.25f, distR * lenFactor);

            float invScale = 1f / Mathf.Max(0.25f, unitTransform.lossyScale.x);
            float backW = BackHalfWidth * widthMult * invScale;
            float midW = CoreHalfWidth * widthMult * invScale;
            float needleW = NeedleHalfWidth * widthMult * invScale;

            // 1. Twin 3-layer collimated laser beams (deep crimson outer aura + scarlet wall + blinding white-hot needle)
            SetBeamTransform(beamLBack, eyePosL, rotL, backW, curLenL * invScale);
            SetBeamTransform(beamRBack, eyePosR, rotR, backW, curLenR * invScale);
            SetBeamTransform(beamLMid, eyePosL, rotL, midW, curLenL * invScale);
            SetBeamTransform(beamRMid, eyePosR, rotR, midW, curLenR * invScale);
            SetBeamTransform(beamLNeedle, eyePosL, rotL, needleW, curLenL * invScale);
            SetBeamTransform(beamRNeedle, eyePosR, rotR, needleW, curLenR * invScale);

            var lineSoftTex = UnitViews.LoadLeiHengTex("FX_Tex_Line2");
            var lineSharpTex = UnitViews.LoadLeiHengTex("FX_T_Shape_Line1");
            var dotTex = UnitViews.LoadLeiHengTex("Fx_T_Shape_Dot_01_hw");
            var noiseTex = UnitViews.LoadLeiHengTex("fx_t_noise_16_hw");
            var dissTex = UnitViews.LoadLeiHengTex("fx_t_noise_15_hw");

            mpb.Clear();
            mpb.SetTexture(MainTexId, lineSoftTex);
            mpb.SetTexture(NoiseTexId, noiseTex);
            mpb.SetColor(CoreColorId, BackCoreColor);
            mpb.SetColor(OuterColorId, BackOuterColor);
            mpb.SetFloat(IntensityId, 1.35f * flashBoost);
            mpb.SetFloat(AlphaId, 1.95f * fadeOut);
            mpb.SetFloat(PhaseId, phase);
            mpb.SetVector(NoiseParamsId, new Vector4(2.4f, 1.0f, -9.5f, 0f));
            mpb.SetFloat(WarpStrengthId, 0.10f);
            mpb.SetFloat(DissolveAmountId, 0f);
            mpb.SetFloat(UseLumaAlphaId, 1f);
            beamLBack.SetPropertyBlock(mpb);
            beamRBack.SetPropertyBlock(mpb);

            mpb.Clear();
            mpb.SetTexture(MainTexId, lineSharpTex);
            mpb.SetTexture(NoiseTexId, noiseTex);
            mpb.SetColor(CoreColorId, MidCoreColor);
            mpb.SetColor(OuterColorId, MidOuterColor);
            mpb.SetFloat(IntensityId, 1.45f * pulse * flashBoost);
            mpb.SetFloat(AlphaId, fadeOut);
            mpb.SetFloat(PhaseId, phase);
            mpb.SetVector(NoiseParamsId, new Vector4(3.6f, 1.0f, -13.0f, 0f));
            mpb.SetFloat(WarpStrengthId, 0.08f);
            mpb.SetFloat(DissolveAmountId, 0f);
            mpb.SetFloat(UseLumaAlphaId, 1f);
            beamLMid.SetPropertyBlock(mpb);
            beamRMid.SetPropertyBlock(mpb);

            mpb.Clear();
            mpb.SetTexture(MainTexId, lineSharpTex);
            mpb.SetColor(CoreColorId, NeedleCoreColor);
            mpb.SetColor(OuterColorId, NeedleOuterColor);
            mpb.SetFloat(IntensityId, 1.85f * pulse * flashBoost);
            mpb.SetFloat(AlphaId, fadeOut);
            mpb.SetFloat(WarpStrengthId, 0f);
            mpb.SetFloat(DissolveAmountId, 0f);
            mpb.SetFloat(UseLumaAlphaId, 1f);
            beamLNeedle.SetPropertyBlock(mpb);
            beamRNeedle.SetPropertyBlock(mpb);

            // 2. Blazing red-white eye flares, additive optical lens streaks & crimson laser shockwave rings
            Vector3 eyeMid = (eyePosL + eyePosR) * 0.5f;
            Vector3 toCam = cam != null ? (cam.transform.position - eyeMid) : -beamFwd;
            if (toCam.sqrMagnitude > 1e-6f) toCam.Normalize();
            else toCam = Vector3.up;

            Vector3 flareBias = toCam * 0.016f;
            float flareSize = 0.125f * pulse * flashBoost * Mathf.Lerp(0.30f, 1f, fadeOut) * invScale;
            flareL.transform.SetPositionAndRotation(eyePosL + flareBias, camRot);
            flareL.transform.localScale = new Vector3(flareSize, flareSize, 1f);
            flareR.transform.SetPositionAndRotation(eyePosR + flareBias, camRot);
            flareR.transform.localScale = new Vector3(flareSize, flareSize, 1f);

            float streakW = 0.52f * flashBoost * pulse * Mathf.Lerp(0.25f, 1f, fadeOut) * invScale;
            float streakH = 0.044f * flashBoost * Mathf.Lerp(0.25f, 1f, fadeOut) * invScale;
            streakL.transform.SetPositionAndRotation(eyePosL + flareBias * 1.15f, camRot * Quaternion.Euler(0f, 0f, -2.5f));
            streakL.transform.localScale = new Vector3(streakW, streakH, 1f);
            streakR.transform.SetPositionAndRotation(eyePosR + flareBias * 1.15f, camRot * Quaternion.Euler(0f, 0f, 2.5f));
            streakR.transform.localScale = new Vector3(streakW, streakH, 1f);

            mpb.Clear();
            mpb.SetTexture(MainTexId, dotTex);
            mpb.SetColor(CoreColorId, FlareCoreColor);
            mpb.SetColor(OuterColorId, FlareOuterColor);
            mpb.SetFloat(IntensityId, 1.55f * pulse * flashBoost);
            mpb.SetFloat(AlphaId, 1.80f * fadeOut);
            mpb.SetFloat(WarpStrengthId, 0f);
            mpb.SetFloat(DissolveAmountId, 0f);
            mpb.SetFloat(UseLumaAlphaId, 1f);
            flareL.SetPropertyBlock(mpb);
            flareR.SetPropertyBlock(mpb);

            mpb.SetColor(CoreColorId, StreakCoreColor);
            mpb.SetColor(OuterColorId, StreakOuterColor);
            mpb.SetFloat(IntensityId, 1.65f * pulse * flashBoost);
            mpb.SetFloat(AlphaId, fadeOut);
            streakL.SetPropertyBlock(mpb);
            streakR.SetPropertyBlock(mpb);

            // Soft volumetric crimson energy pulse waves racing down the twin beams
            mpb.Clear();
            mpb.SetTexture(NoiseTexId, noiseTex);
            mpb.SetTexture(DissolveTexId, dissTex);
            mpb.SetColor(CoreColorId, RingCoreColor);
            mpb.SetColor(MidColorId, RingMidColor);
            mpb.SetColor(OuterColorId, RingOuterColor);
            mpb.SetVector(NoiseParamsId, new Vector4(2.2f, 2.2f, 3.2f, 1.2f));
            mpb.SetFloat(WarpStrengthId, 0.08f);
            mpb.SetFloat(PhaseId, phase * 2.8f);
            mpb.SetFloat(IntensityId, 1.35f * pulse * flashBoost);

            float avgLen = (curLenL + curLenR) * 0.5f;
            Quaternion beamMidRot = Quaternion.LookRotation(beamFwd, headUp);
            for (int i = 0; i < ShockRingCount; i++)
            {
                var ring = shockRings[i];
                if (ring == null) continue;
                float u = Mathf.Repeat(phase * 3.1f + i / (float)ShockRingCount, 1f);
                float dist = Mathf.Lerp(0.45f, Mathf.Max(0.60f, avgLen - 0.15f), u);
                float ringAlpha = Mathf.Sin(u * Mathf.PI) * fadeOut;
                float ringSize = Mathf.Lerp(0.30f, 0.54f, u) * widthMult * invScale;
                ring.transform.SetPositionAndRotation(eyeMid + beamFwd * dist, beamMidRot);
                ring.transform.localScale = new Vector3(ringSize, ringSize, 1f);
                mpb.SetVector(RingParamsId, new Vector4(Mathf.Lerp(0.58f, 0.78f, u), 0.16f, 0.0f, 0.22f));
                mpb.SetFloat(AlphaId, 0.62f * ringAlpha);
                ring.SetPropertyBlock(mpb);
            }

            // 3. Tight crackling red energy tendrils hugging the beams & eye brow
            UpdateBeamBolt(boltL, eyePosL, dirL, sideAxis, headUp, curLenL * boltLenFracL, jitterL, widthMult);
            UpdateBeamBolt(boltR, eyePosR, dirR, sideAxis, headUp, curLenR * boltLenFracR, jitterR, widthMult);
            UpdateBrowArc(browArc, eyePosL, eyePosR, beamFwd, sideAxis, headUp, jitterBrow, widthMult);

            mpb.Clear();
            mpb.SetTexture(MainTexId, lineSharpTex);
            mpb.SetColor(CoreColorId, BoltCoreColor);
            mpb.SetColor(OuterColorId, BoltOuterColor);
            mpb.SetFloat(IntensityId, 1.40f * flashBoost);
            mpb.SetFloat(AlphaId, 1.45f * fadeOut);
            mpb.SetFloat(WarpStrengthId, 0f);
            mpb.SetFloat(DissolveAmountId, 0f);
            mpb.SetFloat(UseLumaAlphaId, 1f);
            boltL.SetPropertyBlock(mpb);
            boltR.SetPropertyBlock(mpb);
            browArc.SetPropertyBlock(mpb);

            // 4. Searing ground-carving burn spot, molten scorch trench, splashing sparks, heat smoke & dynamic light
            bool showImpact = (hitL || hitR) && ignitionT >= 0.85f;
            Vector3 impactPos = (hitL && hitR) ? (hitPosL + hitPosR) * 0.5f : (hitL ? hitPosL : hitPosR);
            UpdateGroundImpact(impactPos, fallbackGroundY, beamFwd, showImpact, camRot, dt, clock, paused, fadeOut, pulse, flashBoost, invScale, dotTex, noiseTex, dissTex, mpb);
        }

        void UpdateGroundImpact(
            Vector3 impactPos,
            float fallbackGroundY,
            Vector3 beamFwd,
            bool showImpact,
            Quaternion camRot,
            float dt,
            float clock,
            bool paused,
            float fadeOut,
            float pulse,
            float flashBoost,
            float invScale,
            Texture2D dotTex,
            Texture2D noiseTex,
            Texture2D dissTex,
            MaterialPropertyBlock mpb)
        {
            if (impactAnchor == null) return;

            if (impactScorchMr != null && impactScorchMr.gameObject.activeSelf != showImpact)
                impactScorchMr.gameObject.SetActive(showImpact);
            if (impactRingMr != null && impactRingMr.gameObject.activeSelf != showImpact)
                impactRingMr.gameObject.SetActive(showImpact);
            if (impactCoreMr != null && impactCoreMr.gameObject.activeSelf != showImpact)
                impactCoreMr.gameObject.SetActive(showImpact);
            if (impactStreakMr != null && impactStreakMr.gameObject.activeSelf != showImpact)
                impactStreakMr.gameObject.SetActive(showImpact);

            if (showImpact)
            {
                Vector3 groundPt = new Vector3(impactPos.x, SampleGroundY(impactPos.x, impactPos.z, fallbackGroundY) + 0.055f, impactPos.z);
                impactAnchor.SetPositionAndRotation(groundPt, Quaternion.identity);

                float scorchSize = (1.05f + 0.14f * Mathf.Sin(phase * 36f)) * Mathf.Lerp(0.35f, 1f, fadeOut) * invScale;
                impactScorchMr.transform.SetPositionAndRotation(groundPt, Quaternion.Euler(90f, phase * 30f, 0f));
                impactScorchMr.transform.localScale = new Vector3(scorchSize, scorchSize, 1f);

                mpb.Clear();
                mpb.SetTexture(MainTexId, dotTex);
                mpb.SetColor(CoreColorId, ImpactScorchCoreColor);
                mpb.SetColor(OuterColorId, ImpactScorchOuterColor);
                mpb.SetFloat(IntensityId, 1.55f * pulse * flashBoost);
                mpb.SetFloat(AlphaId, 1.90f * fadeOut);
                mpb.SetFloat(WarpStrengthId, 0f);
                mpb.SetFloat(DissolveAmountId, 0f);
                mpb.SetFloat(UseLumaAlphaId, 1f);
                impactScorchMr.SetPropertyBlock(mpb);

                // Pulsing ground-flat laser heat shockwave ring around the molten burn point
                if (impactRingMr != null)
                {
                    float rCycle = Mathf.Repeat(phase * 3.8f, 1f);
                    float rScale = Mathf.Lerp(0.55f, 1.55f, rCycle) * Mathf.Lerp(0.35f, 1f, fadeOut) * invScale;
                    impactRingMr.transform.SetPositionAndRotation(groundPt + Vector3.up * 0.015f, Quaternion.Euler(90f, phase * 80f, 0f));
                    impactRingMr.transform.localScale = new Vector3(rScale, rScale, 1f);
                    mpb.Clear();
                    mpb.SetTexture(NoiseTexId, noiseTex);
                    mpb.SetTexture(DissolveTexId, dissTex);
                    mpb.SetColor(CoreColorId, ImpactHotCoreColor);
                    mpb.SetColor(MidColorId, RingMidColor);
                    mpb.SetColor(OuterColorId, RingOuterColor);
                    mpb.SetVector(NoiseParamsId, new Vector4(2.4f, 2.0f, 2.2f, 1.4f));
                    mpb.SetFloat(WarpStrengthId, 0.06f);
                    mpb.SetFloat(PhaseId, phase * 2.5f);
                    mpb.SetVector(RingParamsId, new Vector4(Mathf.Lerp(0.42f, 0.88f, rCycle), Mathf.Lerp(0.11f, 0.045f, rCycle), 0.15f * rCycle, 0.15f * (1f - rCycle)));
                    mpb.SetFloat(IntensityId, 1.85f * flashBoost);
                    mpb.SetFloat(AlphaId, (1f - rCycle) * 0.92f * fadeOut);
                    impactRingMr.SetPropertyBlock(mpb);
                }

                float coreSize = (0.64f + 0.10f * Mathf.Sin(phase * 56f)) * Mathf.Lerp(0.25f, 1f, fadeOut) * invScale;
                impactCoreMr.transform.SetPositionAndRotation(groundPt + Vector3.up * 0.08f, camRot);
                impactCoreMr.transform.localScale = new Vector3(coreSize, coreSize, 1f);

                float streakW = 1.65f * pulse * flashBoost * Mathf.Lerp(0.25f, 1f, fadeOut) * invScale;
                float streakH = 0.125f * flashBoost * Mathf.Lerp(0.25f, 1f, fadeOut) * invScale;
                impactStreakMr.transform.SetPositionAndRotation(groundPt + Vector3.up * 0.10f, camRot);
                impactStreakMr.transform.localScale = new Vector3(streakW, streakH, 1f);

                mpb.Clear();
                mpb.SetTexture(MainTexId, dotTex);
                mpb.SetColor(CoreColorId, ImpactHotCoreColor);
                mpb.SetColor(OuterColorId, ImpactHotOuterColor);
                mpb.SetFloat(IntensityId, 1.90f * pulse * flashBoost);
                mpb.SetFloat(AlphaId, fadeOut);
                mpb.SetFloat(WarpStrengthId, 0f);
                mpb.SetFloat(DissolveAmountId, 0f);
                mpb.SetFloat(UseLumaAlphaId, 1f);
                impactCoreMr.SetPropertyBlock(mpb);
                mpb.SetFloat(IntensityId, 1.65f * pulse * flashBoost);
                impactStreakMr.SetPropertyBlock(mpb);

                if (impactLight != null)
                {
                    impactLight.enabled = fadeOut > 0.05f;
                    impactLight.transform.position = groundPt + Vector3.up * 0.42f;
                    impactLight.intensity = 5.4f * pulse * flashBoost * fadeOut;
                    impactLight.range = 5.4f;
                }

                // Molten laser-carved ground trench trail
                if (scorchTrail != null)
                {
                    scorchTrail.transform.SetPositionAndRotation(groundPt, Quaternion.Euler(90f, 0f, 0f));
                    if (paused)
                    {
                        scorchTrail.emitting = false;
                        scorchTrail.time = 3600f;
                    }
                    else
                    {
                        bool jumped = hasLastImpactPos && (groundPt - lastImpactPos).sqrMagnitude > 36f;
                        if (jumped) scorchTrail.Clear();
                        scorchTrail.time = ScorchTrailLifetime / Mathf.Max(0.1f, clock);
                        scorchTrail.emitting = fadeOut > 0.15f;
                    }
                }
                lastImpactPos = groundPt;
                hasLastImpactPos = true;

                // Splashing fiery molten sparks & laser-ablation heat smoke
                StepImpactParticles(groundPt, beamFwd, dt, clock, paused, fadeOut > 0.12f);
            }
            else
            {
                if (impactLight != null) impactLight.enabled = false;
                if (scorchTrail != null) scorchTrail.emitting = false;
                hasLastImpactPos = false;
                StepImpactParticles(Vector3.zero, beamFwd, dt, clock, paused, emit: false);
            }
        }

        void StepImpactParticles(Vector3 groundPt, Vector3 beamFwd, float dt, float clock, bool paused, bool emit)
        {
            SyncImpactPs(impactSparkPs, clock, paused);
            SyncImpactPs(impactSmokePs, clock, paused);
            if (!emit || paused || dt <= 0f) return;

            if (impactSparkPs != null)
            {
                sparkEmitAccum += dt * ImpactSparkRate;
                int count = Mathf.Min(14, Mathf.FloorToInt(sparkEmitAccum));
                sparkEmitAccum -= count;
                Vector3 kickBack = new Vector3(-beamFwd.x, 0f, -beamFwd.z);
                if (kickBack.sqrMagnitude > 1e-4f) kickBack.Normalize();
                for (int i = 0; i < count; i++)
                {
                    Vector3 randDir = new Vector3(Random.Range(-1f, 1f), Random.Range(0.65f, 1.75f), Random.Range(-1f, 1f)).normalized;
                    Vector3 vel = (randDir * 0.72f + kickBack * 0.28f) * Random.Range(2.8f, 6.8f);
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = groundPt + new Vector3(Random.Range(-0.18f, 0.18f), 0.05f, Random.Range(-0.18f, 0.18f)),
                        velocity = vel,
                        startSize = Random.Range(0.060f, 0.115f),
                        startLifetime = Random.Range(0.18f, 0.36f),
                    };
                    impactSparkPs.Emit(ep, 1);
                }
            }

            if (impactSmokePs != null)
            {
                smokeEmitAccum += dt * ImpactSmokeRate;
                int count = Mathf.Min(3, Mathf.FloorToInt(smokeEmitAccum));
                smokeEmitAccum -= count;
                for (int i = 0; i < count; i++)
                {
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = groundPt + new Vector3(Random.Range(-0.16f, 0.16f), 0.08f, Random.Range(-0.16f, 0.16f)),
                        velocity = new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(0.75f, 1.45f), Random.Range(-0.35f, 0.35f)),
                        startSize = Random.Range(0.24f, 0.42f),
                        startLifetime = Random.Range(0.42f, 0.72f),
                    };
                    impactSmokePs.Emit(ep, 1);
                }
            }
        }

        static void SyncImpactPs(ParticleSystem ps, float clock, bool paused)
        {
            if (ps == null) return;
            var main = ps.main;
            main.simulationSpeed = Mathf.Max(0.01f, clock);
            if (paused)
            {
                if (!ps.isPaused) ps.Pause(true);
            }
            else if (!ps.isPlaying || ps.isPaused)
            {
                ps.Play(true);
            }
        }

        static void SetBeamTransform(MeshRenderer mr, Vector3 origin, Quaternion rot, float halfWidth, float length)
        {
            mr.transform.SetPositionAndRotation(origin, rot);
            mr.transform.localScale = new Vector3(halfWidth, halfWidth, length);
        }

        static float SampleGroundY(float x, float z, float fallbackY) =>
            MapWorld.Current != null ? MapWorld.Current.GroundHeightWorld(x, z) : fallbackY;

        static bool TraceGroundImpact(Vector3 origin, Vector3 dir, float maxDist, float fallbackGroundY, out Vector3 hitPos, out float hitDist)
        {
            const int steps = 14;
            float prevT = 0f;
            for (int i = 1; i <= steps; i++)
            {
                float t = maxDist * (i / (float)steps);
                Vector3 p = origin + dir * t;
                float gy = SampleGroundY(p.x, p.z, fallbackGroundY);
                if (p.y <= gy)
                {
                    float lo = prevT, hi = t;
                    for (int b = 0; b < 5; b++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        Vector3 mp = origin + dir * mid;
                        if (mp.y <= SampleGroundY(mp.x, mp.z, fallbackGroundY)) hi = mid;
                        else lo = mid;
                    }
                    hitDist = hi;
                    hitPos = origin + dir * hi;
                    hitPos.y = SampleGroundY(hitPos.x, hitPos.z, fallbackGroundY);
                    return true;
                }
                prevT = t;
            }
            hitDist = maxDist;
            hitPos = origin + dir * maxDist;
            return false;
        }

        static void ResolveEyeGeometry(
            Transform unitTransform,
            Transform headBone,
            Transform eyeL,
            Transform eyeR,
            Vector3 fallbackForward,
            float fallbackHeadHeight,
            out Vector3 eyePosL,
            out Vector3 eyePosR,
            out Vector3 beamFwd,
            out Vector3 headUp,
            out Vector3 sideAxis)
        {
            var refHead = headBone != null ? headBone : (eyeL != null ? eyeL.parent : null);
            Vector3 rawFwd = refHead != null ? refHead.forward : fallbackForward;
            if (rawFwd.sqrMagnitude < 1e-5f) rawFwd = Vector3.forward;
            else rawFwd.Normalize();

            headUp = refHead != null ? refHead.up : Vector3.up;
            if (headUp.sqrMagnitude < 1e-5f) headUp = Vector3.up;
            else headUp.Normalize();

            if (eyeL != null && eyeR != null)
            {
                // Matches UnitViews.LeiHengFx.cs calibrated eye-surface offset on lei_heng.fbx.
                Vector3 eyeOff = rawFwd * 0.076f + headUp * 0.011f;
                eyePosL = eyeL.position + eyeOff;
                eyePosR = eyeR.position + eyeOff;
                sideAxis = eyePosR - eyePosL;
                if (sideAxis.sqrMagnitude > 1e-6f) sideAxis.Normalize();
                else sideAxis = Vector3.Cross(headUp, rawFwd).normalized;
            }
            else
            {
                Vector3 baseHead = refHead != null
                    ? refHead.position + headUp * 0.115f
                    : unitTransform.position + Vector3.up * (fallbackHeadHeight > 0.2f ? fallbackHeadHeight : 1.95f);
                sideAxis = Vector3.Cross(headUp, rawFwd);
                if (sideAxis.sqrMagnitude > 1e-6f) sideAxis.Normalize();
                else sideAxis = unitTransform.right;
                Vector3 center = baseHead + rawFwd * 0.11f;
                eyePosL = center - sideAxis * 0.033f;
                eyePosR = center + sideAxis * 0.033f;
            }

            // Aim lasers cleanly downward into the ground ~6.5-7.5 m ahead so they carve a fiery scorch trench.
            Vector3 horizFwd = new Vector3(rawFwd.x, 0f, rawFwd.z);
            if (horizFwd.sqrMagnitude < 1e-5f)
                horizFwd = new Vector3(fallbackForward.x, 0f, fallbackForward.z);
            if (horizFwd.sqrMagnitude > 1e-5f) horizFwd.Normalize();
            else horizFwd = Vector3.forward;

            float pitchY = Mathf.Clamp(TargetPitchY + rawFwd.y * 0.25f, MinPitchY, MaxPitchY);
            beamFwd = new Vector3(horizFwd.x, pitchY, horizFwd.z).normalized;

            Vector3 rightOrtho = Vector3.Cross(headUp, beamFwd);
            if (rightOrtho.sqrMagnitude > 1e-5f)
                headUp = Vector3.Cross(beamFwd, rightOrtho.normalized).normalized;
        }

        static void UpdateBeamBolt(
            LineRenderer lr,
            Vector3 origin,
            Vector3 dir,
            Vector3 right,
            Vector3 up,
            float length,
            Vector2[] jitter,
            float widthMult)
        {
            if (lr == null) return;
            lr.startWidth = 0.095f * widthMult;
            lr.endWidth = 0.022f * widthMult;
            for (int i = 0; i < BoltPoints; i++)
            {
                float t = i / (float)(BoltPoints - 1);
                Vector3 p = origin + dir * (length * t) + right * jitter[i].x + up * jitter[i].y;
                lr.SetPosition(i, p);
            }
        }

        static void UpdateBrowArc(
            LineRenderer lr,
            Vector3 eyePosL,
            Vector3 eyePosR,
            Vector3 fwd,
            Vector3 right,
            Vector3 up,
            Vector2[] jitter,
            float widthMult)
        {
            if (lr == null) return;
            lr.startWidth = 0.055f * widthMult;
            lr.endWidth = 0.055f * widthMult;
            Vector3 mid = (eyePosL + eyePosR) * 0.5f + fwd * 0.02f;
            const float halfSpan = 0.20f;
            for (int i = 0; i < BrowArcPoints; i++)
            {
                float t = i / (float)(BrowArcPoints - 1);
                float x = Mathf.Lerp(-halfSpan, halfSpan, t);
                Vector3 p = mid + right * x + fwd * Mathf.Abs(jitter[i].x) + up * jitter[i].y;
                lr.SetPosition(i, p);
            }
        }
    }
}
