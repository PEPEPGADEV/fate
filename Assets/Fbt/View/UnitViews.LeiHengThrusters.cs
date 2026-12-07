using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class LeiHengThrusterRig
        {
            public Transform Root;
            public MeshRenderer BackMr;
            public MeshRenderer AddMr;
            public ParticleSystem ExhaustPs;
            public float EmitAccum;
            public float Power;
            public LeiHengAmmoKind LastAmmo;
            public bool LastWasCombo;
            public Vector3 LastWorldPos;
            public bool HasLastPos;
            public bool Visible;
            public bool WasPaused;
        }

        // Exact 6 golden rocket-thruster nozzle bores on Gunblade in Weapon_R local space
        // (measured directly from Assets/Art/Heroes/lei_heng/lei_heng.fbx).
        static readonly Vector3[] LhNozzleMouths =
        {
            new Vector3(0.0393f, 0.4395f, 0.0028f),
            new Vector3(0.0383f, 0.5725f, 0.0027f),
            new Vector3(0.0558f, 0.7188f, 0.0039f),
            new Vector3(0.0780f, 0.8573f, 0.0055f),
            new Vector3(0.1019f, 1.0103f, 0.0072f),
            new Vector3(0.1505f, 1.1585f, 0.0106f),
        };

        // Blade spine sits at +4.0 deg yaw in Weapon_R space; jets fire straight out the golden pipes.
        static readonly Vector3 LhNozzleDir = new Vector3(0.9975f, 0f, 0.0705f);
        static readonly float[] LhNozzleLengths = { 0.36f, 0.43f, 0.50f, 0.57f, 0.65f, 0.74f };
        static readonly float[] LhNozzleSeeds = { 0.03f, 0.21f, 0.42f, 0.61f, 0.79f, 0.94f };

        static Mesh lhThrusterPlumeMesh;
        static Material lhThrusterBackMat;
        static Material lhThrusterAddMat;
        static Material lhThrusterSparkPsMat;

        static void EnsureLeiHengThrusterAssets()
        {
            EnsureSharedLeiHengVfxAssets();
            if (lhThrusterPlumeMesh == null)
                lhThrusterPlumeMesh = BuildLeiHengThrusterPlumeMesh();

            if (lhThrusterBackMat == null)
            {
                var sh = ResolveLeiHengShader("Fbt/LeiHengVfx", "Vfx/LeiHengVfxRef");

                lhThrusterBackMat = MakeLeiHengMat(sh, "LeiHengThrusterBack", 3051);
                lhThrusterBackMat.SetFloat("_Mode", 4f);
                lhThrusterBackMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                lhThrusterBackMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);

                lhThrusterAddMat = MakeLeiHengMat(sh, "LeiHengThrusterAdd", 3055);
                lhThrusterAddMat.SetFloat("_Mode", 4f);
                lhThrusterAddMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                lhThrusterAddMat.SetFloat("_DstBlend", (float)BlendMode.One);

                lhThrusterSparkPsMat = MakeLhMode3Mat(sh, "LeiHengThrusterSparks", 3056, additive: true,
                    "Fx_T_Shape_Dot_01_hw", new Color(2.8f, 2.8f, 2.8f, 1f), new Color(1.5f, 1.5f, 1.5f, 1f), 1.35f);
            }
        }

        static void DisposeLeiHengThrusterAssets()
        {
            DestroyRuntimeObj(ref lhThrusterPlumeMesh);
            DestroyRuntimeObj(ref lhThrusterBackMat);
            DestroyRuntimeObj(ref lhThrusterAddMat);
            DestroyRuntimeObj(ref lhThrusterSparkPsMat);
        }

        static Mesh BuildLeiHengThrusterPlumeMesh()
        {
            // Per nozzle: 3 crossed longitudinal jet-plume fins + 2 crossed bore-flare quads = 5 quads = 20 verts, 30 tris.
            const int finsPerNozzle = 3;
            const int boreQuadsPerNozzle = 2;
            const int quadsPerNozzle = finsPerNozzle + boreQuadsPerNozzle;
            int nozzleCount = LhNozzleMouths.Length;
            int totalQuads = nozzleCount * quadsPerNozzle;

            var verts = new Vector3[totalQuads * 4];
            var norms = new Vector3[totalQuads * 4];
            var uvs = new Vector2[totalQuads * 4];
            var cols = new Color[totalQuads * 4];
            var tris = new int[totalQuads * 6];

            Vector3 dir = LhNozzleDir.normalized;
            Vector3 up = Vector3.up;
            Vector3 side = Vector3.Cross(up, dir).normalized;
            int qIdx = 0;

            for (int n = 0; n < nozzleCount; n++)
            {
                Vector3 mouth = LhNozzleMouths[n];
                float len = LhNozzleLengths[n];
                float seed = LhNozzleSeeds[n];
                float power = Mathf.Lerp(0.84f, 1.08f, n / (float)(nozzleCount - 1));
                float rMouth = 0.036f;
                float rTail = Mathf.Lerp(0.088f, 0.132f, n / (float)(nozzleCount - 1));
                Vector3 origin = mouth - dir * 0.014f;
                Vector3 tip = mouth + dir * len;

                var plumeCol = new Color(seed, power, 0f, 1f);
                for (int f = 0; f < finsPerNozzle; f++)
                {
                    float a = f * Mathf.PI / finsPerNozzle;
                    Vector3 perp = up * Mathf.Cos(a) + side * Mathf.Sin(a);
                    int v = qIdx * 4;
                    verts[v]     = origin - perp * rMouth;
                    verts[v + 1] = origin + perp * rMouth;
                    verts[v + 2] = tip    + perp * rTail;
                    verts[v + 3] = tip    - perp * rTail;
                    norms[v] = norms[v + 1] = norms[v + 2] = norms[v + 3] = mouth;
                    uvs[v]     = new Vector2(0f, 0f);
                    uvs[v + 1] = new Vector2(0f, 1f);
                    uvs[v + 2] = new Vector2(1f, 1f);
                    uvs[v + 3] = new Vector2(1f, 0f);
                    cols[v] = cols[v + 1] = cols[v + 2] = cols[v + 3] = plumeCol;
                    int t = qIdx * 6;
                    tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
                    tris[t + 3] = v; tris[t + 4] = v + 3; tris[t + 5] = v + 2;
                    qIdx++;
                }

                // Sleek nozzle-bore combustion flare right at the golden pipe mouth (elongated along jet axis)
                var boreCol = new Color(seed, power, 1f, 1f);
                float flareR = 0.052f;
                float flareLen = 0.068f;
                Vector3 borePos = mouth + dir * 0.018f;
                for (int b = 0; b < boreQuadsPerNozzle; b++)
                {
                    Vector3 axA = b == 0 ? up : side;
                    Vector3 axB = b == 0 ? dir : up;
                    float radA = flareR;
                    float radB = b == 0 ? flareLen : flareR;
                    int v = qIdx * 4;
                    verts[v]     = borePos - axA * radA - axB * radB;
                    verts[v + 1] = borePos + axA * radA - axB * radB;
                    verts[v + 2] = borePos + axA * radA + axB * radB;
                    verts[v + 3] = borePos - axA * radA + axB * radB;
                    norms[v] = norms[v + 1] = norms[v + 2] = norms[v + 3] = mouth;
                    uvs[v]     = new Vector2(0f, 0f);
                    uvs[v + 1] = new Vector2(1f, 0f);
                    uvs[v + 2] = new Vector2(1f, 1f);
                    uvs[v + 3] = new Vector2(0f, 1f);
                    cols[v] = cols[v + 1] = cols[v + 2] = cols[v + 3] = boreCol;
                    int t = qIdx * 6;
                    tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
                    tris[t + 3] = v; tris[t + 4] = v + 3; tris[t + 5] = v + 2;
                    qIdx++;
                }
            }

            var m = new Mesh { name = "LeiHengThrusterPlumes", hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.colors = cols;
            m.triangles = tris;
            m.bounds = new Bounds(new Vector3(0.45f, 0.80f, 0.03f), new Vector3(1.8f, 1.3f, 0.8f));
            return m;
        }

        static LeiHengThrusterRig CreateLeiHengThrusterRig(Transform weaponBone)
        {
            EnsureLeiHengThrusterAssets();
            var rootGo = new GameObject("LeiHengThrusterJets");
            rootGo.transform.SetParent(weaponBone, false);
            rootGo.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);

            var backMr = CreateLeiHengRigRenderer(rootGo.transform, "JetPlumeBack", lhThrusterPlumeMesh, lhThrusterBackMat, Vector3.zero);
            var addMr = CreateLeiHengRigRenderer(rootGo.transform, "JetPlumeAdd", lhThrusterPlumeMesh, lhThrusterAddMat, Vector3.zero);

            var psGo = new GameObject("JetExhaustSparks");
            psGo.transform.SetParent(rootGo.transform, false);
            var ps = psGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.095f);
            main.gravityModifier = 0f;
            main.maxParticles = 160;

            var em = ps.emission;
            em.enabled = false; // Emitted precisely from all 6 nozzle mouths via EmitParams

            var damp = ps.limitVelocityOverLifetime;
            damp.enabled = true;
            damp.limit = 0.2f;
            damp.dampen = 0.22f;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, LhCurve3(1.0f, 0.35f, 0.78f, 0.05f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var alphaFade = new Gradient();
            alphaFade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.75f, 0.45f), new GradientAlphaKey(0f, 1f) });
            col.color = alphaFade;

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            ConfigureRigRend(rend, lhThrusterSparkPsMat);
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.velocityScale = 0.055f;
            rend.lengthScale = 1.45f;

            return new LeiHengThrusterRig { Root = rootGo.transform, BackMr = backMr, AddMr = addMr, ExhaustPs = ps };
        }

        static void HideLeiHengThrusterRig(LeiHengThrusterRig rig)
        {
            if (rig == null) return;
            rig.Visible = false;
            rig.HasLastPos = false;
            rig.EmitAccum = 0f;
            rig.Power = 0f;
            if (rig.Root != null && rig.Root.gameObject.activeSelf) rig.Root.gameObject.SetActive(false);
            StopPs(rig.ExhaustPs);
        }

        static void DestroyLeiHengThrusterRig(ref LeiHengThrusterRig rig)
        {
            if (rig == null) return;
            if (rig.Root != null) Destroy(rig.Root.gameObject);
            rig = null;
        }

        /// <summary>
        /// Sword thruster vents &amp; chamber heat ignite ONLY during attacks, dash windups, active dashes, and G-Combo
        /// (explicitly OFF while idle/moving, reloading D, or casting F Prey).
        /// </summary>
        static bool ResolveLeiHengThrusterIgnition(
            Entry e, Unit unit, LeiHengFxState fx, LeiHengAmmoKind loadedAmmo, out LeiHengAmmoKind thrusterAmmo, out bool isComboOverdrive, out bool hardCut)
        {
            thrusterAmmo = LeiHengAmmoKind.None;
            isComboOverdrive = false;
            hardCut = false;
            if (unit == null || !unit.IsAlive || Simulation.HasUndispellableStun(unit)
                || (Simulation.IsEffectivelyStunned(unit) && !(e != null && e.ActionIgnoresStun && e.ActionRemaining > 0f)))
            {
                hardCut = true;
                return false;
            }

            if (unit.Casting is LeiHengD or LeiHengF)
            {
                hardCut = true;
                return false;
            }

            var gc = LeiHengCombo.Of(unit);
            if (unit.Casting is LeiHengCombo
                || (gc != null && gc.Active && (gc.Stage != LeiHengComboStage.FinisherHold || gc.StageProgress < 0.55f)))
            {
                thrusterAmmo = LeiHengAmmoKind.Savage;
                isComboOverdrive = true;
                return true;
            }

            Ability dashAb = unit.Dash != null && (uint)unit.Dash.AbilityIndex < (uint)unit.Abilities.Count
                ? unit.Abilities[unit.Dash.AbilityIndex]
                : null;
            if (dashAb is LeiHengSlashDashBase sdDash) { thrusterAmmo = sdDash.ActiveDashAmmo; return thrusterAmmo != LeiHengAmmoKind.None; }
            if (dashAb is LeiHengR rDash) { thrusterAmmo = rDash.LeapAmmo; return thrusterAmmo != LeiHengAmmoKind.None; }
            if (dashAb is LeiHengT tDash) { thrusterAmmo = tDash.ActiveDashAmmo; return thrusterAmmo != LeiHengAmmoKind.None; }
            if (dashAb is LeiHengD) { thrusterAmmo = loadedAmmo != LeiHengAmmoKind.None ? loadedAmmo : LeiHengAmmoKind.Tigermark; return true; }

            if (unit.Casting is LeiHengSlashDashBase or LeiHengQRecast or LeiHengWRecast or LeiHengE or LeiHengR)
            {
                thrusterAmmo = loadedAmmo;
                return thrusterAmmo != LeiHengAmmoKind.None;
            }

            if (LeiHengQ.Of(unit)?.FlurryHitsRemaining > 0
                || LeiHengW.Of(unit)?.FlurryHitsRemaining > 0
                || LeiHengWRecast.Of(unit)?.PendingSecondSlash == true
                || LeiHengD.Of(unit)?.CounterHitsRemaining > 0)
            {
                thrusterAmmo = loadedAmmo;
                return thrusterAmmo != LeiHengAmmoKind.None;
            }

            var le = LeiHengE.Of(unit);
            if (le != null && le.Stage != LeiHengEStage.None)
            {
                var eAmmo = fx != null ? fx.LastEAmmo : LeiHengAmmoKind.None;
                thrusterAmmo = eAmmo != LeiHengAmmoKind.None ? eAmmo : loadedAmmo;
                return thrusterAmmo != LeiHengAmmoKind.None;
            }

            var lr = LeiHengR.Of(unit);
            if (lr != null && lr.Leaping)
            {
                thrusterAmmo = lr.LeapAmmo;
                return thrusterAmmo != LeiHengAmmoKind.None;
            }

            if (unit.AttackSwingRemaining > 0f)
            {
                thrusterAmmo = loadedAmmo;
                return thrusterAmmo != LeiHengAmmoKind.None;
            }

            if (e != null && e.ActionRemaining > 0f && !string.IsNullOrEmpty(e.Clip))
            {
                if (e.Clip == "skill_1_q1" || e.Clip == "skill_1_q2")
                {
                    var q2 = LeiHengQRecast.Of(unit);
                    var w2 = LeiHengWRecast.Of(unit);
                    thrusterAmmo = loadedAmmo != LeiHengAmmoKind.None ? loadedAmmo
                        : (w2 != null && w2.LastExecutedAmmo != LeiHengAmmoKind.None ? w2.LastExecutedAmmo
                        : (q2 != null ? q2.LastExecutedAmmo : LeiHengAmmoKind.None));
                    return thrusterAmmo != LeiHengAmmoKind.None;
                }
                if (e.Clip == "skill_3") { thrusterAmmo = loadedAmmo; return thrusterAmmo != LeiHengAmmoKind.None; }
                if (e.Clip == "skill_2" && le != null) { thrusterAmmo = fx != null ? fx.LastEAmmo : loadedAmmo; return thrusterAmmo != LeiHengAmmoKind.None; }
                if (e.Clip == "tanglecleaver" && lr != null && e.ActionRemaining > 0.30f) { thrusterAmmo = fx != null && fx.LastRSlamAmmo != LeiHengAmmoKind.None ? fx.LastRSlamAmmo : lr.LeapAmmo; return thrusterAmmo != LeiHengAmmoKind.None; }
                if ((e.Clip == "attack_1" || e.Clip == "attack_2") && e.ActionRemaining > 0.25f) { thrusterAmmo = loadedAmmo; return thrusterAmmo != LeiHengAmmoKind.None; }
            }

            return false;
        }

        void UpdateLeiHengThrusterRig(
            LeiHengLoadoutView lv, LeiHengFxState fx,
            bool igniteOn, LeiHengAmmoKind activeAmmo, bool comboOverdrive, bool hardCut, bool isDashing, float clock)
        {
            if (lv.WeaponBone == null) return;
            var rig = fx.Thrusters;
            if (!igniteOn && (rig == null || rig.Root == null)) return;

            if (rig == null || rig.Root == null)
                fx.Thrusters = rig = CreateLeiHengThrusterRig(lv.WeaponBone);

            if (rig.Root.parent != lv.WeaponBone)
            {
                rig.Root.SetParent(lv.WeaponBone, false);
                rig.Root.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }

            float dt = wasWorldPaused ? 0f : frameDt * clock;
            if (igniteOn)
            {
                rig.LastAmmo = activeAmmo;
                rig.LastWasCombo = comboOverdrive;
                rig.Power = rig.Power <= 0f ? 0.55f : Mathf.MoveTowards(rig.Power, 1f, dt * 16f);
            }
            else if (hardCut)
            {
                rig.Power = 0f;
            }
            else
            {
                rig.Power = Mathf.MoveTowards(rig.Power, 0f, dt * 10f);
            }

            bool plumesOn = rig.Power > 0.01f && rig.LastAmmo != LeiHengAmmoKind.None;
            bool hasParticles = rig.ExhaustPs != null && rig.ExhaustPs.particleCount > 0;
            if (!plumesOn && !hasParticles)
            {
                if (rig.Root.gameObject.activeSelf) rig.Root.gameObject.SetActive(false);
                rig.Visible = false;
                rig.HasLastPos = false;
                rig.EmitAccum = 0f;
                rig.WasPaused = wasWorldPaused;
                return;
            }

            if (!rig.Root.gameObject.activeSelf) rig.Root.gameObject.SetActive(true);
            rig.Visible = true;
            SetRigActive(rig.BackMr, plumesOn);
            SetRigActive(rig.AddMr, plumesOn);

            bool comboActive = rig.LastWasCombo;
            bool sav = rig.LastAmmo == LeiHengAmmoKind.Savage;

            if (plumesOn)
            {
                float p = rig.Power;
                float lenScale = (comboActive ? 2.05f : (sav ? 1.52f : 1.24f)) * Mathf.Lerp(0.38f, 1.0f, p);
                float widthScale = (comboActive ? 1.35f : (sav ? 1.25f : 1.08f)) * Mathf.Lerp(0.55f, 1.0f, p);
                var jetScaleParams = new Vector4(lenScale, widthScale, 0f, 0f);

                // Colors: vivid rose-pink/magenta on Savage (including G combo overdrive); rocket-orange on Tigermark.
                Color coreCol, midCol, outerCol, backMid, backOuter;
                if (sav)
                {
                    float boost = comboActive ? 1.12f : 1.0f;
                    coreCol   = new Color(5.6f * boost, 3.50f * boost, 4.10f * boost, 1f);
                    midCol    = new Color(5.0f * boost, 0.44f * boost, 1.12f * boost, 1f);
                    outerCol  = new Color(3.5f * boost, 0.10f * boost, 0.52f * boost, 1f);
                    backMid   = new Color(1.00f, 0.20f, 0.46f, 1f);
                    backOuter = new Color(0.76f, 0.05f, 0.24f, 1f);
                }
                else
                {
                    coreCol   = new Color(5.2f, 3.90f, 1.55f, 1f);
                    midCol    = new Color(4.6f, 1.08f, 0.06f, 1f);
                    outerCol  = new Color(2.9f, 0.26f, 0.02f, 1f);
                    backMid   = new Color(0.98f, 0.38f, 0.04f, 1f);
                    backOuter = new Color(0.70f, 0.12f, 0.01f, 1f);
                }

                float intensity = (comboActive ? 2.40f : (sav ? 2.05f : 1.76f)) * p;
                var mainTex = LoadLeiHengTex("Fx_T_Shape_LineFlash_01");
                var noiseTex = LoadLeiHengTex("fx_t_noise_16_hw");
                var dissTex = LoadLeiHengTex("fx_t_noise_20_hw");
                var noiseParams = new Vector4(1.45f, 1.15f, sav ? 5.6f : 4.5f, 0f);

                block.Clear();
                block.SetTexture(LhMainTexId, mainTex);
                block.SetTexture(LhNoiseTexId, noiseTex);
                block.SetTexture(LhDissolveTexId, dissTex);
                block.SetColor(LhCoreColorId, coreCol);
                block.SetColor(LhMidColorId, backMid);
                block.SetColor(LhOuterColorId, backOuter);
                block.SetVector(LhNoiseParamsId, noiseParams);
                block.SetVector(LhRingParamsId, jetScaleParams);
                block.SetFloat(LhWarpStrengthId, 0.14f);
                block.SetFloat(LhPhaseId, fx.Phase);
                block.SetFloat(LhIntensityId, 1.0f);
                block.SetFloat(LhAlphaId, (comboActive ? 0.96f : 0.92f) * p);
                rig.BackMr.SetPropertyBlock(block);

                block.SetColor(LhMidColorId, midCol);
                block.SetColor(LhOuterColorId, outerCol);
                block.SetFloat(LhIntensityId, intensity);
                block.SetFloat(LhAlphaId, p);
                rig.AddMr.SetPropertyBlock(block);
            }

            // World-space supersonic exhaust sparks emitted only while actively ignited; existing particles fade naturally!
            Vector3 wepWorldPos = lv.WeaponBone.position;
            bool jumped = rig.HasLastPos && (wepWorldPos - rig.LastWorldPos).sqrMagnitude > 36f;
            rig.LastWorldPos = wepWorldPos;
            rig.HasLastPos = true;
            if (jumped && rig.ExhaustPs != null) rig.ExhaustPs.Clear(true);

            SyncLeiHengPs(rig.ExhaustPs, true, wasWorldPaused, rig.WasPaused, clock);
            if (igniteOn && !wasWorldPaused && rig.ExhaustPs != null && dt > 0f)
            {
                float emitRate = (comboActive ? 115f : (sav ? 96f : 62f)) * (isDashing ? 1.55f : 1f);
                rig.EmitAccum += dt * emitRate;
                int count = Mathf.Min(20, Mathf.FloorToInt(rig.EmitAccum));
                if (count > 0)
                {
                    rig.EmitAccum -= count;
                    Vector3 worldDir = lv.WeaponBone.TransformDirection(LhNozzleDir).normalized;
                    Vector3 worldUp = lv.WeaponBone.up;
                    Vector3 worldSide = lv.WeaponBone.forward;

                    Color cHot = sav ? new Color(1.0f, 0.74f, 0.88f, 1f) : new Color(1.0f, 0.88f, 0.44f, 1f);
                    Color cMid = sav ? new Color(1.0f, 0.22f, 0.56f, 1f) : new Color(1.0f, 0.40f, 0.04f, 1f);
                    Color cDeep = sav ? new Color(0.90f, 0.08f, 0.34f, 1f) : new Color(0.88f, 0.16f, 0.01f, 1f);

                    var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
                    for (int k = 0; k < count; k++)
                    {
                        int nIdx = Random.Range(0, LhNozzleMouths.Length);
                        Vector3 mouthW = lv.WeaponBone.TransformPoint(LhNozzleMouths[nIdx]);
                        bool wakeEmber = isDashing && (k & 1) == 0;
                        Vector3 spread = wakeEmber
                            ? (worldDir * 0.45f + Random.insideUnitSphere * 0.75f).normalized
                            : (worldDir + worldUp * Random.Range(-0.14f, 0.14f) + worldSide * Random.Range(-0.14f, 0.14f)).normalized;
                        float speed = wakeEmber
                            ? Random.Range(1.4f, 3.8f) * (sav ? 1.18f : 1.0f)
                            : Random.Range(3.8f, 7.6f) * (sav ? 1.22f : 1.0f);
                        float roll = Random.value;
                        ep.position = mouthW + worldDir * Random.Range(0.01f, wakeEmber ? 0.16f : 0.05f);
                        ep.velocity = spread * speed + (wakeEmber ? Vector3.up * Random.Range(0.3f, 1.1f) : Vector3.zero);
                        ep.startLifetime = (wakeEmber ? Random.Range(0.28f, 0.48f) : Random.Range(0.11f, 0.22f)) * (sav ? 1.15f : 1.0f);
                        ep.startSize = (wakeEmber ? Random.Range(0.055f, 0.115f) : Random.Range(0.042f, 0.088f)) * (sav ? 1.18f : 1.0f);
                        ep.startColor = roll < 0.35f ? cHot : (roll < 0.78f ? cMid : cDeep);
                        rig.ExhaustPs.Emit(ep, 1);
                    }
                }
            }
            else if (!igniteOn)
            {
                rig.EmitAccum = 0f;
            }
            rig.WasPaused = wasWorldPaused;
        }
    }
}
