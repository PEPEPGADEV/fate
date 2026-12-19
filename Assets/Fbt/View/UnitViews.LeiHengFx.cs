using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class LeiHengFxState
        {
            public Transform CigarBone, YokeBone, HeadBone, ChestBone, EyeL, EyeR, BladeBaseAnchor, BladeTipAnchor;
            public bool BonesSearched, WasReloading, ReloadShellEjected, ReloadSlamFlashed, InCombat, WasPaused;
            public readonly LeiHengCigarRig Cigar = new LeiHengCigarRig();
            public VfxPlayer.BladeRibbon BladeRibbon;
            public MeshRenderer ChamberGlowMr, EyeLGlintMr, EyeRGlintMr;
            public LeiHengThrusterRig Thrusters;
            public LeiHengSwordTrailRig SwordTrail;
            public TrailRenderer OverdriveTrail;
            public float EChargeAccum, ECoilAccum, RLeapTrailAccum, OverdriveWindAccum, Phase;
            public GameObject DProcGo;
            public Material DProcMat;
            public float DProcElapsed, DProcAspect = 16f / 9f;
            public LeiHengEyeLaserRig EyeLasers;
            public LeiHengAmmoKind LastQAmmo, LastEAmmo, LastRSlamAmmo;
            public Vector3 LastRibbonPos, LastOverdrivePos, LastOdTrailPos;
            public bool HasLastRibbonPos, HasLastOverdrivePos, HasLastOdTrailPos;
        }

        static readonly Vector3 LhBladeBaseOffset = new Vector3(0f, 0.42f, 0f), LhBladeTipOffset = new Vector3(0f, 1.35f, 0f);
        static readonly Color LhRibbonSavage = new Color(1f, 0.30f, 0.68f, 0.95f), LhRibbonTigermark = new Color(1f, 0.62f, 0.12f, 0.85f), LhRibbonSteel = new Color(0.95f, 0.88f, 0.78f, 0.65f);

        const string LhDProcImagePath = "Hud/lei_heng_d_proc";
        const float LhDProcDuration = 3.0f;
        const float LhDProcHeight = 1.45f;
        const float LhDProcHeadOffsetY = 2.35f;
        const float LhDProcFallbackOffsetY = 2.00f;
        const float LhDProcFloatY = 0.28f;
        static Texture2D lhDProcTex;
        static Material lhCigarSmokePsMat, lhBladeFlamePsMat, lhOverdriveTrailMat;
        static Gradient lhGradBurnLow, lhGradBurnMid, lhGradBurnWhiteHeat, lhGradCigarSmoke, lhGradOverdriveTrail;

        static LeiHengFxState EnsureLeiHengFxState(LeiHengLoadoutView lv) => lv.Fx ??= new LeiHengFxState();
        static AnimationCurve LhCurve3(float v0, float t1, float v1, float v2) => new AnimationCurve(new Keyframe(0f, v0), new Keyframe(t1, v1), new Keyframe(1f, v2));
        static void SetRigActive(Component c, bool on) { if (c != null && c.gameObject.activeSelf != on) c.gameObject.SetActive(on); }
        static void StopPs(ParticleSystem ps) { if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
        static void StopTrail(TrailRenderer tr) { if (tr != null) { tr.emitting = false; tr.time = 0.26f; tr.Clear(); } }
        static void DestroyRigGo(Component c) { if (c != null) Destroy(c.gameObject); }

        static Material MakeLhMode3Mat(Shader sh, string name, int queue, bool additive, string mainTex, Color core, Color outer, float intensity, string noiseTex = null, float warp = 0f)
        {
            var m = MakeLeiHengMat(sh, name, queue);
            m.SetFloat("_Mode", 3f); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_UseLumaAlpha", 1f); m.SetFloat("_DissolveAmount", 0f); m.SetFloat("_WarpStrength", warp); m.SetTexture(LhMainTexId, LoadLeiHengTex(mainTex));
            if (noiseTex != null) { m.SetTexture(LhNoiseTexId, LoadLeiHengTex(noiseTex)); m.SetVector(LhNoiseParamsId, new Vector4(2.2f, 1f, 0f, 0f)); }
            m.SetColor(LhCoreColorId, core); m.SetColor(LhOuterColorId, outer); m.SetFloat(LhIntensityId, intensity);
            return m;
        }

        static Gradient BuildLhGradient(Color c0, float a0, Color c1, float a1, Color c2, float a2, bool fadeIn = true)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c0, 0f), new GradientColorKey(c1, 0.46f), new GradientColorKey(c2, 1f) },
                fadeIn ? new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(a0, 0.16f), new GradientAlphaKey(a1, 0.50f), new GradientAlphaKey(a2, 0.82f), new GradientAlphaKey(0f, 1f) }
                       : new[] { new GradientAlphaKey(a0, 0f), new GradientAlphaKey(a1, 0.48f), new GradientAlphaKey(a2, 1f) });
            return g;
        }

        static void EnsureLeiHengFxMaterials()
        {
            EnsureSharedLeiHengVfxAssets();
            if (lhCigarSmokePsMat == null)
            {
                var sh = ResolveLeiHengShader("Fbt/LeiHengVfx", "Vfx/LeiHengVfxRef");
                lhCigarSmokePsMat = MakeLhMode3Mat(sh, "LeiHengCigarSmokePs", 3049, false, "FX_Tex_Smoke3", new Color(0.84f, 0.83f, 0.86f, 1f), new Color(0.46f, 0.45f, 0.48f, 1f), 1.0f);
                lhBladeFlamePsMat = MakeLhMode3Mat(sh, "LeiHengBladeFlamePs", 3054, true, "Fx_T_Shape_Fire_01_2x2_0", new Color(2.6f, 2.6f, 2.6f, 1f), new Color(1.35f, 1.35f, 1.35f, 1f), 1.15f);
                lhOverdriveTrailMat = MakeLhMode3Mat(sh, "LeiHengOverdriveTrail", 3057, true, "FX_Tex_Line2", new Color(2.2f, 1.5f, 0.9f, 1f), new Color(1.5f, 0.22f, 0.24f, 1f), 1.05f, "fx_t_noise_16_hw", 0.22f);
            }
            if (lhGradBurnLow != null) return;
            lhGradBurnLow = BuildLhGradient(new Color(1f, 0.78f, 0.22f), 0.72f, new Color(0.98f, 0.42f, 0.06f), 0.58f, new Color(0.75f, 0.14f, 0.02f), 0.16f);
            lhGradBurnMid = BuildLhGradient(new Color(1f, 0.88f, 0.35f), 0.92f, new Color(1f, 0.24f, 0.08f), 0.78f, new Color(0.82f, 0.05f, 0.14f), 0.24f);
            lhGradBurnWhiteHeat = BuildLhGradient(new Color(1f, 1f, 0.96f), 1.0f, new Color(1f, 0.90f, 0.48f), 0.92f, new Color(1f, 0.42f, 0.14f), 0.34f);
            lhGradCigarSmoke = BuildLhGradient(new Color(0.80f, 0.80f, 0.84f), 0.36f, new Color(0.66f, 0.66f, 0.70f), 0.26f, new Color(0.52f, 0.52f, 0.56f), 0.08f);
            lhGradOverdriveTrail = BuildLhGradient(new Color(1f, 0.42f, 0.16f), 0.58f, new Color(0.94f, 0.12f, 0.18f), 0.40f, new Color(0.52f, 0.03f, 0.16f), 0.12f, true);
        }

        static void DisposeLeiHengFxStaticMaterials()
        {
            DestroyRuntimeObj(ref lhCigarSmokePsMat);
            DestroyRuntimeObj(ref lhBladeFlamePsMat);
            DestroyRuntimeObj(ref lhOverdriveTrailMat);
        }

        static void ResolveLeiHengFxBones(Entry e, LeiHengLoadoutView lv, LeiHengFxState fx)
        {
            if (fx.BonesSearched || e == null || e.Transform == null) return;
            fx.BonesSearched = true;
            var all = e.Transform.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                var tr = all[i];
                if (tr.name == "Cigar_B") { fx.CigarBone = tr; fx.Cigar.CigarBone = tr; }
                else if (tr.name == "Gunblade_Yoke") fx.YokeBone = tr;
                else if (tr.name == "Head") { fx.HeadBone = tr; fx.Cigar.HeadBone = tr; }
                else if (tr.name == "Chest") fx.ChestBone = tr;
                else if (tr.name == "Eye_L") fx.EyeL = tr;
                else if (tr.name == "Eye_R") fx.EyeR = tr;
                else if (tr.name == "Weapon_R" && lv.WeaponBone == null) lv.WeaponBone = tr;
            }
            if (lv.WeaponBone == null && fx.YokeBone != null && fx.YokeBone.parent != null) lv.WeaponBone = fx.YokeBone.parent;
        }

        static Vector3 GetLeiHengForward(Entry e, Unit unit, System.Numerics.Vector2 simFallback = default)
        {
            if (e != null && e.Transform != null) { var f = e.Transform.forward; f.y = 0f; if (f.sqrMagnitude > 1e-5f) return f.normalized; }
            if (simFallback != default) { var f = new Vector3(simFallback.X, 0f, simFallback.Y); if (f.sqrMagnitude > 1e-5f) return f.normalized; }
            if (unit != null) { var f = new Vector3(unit.Facing.X, 0f, unit.Facing.Y); if (f.sqrMagnitude > 1e-5f) return f.normalized; }
            return Vector3.forward;
        }

        static Vector3 GetLeiHengWeaponPos(Entry e, LeiHengLoadoutView lv, Vector3 boneLocalOffset, Vector3 rootFallbackOffset) =>
            lv?.WeaponBone != null ? lv.WeaponBone.TransformPoint(boneLocalOffset)
            : (e?.Transform != null ? e.Transform.TransformPoint(rootFallbackOffset) : Vector3.zero);

        static Vector3 GetLeiHengWeaponPos(Entry e, LeiHengLoadoutView lv, LeiHengFxState fx) =>
            fx?.YokeBone != null ? fx.YokeBone.position
            : GetLeiHengWeaponPos(e, lv, new Vector3(0f, 0.28f, 0f), new Vector3(0f, 1.05f, 0.45f));

        static void MarkLeiHengFxSeen(LeiHengLoadoutView lv, Unit unit, bool resetActive)
        {
            if (lv == null) return;
            var fx = EnsureLeiHengFxState(lv);
            var d = LeiHengD.Of(unit);
            fx.LastQAmmo = LeiHengQ.Of(unit)?.ActiveDashAmmo ?? LeiHengW.Of(unit)?.ActiveDashAmmo ?? LeiHengAmmoKind.None;
            fx.LastEAmmo = d != null && d.Ammo > 0 ? d.LoadedKind : LeiHengAmmoKind.None;
            fx.LastRSlamAmmo = LeiHengR.Of(unit)?.LeapAmmo ?? LeiHengAmmoKind.None;
            fx.WasReloading = unit != null && unit.IsAlive && unit.Casting is LeiHengD;
            float reloadFrac = fx.WasReloading && unit.Casting is LeiHengD rd ? Mathf.Clamp01(rd.CastFraction(unit)) : 0f;
            fx.ReloadShellEjected = fx.WasReloading && reloadFrac >= 0.27f;
            fx.ReloadSlamFlashed = fx.WasReloading && reloadFrac >= 0.67f;
            fx.EChargeAccum = fx.ECoilAccum = fx.RLeapTrailAccum = fx.OverdriveWindAccum = 0f;
            if (resetActive) { DestroyLeiHengDProcPopup(fx); fx.EyeLasers?.Stop(); HideLeiHengFxRigs(fx); }
        }

        static void HideLeiHengFxRigs(LeiHengFxState fx, bool destroyExhale = true)
        {
            if (fx == null) return;
            if (fx.BladeRibbon != null) { fx.BladeRibbon.Emitting = false; fx.BladeRibbon.BreakStrip(); fx.BladeRibbon.Clear(); }
            HideLeiHengCigarRig(fx.Cigar, destroyExhale);
            SetRigActive(fx.ChamberGlowMr, false); SetRigActive(fx.EyeLGlintMr, false); SetRigActive(fx.EyeRGlintMr, false);
            fx.EyeLasers?.SetVisible(false);
            HideLeiHengThrusterRig(fx.Thrusters); HideLeiHengSwordTrailRig(fx.SwordTrail); StopTrail(fx.OverdriveTrail);
            fx.HasLastRibbonPos = fx.HasLastOverdrivePos = fx.HasLastOdTrailPos = false;
        }

        static void CleanupLeiHengFx(LeiHengLoadoutView lv)
        {
            if (lv?.Fx == null) return;
            var fx = lv.Fx; fx.BladeRibbon?.Destroy(); fx.BladeRibbon = null;
            DestroyLeiHengDProcPopup(fx);
            fx.EyeLasers?.Destroy(); fx.EyeLasers = null;
            CleanupLeiHengCigarRig(fx.Cigar);
            DestroyRigGo(fx.BladeBaseAnchor); DestroyRigGo(fx.BladeTipAnchor);
            DestroyRigGo(fx.ChamberGlowMr); DestroyLeiHengThrusterRig(ref fx.Thrusters); DestroyLeiHengSwordTrailRig(ref fx.SwordTrail); DestroyRigGo(fx.EyeLGlintMr); DestroyRigGo(fx.EyeRGlintMr);
            DestroyRigGo(fx.OverdriveTrail);
            lv.Fx = null;
        }

        static void DestroyLeiHengDProcPopup(LeiHengFxState fx)
        {
            if (fx == null) return;
            if (fx.DProcGo != null) { Destroy(fx.DProcGo); fx.DProcGo = null; }
            if (fx.DProcMat != null) { Destroy(fx.DProcMat); fx.DProcMat = null; }
            fx.DProcElapsed = 0f;
        }

        static void SpawnLeiHengDProcPopup(Entry e, LeiHengLoadoutView lv, LeiHengFxState fx, Unit unit)
        {
            if (e == null || e.Transform == null || fx == null || unit == null || !unit.IsAlive) return;
            DestroyLeiHengDProcPopup(fx);
            if (lhDProcTex == null) lhDProcTex = Resources.Load<Texture2D>(LhDProcImagePath);
            if (lhDProcTex == null) return;
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return;

            ResolveLeiHengFxBones(e, lv, fx);
            var mat = new Material(shader) { name = "LeiHengDProcPopupMat", hideFlags = HideFlags.DontSave };
            mat.mainTexture = lhDProcTex;
            mat.color = Color.white;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", lhDProcTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            mat.renderQueue = 3100;

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "LeiHengDProcPopup";
            quad.hideFlags = HideFlags.DontSave;
            if (quad.TryGetComponent<Collider>(out var col)) Destroy(col);
            if (quad.TryGetComponent<MeshRenderer>(out var mr)) ConfigureRigRend(mr, mat);

            fx.DProcGo = quad;
            fx.DProcMat = mat;
            fx.DProcElapsed = 0f;
            fx.DProcAspect = (float)lhDProcTex.width / Mathf.Max(1, lhDProcTex.height);
            var cam = Camera.main;
            UpdateLeiHengDProcPopup(e, fx, visible: true, cam != null ? cam.transform.rotation : Quaternion.identity, dt: 0f);
        }

        void TriggerLeiHengEyeLasers(Entry e, LeiHengLoadoutView lv, LeiHengFxState fx, Unit unit)
        {
            if (e == null || e.Transform == null || fx == null || unit == null || !unit.IsAlive) return;
            EnsureSharedLeiHengVfxAssets();
            ResolveLeiHengFxBones(e, lv, fx);
            fx.EyeLasers ??= new LeiHengEyeLaserRig();
            fx.EyeLasers.Trigger(e.Transform, lhQuadMesh, lhSpriteAlphaMat, lhSpriteAddMat, lhRingAddMat, LhDProcDuration);
            var cam = Camera.main;
            block ??= new MaterialPropertyBlock();
            fx.EyeLasers.Update(e.Transform, fx.HeadBone, fx.EyeL, fx.EyeR, GetLeiHengForward(e, unit), e.HeadHeight,
                visible: true, cam, cam != null ? cam.transform.rotation : Quaternion.identity, dt: 0f, clock: Mathf.Max(0.01f, unit.TimeScale), block);
            Vector3 facePos = fx.HeadBone != null
                ? fx.HeadBone.position + fx.HeadBone.forward * 0.25f
                : e.Transform.position + Vector3.up * (e.HeadHeight > 0.2f ? e.HeadHeight : 1.95f) + GetLeiHengForward(e, unit) * 0.25f;
            SpawnLeiHengFlashLight(unit.Id, facePos, new Color(1f, 0.08f, 0.06f), 4.6f, 4.8f, 0.30f);
        }

        static void UpdateLeiHengDProcPopup(Entry e, LeiHengFxState fx, bool visible, Quaternion camRot, float dt)
        {
            if (fx == null || fx.DProcGo == null) return;
            fx.DProcElapsed += dt;
            if (fx.DProcElapsed >= LhDProcDuration)
            {
                DestroyLeiHengDProcPopup(fx);
                return;
            }
            if (fx.DProcGo.activeSelf != visible) fx.DProcGo.SetActive(visible);
            if (!visible || e == null || e.Transform == null) return;

            float t = Mathf.Clamp01(fx.DProcElapsed / LhDProcDuration);
            const float PopInEnd = 0.10f;
            const float SettleEnd = 0.20f;
            const float FadeOutWindow = 0.24f;
            float timeLeft = LhDProcDuration - fx.DProcElapsed;
            float scaleMult, alpha;
            if (fx.DProcElapsed < PopInEnd)
            {
                scaleMult = Mathf.Lerp(0.18f, 1.18f, Mathf.SmoothStep(0f, 1f, fx.DProcElapsed / PopInEnd));
                alpha = Mathf.Clamp01(fx.DProcElapsed / 0.06f);
            }
            else if (fx.DProcElapsed < SettleEnd)
            {
                scaleMult = Mathf.Lerp(1.18f, 1.00f, (fx.DProcElapsed - PopInEnd) / (SettleEnd - PopInEnd));
                alpha = 1f;
            }
            else if (timeLeft < FadeOutWindow)
            {
                float u = Mathf.Clamp01(timeLeft / FadeOutWindow);
                scaleMult = Mathf.Lerp(0.55f, 1.00f, u);
                alpha = u;
            }
            else { scaleMult = 1.00f; alpha = 1f; }

            Vector3 basePos = fx.HeadBone != null
                ? fx.HeadBone.position + Vector3.up * LhDProcHeadOffsetY
                : e.Transform.position + Vector3.up * (e.HeadHeight + LhDProcFallbackOffsetY);
            fx.DProcGo.transform.position = basePos + Vector3.up * Mathf.SmoothStep(0f, LhDProcFloatY, t);
            fx.DProcGo.transform.rotation = camRot;
            float h = LhDProcHeight * scaleMult;
            fx.DProcGo.transform.localScale = new Vector3(h * fx.DProcAspect, h, 1f);
            if (fx.DProcMat != null)
            {
                var c = new Color(1f, 1f, 1f, alpha);
                fx.DProcMat.color = c;
                if (fx.DProcMat.HasProperty("_BaseColor")) fx.DProcMat.SetColor("_BaseColor", c);
            }
        }

        void OnLeiHengFxCastStart(Entry e, LeiHengLoadoutView lv, Unit unit, int abilityIndex, bool hidden)
        {
            if (e == null || e.Transform == null || lv == null || unit == null || (uint)abilityIndex >= (uint)unit.Abilities.Count) return;
            var fx = EnsureLeiHengFxState(lv);
            var ab = unit.Abilities[abilityIndex]; var d = LeiHengD.Of(unit);
            var ammo = (d != null && d.Ammo > 0) ? d.LoadedKind : LeiHengAmmoKind.None;
            if (ab is LeiHengD) { fx.WasReloading = true; fx.ReloadShellEjected = fx.ReloadSlamFlashed = false; }
            else if (ab is LeiHengE) { fx.LastEAmmo = ammo; fx.EChargeAccum = fx.ECoilAccum = 0f; }
            if (hidden) return;
            ResolveLeiHengFxBones(e, lv, fx);
            var pos = e.Transform.position; var fwd = GetLeiHengForward(e, unit); var breechPos = GetLeiHengWeaponPos(e, lv, fx);
            if (ab is LeiHengD) SpawnLeiHengImpactSparks(unit.Id, breechPos, fwd, ammo, 0.48f);
            else if (ab is LeiHengSlashDashBase sd)
            {
                fx.EChargeAccum = 0f;
                SpawnLeiHengImpactSparks(unit.Id, breechPos, fwd, ammo, 0.70f);
                if (sd.ActiveCastMode == LeiHengSlashCastMode.ChargeDash)
                    SpawnLeiHengChargeRing(unit.Id, e.Transform, new Vector3(0f, 0.85f, 0.10f), pos + Vector3.up * 0.85f, ammo == LeiHengAmmoKind.Savage, 1.25f, 0.50f, true);
            }
            else if (ab is LeiHengE) SpawnLeiHengChargeRing(unit.Id, e.Transform, new Vector3(0f, 0.90f, 0.15f), pos + Vector3.up * 0.90f, ammo == LeiHengAmmoKind.Savage, 1.25f, Mathf.Clamp(ab.CastTimeFor(unit), 0.25f, 0.55f), true);
            else if (ab is LeiHengR)
            {
                fx.RLeapTrailAccum = 0f;
                SpawnLeiHengChargeRing(unit.Id, e.Transform, new Vector3(0f, 0.78f, 0f), pos + Vector3.up * 0.78f, ammo == LeiHengAmmoKind.Savage, 1.40f, Mathf.Clamp(ab.CastTimeFor(unit), 0.35f, 0.85f), true);
                SpawnLeiHengWindStreaks(unit.Id, pos, -fwd, ammo == LeiHengAmmoKind.None ? LeiHengAmmoKind.Tigermark : ammo, 4, 0.95f);
            }
        }

        void OnLeiHengFxCastExecute(Entry e, LeiHengLoadoutView lv, Unit unit, int abilityIndex, bool hidden)
        {
            if (e == null || e.Transform == null || lv == null || unit == null || (uint)abilityIndex >= (uint)unit.Abilities.Count) return;
            var fx = EnsureLeiHengFxState(lv);
            var ab = unit.Abilities[abilityIndex];
            if (ab is LeiHengD) { fx.WasReloading = false; fx.ReloadShellEjected = fx.ReloadSlamFlashed = false; }
            if (hidden) return;
            ResolveLeiHengFxBones(e, lv, fx);
            var pos = e.Transform.position; var fwd = GetLeiHengForward(e, unit);
            var orient = Quaternion.LookRotation(fwd, Vector3.up); var breechPos = GetLeiHengWeaponPos(e, lv, fx);
            if (ab is LeiHengD dAb)
            {
                bool sav = dAb.LoadedKind == LeiHengAmmoKind.Savage;
                SpawnLeiHengChargeRing(unit.Id, lv.WeaponBone != null ? lv.WeaponBone : e.Transform, lv.WeaponBone != null ? new Vector3(0f, 0.36f, 0f) : new Vector3(0f, 1.05f, 0.35f), breechPos, sav, 1.05f, 0.34f);
                SpawnLeiHengFlashLight(unit.Id, breechPos, sav ? new Color(1f, 0.18f, 0.42f) : new Color(1f, 0.65f, 0.16f), 5.6f, 5.5f, 0.24f);
            }
            else if (ab is LeiHengSlashDashBase sd && unit.Dash != null && unit.Dash.AbilityIndex == abilityIndex)
            {
                var ammo = fx.LastQAmmo = sd.ActiveDashAmmo;
                SpawnLeiHengDashLaunch(unit.Id, pos, fwd, ammo, ammo != LeiHengAmmoKind.None ? 1.25f : 0.95f);
                if (ammo != LeiHengAmmoKind.None) { SpawnLeiHengGunBurst(unit.Id, breechPos, -fwd, ammo, 1.02f, ammo == LeiHengAmmoKind.Savage); SpawnLeiHengWindStreaks(unit.Id, pos + fwd * 0.5f, fwd, ammo, 5, 1.20f); }
            }
            else if (ab is LeiHengT lt && unit.Dash != null && unit.Dash.AbilityIndex == abilityIndex)
            {
                var ammo = lt.ActiveDashAmmo;
                SpawnLeiHengDashLaunch(unit.Id, pos, fwd, ammo, ammo != LeiHengAmmoKind.None ? 1.15f : 0.95f);
                if (ammo != LeiHengAmmoKind.None)
                    SpawnLeiHengGunBurst(unit.Id, breechPos, -fwd, ammo, 1.0f, ammo == LeiHengAmmoKind.Savage);
                SpawnLeiHengWindStreaks(unit.Id, pos + fwd * 0.4f, fwd, ammo, 4, 1.10f);
            }
            else if (ab is LeiHengR lr)
            {
                var ammo = lr.LeapAmmo;
                SpawnLeiHengGunBurst(unit.Id, pos + Vector3.up * 0.65f, (Vector3.down - fwd * 0.45f).normalized, ammo == LeiHengAmmoKind.None ? LeiHengAmmoKind.Tigermark : ammo, 1.25f, heavy: true);
                SpawnLeiHengChargeRing(unit.Id, null, Vector3.zero, pos + Vector3.up * 0.16f, ammo == LeiHengAmmoKind.Savage, 1.45f, 0.32f);
            }
            else if (ab is LeiHengF lf)
            {
                SpawnLeiHengFlashLight(unit.Id, pos + Vector3.up * 1.15f, new Color(1f, 0.22f, 0.28f), 5.5f, 5.5f, 0.20f);
                int pid = lf.MarkedPreyId;
                if ((uint)pid < (uint)entries.Count && entries[pid] != null && entries[pid].Transform != null && !entries[pid].HiddenByFog)
                    SpawnLeiHengChargeRing(unit.Id, entries[pid].Transform, new Vector3(0f, 1.05f, 0f), entries[pid].Transform.position + Vector3.up * 1.05f, true, 1.45f, 0.38f, true);
            }
        }

        void TriggerLeiHengSlashCueFx(Entry e, LeiHengLoadoutView lv, Unit unit, Ability ab, int slashIndex, LeiHengAmmoKind ammo, bool own, bool hidden)
        {
            if (hidden || e == null || e.Transform == null || lv == null || unit == null) return;
            var fx = EnsureLeiHengFxState(lv); ResolveLeiHengFxBones(e, lv, fx);
            var pos = e.Transform.position; var fwd = GetLeiHengForward(e, unit);
            var orient = Quaternion.LookRotation(fwd, Vector3.up); var breechPos = GetLeiHengWeaponPos(e, lv, fx);
            if (slashIndex >= 3)
            {
                SpawnLeiHengSlashArc(unit.Id, pos + fwd * 0.35f + Vector3.up * 1.42f, orient, 2.85f, 195f, false, ammo, 0.32f, -82f, 10f, intensity: 1.68f);
                SpawnLeiHengGroundEruption(unit.Id, pos + fwd * 1.4f, 2.10f, ammo, heavy: ammo == LeiHengAmmoKind.Savage);
            }
            else
            {
                bool flip = slashIndex % 2 == 1;
                SpawnLeiHengSlashArc(unit.Id, pos + Vector3.up * (flip ? 1.32f : 1.38f), orient, 2.80f, 200f, flip, ammo, 0.28f, flip ? 24f : 16f, intensity: 1.54f);
            }
            if (ammo != LeiHengAmmoKind.None)
            {
                SpawnLeiHengGunBurst(unit.Id, breechPos, -fwd, ammo, 1.02f, ammo == LeiHengAmmoKind.Savage);
                SpawnLeiHengWindStreaks(unit.Id, pos, fwd, ammo, 4, 1.12f);
            }
            if (own) FollowCamera.Shake(slashIndex >= 3 ? 8.0f : 6.0f, 0.16f);
        }

        void OnLeiHengFxDashHit(Entry e, LeiHengLoadoutView lv, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (hidden || e == null || e.Transform == null || lv == null || unit == null || (uint)ev.AbilityIndex >= (uint)unit.Abilities.Count || !(unit.Abilities[ev.AbilityIndex] is LeiHengSlashDashBase)) return;
            var fx = EnsureLeiHengFxState(lv); var fwd = GetLeiHengForward(e, unit);
            Vector3 hitPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) + Vector3.up * 0.95f
                : (uint)ev.SecondaryId < (uint)entries.Count && entries[ev.SecondaryId] != null && entries[ev.SecondaryId].Transform != null ? HitPos(entries[ev.SecondaryId])
                : e.Transform.position + fwd * 0.85f + Vector3.up * 0.95f;
            SpawnLeiHengImpactSparks(unit.Id, hitPos, fwd, fx.LastQAmmo, 1.15f, lanceFlash: true);
            SpawnLeiHengSlashArc(unit.Id, hitPos, Quaternion.LookRotation(fwd, Vector3.up), 1.95f, 175f, true, fx.LastQAmmo, 0.22f, 24f, withGlyphs: false, intensity: 1.44f);
        }

        void OnLeiHengFxSimEvent(Entry e, LeiHengLoadoutView lv, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (hidden || e == null || e.Transform == null || lv == null || unit == null) return;
            var pos = e.Transform.position; var fwd = GetLeiHengForward(e, unit);
            if (ev.Kind == SimEventKind.DefenseBlocked || ev.Kind == SimEventKind.DefenseParried)
                SpawnLeiHengImpactSparks(unit.Id, pos + Vector3.up * 1.05f + fwd * 0.72f, fwd, LeiHengAmmoKind.Tigermark, 1.35f, lanceFlash: true);
            if (ev.Kind == SimEventKind.DefenseParried && (uint)ev.AbilityIndex < (uint)unit.Abilities.Count
                && unit.Abilities[ev.AbilityIndex] is LeiHengD)
            {
                var fx = EnsureLeiHengFxState(lv);
                SpawnLeiHengDProcPopup(e, lv, fx, unit);
                TriggerLeiHengEyeLasers(e, lv, fx, unit);
            }
        }

        void TriggerLeiHengTremorBurstFx(int casterUnitId, int targetId, bool isScorch)
        {
            if ((uint)targetId >= (uint)entries.Count) return;
            var te = entries[targetId];
            if (te == null || te.Transform == null || te.HiddenByFog || !te.Transform.gameObject.activeSelf) return;
            var tPos = te.Transform.position;
            AddCallout(targetId, tPos + Vector3.up * 2.15f, CombatCalloutKind.TremorBurst);
            if (isScorch) { SpawnLeiHengGroundEruption(casterUnitId, tPos, 2.25f, LeiHengAmmoKind.Savage, heavy: true); SpawnLeiHengGlyphBurst(casterUnitId, tPos, LeiHengAmmoKind.Savage, 4, 1.45f); }
            else { SpawnLeiHengChargeRing(casterUnitId, null, Vector3.zero, tPos + Vector3.up * 0.95f, false, 1.55f, 0.36f); SpawnLeiHengImpactSparks(casterUnitId, tPos + Vector3.up * 1.0f, Vector3.up, LeiHengAmmoKind.Tigermark, 1.45f, lanceFlash: true); }
        }

        void TriggerLeiHengESlashStepFx(Entry e, LeiHengLoadoutView lv, Unit unit, int slashIndex, LeiHengAmmoKind ammo, bool localOwned, bool hidden)
        {
            if (hidden || e == null || e.Transform == null || lv == null || unit == null) return;
            var fx = EnsureLeiHengFxState(lv); ResolveLeiHengFxBones(e, lv, fx);
            var pos = e.Transform.position; var fwd = GetLeiHengForward(e, unit);
            var orient = Quaternion.LookRotation(fwd, Vector3.up); var breechPos = GetLeiHengWeaponPos(e, lv, fx);
            if (slashIndex == 1)
            {
                SpawnLeiHengSlashArc(unit.Id, pos + Vector3.up * 1.35f, orient, 2.75f, 190f, true, ammo, 0.28f, 22f, intensity: 1.48f);
                if (ammo != LeiHengAmmoKind.None) SpawnLeiHengGunBurst(unit.Id, breechPos, -fwd, ammo, 0.96f);
            }
            else if (slashIndex == 2)
            {
                SpawnLeiHengSlashArc(unit.Id, pos + Vector3.up * 1.35f, orient, 2.80f, 190f, false, ammo, 0.28f, 22f, intensity: 1.52f);
                SpawnLeiHengGunBurst(unit.Id, breechPos, -fwd, ammo, ammo != LeiHengAmmoKind.None ? 1.05f : 0.72f, ammo == LeiHengAmmoKind.Savage);
                SpawnLeiHengWindStreaks(unit.Id, pos, fwd, ammo, 4, 1.10f);
            }
            else if (slashIndex >= 3)
            {
                SpawnLeiHengSlashArc(unit.Id, pos + fwd * 0.35f + Vector3.up * 1.42f, orient, 2.85f, 195f, false, ammo, 0.34f, -82f, 10f, intensity: 1.72f);
                SpawnLeiHengSlashArc(unit.Id, pos + Vector3.up * 0.95f, orient, 2.75f, 200f, true, ammo, 0.30f, intensity: 1.50f);
                SpawnLeiHengGunBurst(unit.Id, breechPos, -fwd, ammo, 1.25f, heavy: true);
                SpawnLeiHengGroundEruption(unit.Id, pos + fwd * 1.6f, 2.35f, ammo, heavy: ammo == LeiHengAmmoKind.Savage);
                SpawnLeiHengGlyphBurst(unit.Id, pos + fwd * 1.4f, ammo, 4, 1.40f);
                if (localOwned) FollowCamera.Shake(9.5f, 0.22f);
            }
        }

        void TriggerLeiHengRSlamFx(Entry e, LeiHengLoadoutView lv, Unit unit, System.Numerics.Vector2 slamSimPos, LeiHengAmmoKind ammo, bool localOwned, bool hidden)
        {
            if (e == null || e.Transform == null || lv == null || unit == null) return;
            var slamPos = slamSimPos != default ? WorldScale.ToWorld(slamSimPos) : e.Transform.position;
            var fwd = GetLeiHengForward(e, unit);
            var bladePos = slamPos + fwd * 0.85f;
            if (hidden && (slamSimPos == default || !IsPointVisible(slamSimPos)) && !IsPointVisible(WorldScale.ToSim(bladePos))) return;

            var lr = LeiHengR.Of(unit);
            float slamSimR = lr != null ? lr.SlamRadius : 290f;
            float outerSimR = lr != null ? lr.BlastOuterRadius : 420f;
            float slamMeters = slamSimR * WorldScale.MetersPerUnit;
            float outerMeters = ammo != LeiHengAmmoKind.None && outerSimR > slamSimR ? outerSimR * WorldScale.MetersPerUnit : 0f;

            SpawnLeiHengSlashArc(unit.Id, slamPos + fwd * 0.42f + Vector3.up * 1.50f, Quaternion.LookRotation(fwd, Vector3.up), 2.75f, 195f, false, ammo, 0.34f, -86f, 12f, intensity: 1.82f);
            SpawnLeiHengGroundEruption(unit.Id, slamPos, slamMeters, ammo, heavy: true, outerWaveRadiusMeters: outerMeters);
            SpawnLeiHengImpactSparks(unit.Id, bladePos + Vector3.up * 0.25f, fwd, ammo, 1.50f, lanceFlash: true);
            if (ammo == LeiHengAmmoKind.Savage) SpawnLeiHengGlyphBurst(unit.Id, bladePos, ammo, 5, 1.75f);

            bool savage = ammo == LeiHengAmmoKind.Savage;
            var groundPos = new Vector3(slamPos.x, WorldScale.GroundY(slamPos.x, slamPos.z), slamPos.z);
            SpawnTimedAoeRingFlash(
                unit.Id,
                groundPos,
                slamSimR,
                duration: 0.34f,
                baseTint: savage ? new Color(0.96f, 0.06f, 0.32f, 0.84f) : new Color(0.96f, 0.16f, 0.04f, 0.82f),
                glowTint: savage ? new Color(3.25f, 0.24f, 0.74f, 0.96f) : new Color(3.10f, 0.44f, 0.08f, 0.94f),
                dashed: false,
                endScale: 1.06f);
            if (outerMeters > 0f)
            {
                SpawnTimedAoeRingFlash(
                    unit.Id,
                    groundPos,
                    outerSimR,
                    duration: 0.36f,
                    baseTint: savage ? new Color(0.92f, 0.08f, 0.34f, 0.64f) : new Color(0.94f, 0.18f, 0.05f, 0.62f),
                    glowTint: savage ? new Color(2.80f, 0.22f, 0.66f, 0.88f) : new Color(2.70f, 0.38f, 0.08f, 0.86f),
                    dashed: true,
                    endScale: 1.04f);
            }
        }

        void PushLeiHengGroundIndicators(Entry e, Simulation drawnWorld, Unit unit, LeiHengR lr, bool hidden, Unit viewer)
        {
            if (unit == null || !unit.IsAlive) return;
            bool sameTeam = viewer == null || unit.Team == viewer.Team;

            // 1. Q/W ChargeDash live directional corridor (ally-only)
            if (sameTeam && !unit.IsStunned && unit.Casting is LeiHengSlashDashBase sd && sd.ActiveCastMode == LeiHengSlashCastMode.ChargeDash)
            {
                float elapsed = sd.ChargeElapsed(unit);
                bool ready = elapsed >= sd.MinChargeTime - 1e-4f;
                float span = Mathf.Max(1e-4f, sd.CastTime - sd.MinChargeTime);
                float chargeT = sd.CastTime > sd.MinChargeTime ? Mathf.Clamp01((elapsed - sd.MinChargeTime) / span) : 1f;
                float curDist = Mathf.Lerp(sd.MinDashDistance, sd.MaxDashDistance, chargeT);
                var dir = Simulation.SafeDirection(unit.Position, unit.CastTarget.Point, unit.Facing, out _);
                var d = LeiHengD.Of(unit);
                bool savage = d != null && d.Ammo > 0 && d.LoadedKind == LeiHengAmmoKind.Savage;
                var startG = e?.Transform != null ? new Vector3(e.Transform.position.x, WorldScale.GroundY(e.Transform.position.x, e.Transform.position.z), e.Transform.position.z) : WorldScale.ToWorld(unit.Position);
                var maxEndG = WorldScale.ToWorld(unit.Position + dir * sd.MaxDashDistance);
                var curEndG = WorldScale.ToWorld(unit.Position + dir * curDist);
                float corridorW = sd.HitRadius * 2f;

                PushGroundCorridorDecal(
                    startG, maxEndG, corridorW,
                    savage ? new Color(0.90f, 0.08f, 0.32f, 0.28f) : new Color(0.92f, 0.16f, 0.04f, 0.28f),
                    savage ? new Color(2.10f, 0.20f, 0.56f, 0.42f) : new Color(2.15f, 0.36f, 0.08f, 0.42f),
                    dashed: true);

                float readyFlash = ready ? 1f + 0.24f * Mathf.Exp(-(elapsed - sd.MinChargeTime) * 9f) : 0.56f;
                PushGroundCorridorDecal(
                    startG, curEndG, corridorW,
                    savage ? new Color(0.96f, 0.06f, 0.32f, ready ? 0.68f : 0.40f) : new Color(0.96f, 0.16f, 0.04f, ready ? 0.66f : 0.38f),
                    savage ? new Color(2.90f * readyFlash, 0.24f * readyFlash, 0.68f * readyFlash, ready ? 0.92f : 0.58f)
                           : new Color(2.85f * readyFlash, 0.46f * readyFlash, 0.10f * readyFlash, ready ? 0.92f : 0.56f),
                    dashed: false);
            }

            // 2. D Reload with Capo IIII (Yellow 1) counter-stance ring (visible to both teams)
            if (unit.Casting is LeiHengD && LeiHengTalents.HasCapoIIII(unit) && (sameTeam || !hidden))
            {
                var unitG = e?.Transform != null ? new Vector3(e.Transform.position.x, WorldScale.GroundY(e.Transform.position.x, e.Transform.position.z), e.Transform.position.z) : WorldScale.ToWorld(unit.Position);
                float pulse = 0.86f + 0.14f * Mathf.Sin(Time.time * 11f);
                PushAoeZoneDecal(
                    unitG, 240f,
                    new Color(0.94f, 0.08f, 0.12f, 0.66f * pulse),
                    new Color(3.00f * pulse, 0.34f * pulse, 0.14f * pulse, 0.94f),
                    yawDeg: Time.time * 42f,
                    dashed: false);
            }

            // 3. R Tanglecleaver landing zone (windup = ally-only, airborne = both teams)
            if (lr == null) return;
            if (unit.Casting == lr && !unit.IsStunned)
            {
                if (!sameTeam) return;
                var landSim = lr.ComputeLandingPosition(drawnWorld, unit, unit.CastTarget.Point);
                var landPos = WorldScale.ToWorld(landSim);
                var d = LeiHengD.Of(unit);
                bool hasAmmo = d != null && d.Ammo > 0;
                bool savage = hasAmmo && d.LoadedKind == LeiHengAmmoKind.Savage;
                float fadeIn = Mathf.Clamp01(Mathf.Clamp01(lr.CastFraction(unit)) / 0.12f);
                float yaw = Time.time * 18f;

                if (hasAmmo && lr.BlastOuterRadius > lr.SlamRadius)
                {
                    PushAoeZoneDecal(
                        landPos, lr.BlastOuterRadius,
                        savage ? new Color(0.92f, 0.08f, 0.34f, 0.42f * fadeIn) : new Color(0.94f, 0.16f, 0.04f, 0.40f * fadeIn),
                        savage ? new Color(2.45f, 0.22f, 0.64f, 0.64f * fadeIn) : new Color(2.40f, 0.38f, 0.08f, 0.62f * fadeIn),
                        -yaw * 0.5f, dashed: true);
                }
                PushAoeZoneDecal(
                    landPos, lr.SlamRadius,
                    savage ? new Color(0.96f, 0.06f, 0.32f, 0.60f * fadeIn) : new Color(0.96f, 0.16f, 0.04f, 0.58f * fadeIn),
                    savage ? new Color(2.80f, 0.24f, 0.70f, 0.82f * fadeIn) : new Color(2.75f, 0.44f, 0.09f, 0.80f * fadeIn),
                    yaw, dashed: false);
                return;
            }

            if (lr.Leaping && unit.Dash != null)
            {
                var landSim = lr.ComputeActiveLandingPosition(drawnWorld, unit);
                if (!sameTeam && hidden && !IsPointVisible(landSim)) return;
                var landPos = WorldScale.ToWorld(landSim);
                float dur = Mathf.Max(0.02f, unit.Dash.Params.Duration);
                float p = Mathf.Clamp01(unit.Dash.Elapsed / dur);
                bool savage = lr.LeapAmmo == LeiHengAmmoKind.Savage;
                bool hasOuter = lr.LeapRoundsSpent > 0 && lr.BlastOuterRadius > lr.SlamRadius;
                float yaw = Time.time * 36f;

                if (hasOuter)
                {
                    PushAoeZoneDecal(
                        landPos, lr.BlastOuterRadius,
                        savage ? new Color(0.92f, 0.08f, 0.34f, Mathf.Lerp(0.50f, 0.72f, p)) : new Color(0.94f, 0.16f, 0.04f, Mathf.Lerp(0.48f, 0.70f, p)),
                        savage ? new Color(2.70f, 0.24f, 0.68f, Mathf.Lerp(0.70f, 0.90f, p)) : new Color(2.65f, 0.42f, 0.08f, Mathf.Lerp(0.68f, 0.88f, p)),
                        -yaw * 0.6f, dashed: true);
                }
                PushAoeZoneDecal(
                    landPos, lr.SlamRadius,
                    savage ? new Color(0.96f, 0.06f, 0.32f, Mathf.Lerp(0.66f, 0.84f, p)) : new Color(0.96f, 0.16f, 0.04f, Mathf.Lerp(0.64f, 0.82f, p)),
                    savage ? new Color(3.15f, 0.26f, 0.74f, Mathf.Lerp(0.84f, 0.96f, p)) : new Color(3.05f, 0.46f, 0.09f, Mathf.Lerp(0.82f, 0.96f, p)),
                    yaw, dashed: false);
                PushAoeFillPulseDecal(
                    landPos, lr.SlamRadius, p,
                    savage ? new Color(3.20f, 0.36f, 0.62f, Mathf.Lerp(0.58f, 0.84f, p)) : new Color(3.15f, 0.56f, 0.12f, Mathf.Lerp(0.56f, 0.82f, p)),
                    -yaw);
            }
        }

        void StepLeiHengFxUpdate(Entry e, int entryIndex, Simulation drawnWorld, Unit unit, LeiHengLoadoutView lv, bool basicAttackLanded, bool hidden)
        {
            if (e == null || e.Transform == null || lv == null || unit == null) return;
            var fx = EnsureLeiHengFxState(lv); ResolveLeiHengFxBones(e, lv, fx);
            fx.InCombat = IsLeiHengInCombat(drawnWorld, unit);
            float dt = wasWorldPaused ? 0f : frameDt * ResolveUnitClock(entryIndex);
            var d = LeiHengD.Of(unit); var pos = e.Transform.position; var fwd = GetLeiHengForward(e, unit); var breechPos = GetLeiHengWeaponPos(e, lv, fx);

            // 1. Basic Attack hit completion (never fires on Order.Stop / cancelled swings)
            if (basicAttackLanded && !hidden)
            {
                var ammo = (d != null && d.Ammo > 0) ? d.LoadedKind : LeiHengAmmoKind.None; bool flip = e.AttackAnimToggle;
                SpawnLeiHengSlashArc(unit.Id, pos + Vector3.up * (flip ? 1.15f : 1.30f), Quaternion.LookRotation(fwd, Vector3.up), 2.15f, 160f, flip, ammo, 0.24f, flip ? 30f : 22f, withGlyphs: false, intensity: 1.30f);
                SpawnLeiHengImpactSparks(unit.Id, pos + Vector3.up * 1.00f + fwd * 1.35f, fwd, ammo, 0.92f, lanceFlash: true);
            }

            // 2. D Reload timed shell eject & slam flash (always update WasReloading/latches even while hidden)
            bool isReloading = unit.IsAlive && unit.Casting is LeiHengD;
            if (isReloading)
            {
                var reload = (LeiHengD)unit.Casting;
                float cf = Mathf.Clamp01(reload.CastFraction(unit));
                bool midReloadCatchUp = !fx.WasReloading && cf > 0.15f;
                if (cf >= 0.27f && !fx.ReloadShellEjected)
                {
                    fx.ReloadShellEjected = true;
                    if (!hidden && !midReloadCatchUp) SpawnLeiHengShellEject(unit.Id, fx.YokeBone != null ? fx.YokeBone.position : breechPos, e.Transform.right, Vector3.up, 5, reload.LoadedKind == LeiHengAmmoKind.Savage);
                }
                if (cf >= 0.67f && !fx.ReloadSlamFlashed)
                {
                    fx.ReloadSlamFlashed = true;
                    if (!hidden && !midReloadCatchUp) SpawnLeiHengImpactSparks(unit.Id, breechPos, fwd, LeiHengAmmoKind.Tigermark, 0.75f);
                }
            }
            else
            {
                fx.ReloadShellEjected = fx.ReloadSlamFlashed = false;
            }
            fx.WasReloading = isReloading;

            // 3. Q/W dash-charge sparks & E charge sparks + Hit3Coil pulse
            var le = LeiHengE.Of(unit);
            if (unit.IsAlive && unit.Casting == le && le != null)
                fx.LastEAmmo = (d != null && d.Ammo > 0) ? d.LoadedKind : LeiHengAmmoKind.None;

            if (!hidden && unit.IsAlive && !unit.IsStunned && unit.Casting is LeiHengSlashDashBase sdCast && sdCast.ActiveCastMode == LeiHengSlashCastMode.ChargeDash)
            {
                if ((fx.EChargeAccum += dt) >= 0.14f) { fx.EChargeAccum -= 0.14f; SpawnLeiHengImpactSparks(unit.Id, breechPos, fwd, (d != null && d.Ammo > 0) ? d.LoadedKind : LeiHengAmmoKind.None, 0.62f); }
            }
            else if (!hidden && unit.IsAlive && !Simulation.IsEffectivelyStunned(unit) && le != null)
            {
                if (unit.Casting == le) { if ((fx.EChargeAccum += dt) >= 0.11f) { fx.EChargeAccum -= 0.11f; SpawnLeiHengImpactSparks(unit.Id, breechPos, fwd, fx.LastEAmmo, 0.58f); } }
                else fx.EChargeAccum = 0f;
                if (le.Stage == LeiHengEStage.Hit3Coil)
                {
                    var coilAmmo = (d != null && d.Ammo > 0) ? d.LoadedKind : fx.LastEAmmo;
                    if (fx.ECoilAccum <= 0f) SpawnLeiHengChargeRing(unit.Id, e.Transform, new Vector3(0f, 0.92f, 0.15f), pos + Vector3.up * 0.92f, coilAmmo == LeiHengAmmoKind.Savage, 1.32f, Mathf.Clamp(le.Hit3Coil, 0.22f, 0.42f), true);
                    int prevBeat = Mathf.FloorToInt(fx.ECoilAccum / 0.09f); fx.ECoilAccum += dt;
                    if (Mathf.FloorToInt(fx.ECoilAccum / 0.09f) > prevBeat) SpawnLeiHengImpactSparks(unit.Id, breechPos, Vector3.up, coilAmmo, 0.72f);
                }
                else fx.ECoilAccum = 0f;
            }
            else fx.EChargeAccum = fx.ECoilAccum = 0f;

            // 4. R airborne trail
            var lr = LeiHengR.Of(unit);
            if (!hidden && unit.IsAlive && lr != null && lr.Leaping)
            {
                fx.RLeapTrailAccum += dt;
                var trailAmmo = lr.LeapAmmo == LeiHengAmmoKind.None ? LeiHengAmmoKind.Tigermark : lr.LeapAmmo;
                while (fx.RLeapTrailAccum >= 0.045f) { fx.RLeapTrailAccum -= 0.045f; SpawnLeiHengLeapPuff(unit.Id, pos + Vector3.up * 0.85f, fwd, trailAmmo); }
            }
            else fx.RLeapTrailAccum = 0f;

            // 5. High Inner Strength wind streaks
            int innerStacks = LeiHengInnerStrengthModifier.Of(unit)?.Stacks ?? 0;
            if (!hidden && unit.IsAlive && innerStacks >= 8)
            {
                if (fx.HasLastOverdrivePos)
                {
                    Vector3 delta = pos - fx.LastOverdrivePos; delta.y = 0f;
                    if (delta.sqrMagnitude > 0.0004f && delta.sqrMagnitude < 25f && (fx.OverdriveWindAccum += dt) >= 0.18f)
                    {
                        fx.OverdriveWindAccum = 0f;
                        var windAmmo = (LeiHengCombo.Of(unit)?.Active == true || unit.Casting is LeiHengCombo)
                            ? LeiHengAmmoKind.Savage
                            : (d != null && d.Ammo > 0 ? d.LoadedKind : LeiHengAmmoKind.Tigermark);
                        SpawnLeiHengWindStreaks(unit.Id, pos, delta.normalized, windAmmo, 2, 0.88f);
                    }
                }
                fx.LastOverdrivePos = pos; fx.HasLastOverdrivePos = true;
            }
            else { fx.OverdriveWindAccum = 0f; fx.HasLastOverdrivePos = false; }
        }

        void SpawnLeiHengLeapPuff(int clockUnitId, Vector3 pos, Vector3 fwd, LeiHengAmmoKind ammo)
        {
            EnsureSharedLeiHengVfxAssets(); GetLeiHengPalette(ammo, out var core, out var mid, out var edge, out var dark);
            var fb = RentLeiHengElem(lhQuadMesh, lhFireAddMat);
            fb.Kind = LeiHengElemKind.FireBillboard; fb.ClockUnitId = clockUnitId; fb.Billboard = true; fb.Duration = Random.Range(0.18f, 0.28f);
            fb.Position = pos + Random.insideUnitSphere * 0.18f; fb.Velocity = -fwd * Random.Range(1.2f, 2.8f) + Vector3.down * Random.Range(0.5f, 1.5f); fb.Drag = 4.2f;
            fb.SpinEuler = new Vector3(0f, 0f, Random.Range(-160f, 160f)); fb.StartScale = Vector3.one * 0.42f; fb.EndScale = Vector3.one * 1.10f;
            fb.CoreColor = core; fb.MidColor = mid; fb.EdgeColor = edge; fb.BaseIntensity = 1.40f;
            fb.MainTex = LoadLeiHengTex(PickLhFireSprite()); fb.NoiseTex = LoadLeiHengTex("fx_t_noise_20_hw"); fb.DissolveTex = LoadLeiHengTex("fx_t_noise_31_hw");

            var sm = RentLeiHengElem(lhQuadMesh, lhSmokeAlphaMat);
            sm.Kind = LeiHengElemKind.FireBillboard; sm.ClockUnitId = clockUnitId; sm.Billboard = true; sm.Duration = Random.Range(0.28f, 0.42f);
            sm.Position = pos + Random.insideUnitSphere * 0.22f; sm.Velocity = -fwd * Random.Range(0.8f, 2.0f) + Vector3.up * Random.Range(0.2f, 0.8f); sm.Drag = 3.5f;
            sm.SpinEuler = new Vector3(0f, 0f, Random.Range(-80f, 80f)); sm.StartScale = Vector3.one * 0.48f; sm.EndScale = Vector3.one * 1.25f;
            sm.CoreColor = new Color(0.26f, 0.06f, 0.07f, 0.80f); sm.MidColor = new Color(0.14f, 0.03f, 0.04f, 0.78f); sm.EdgeColor = dark; sm.BaseIntensity = 0.85f; sm.BaseAlpha = 0.68f;
            sm.MainTex = LoadLeiHengTex("Fx_T_Shape_Smoke_01_hw"); sm.NoiseTex = LoadLeiHengTex("fx_t_noise_20_hw"); sm.DissolveTex = LoadLeiHengTex("fx_t_noise_31_hw");

            var sp = RentLeiHengElem(lhQuadMesh, lhSpriteAddMat);
            sp.Kind = LeiHengElemKind.Spark; sp.ClockUnitId = clockUnitId; sp.Duration = Random.Range(0.18f, 0.30f); sp.Position = pos + Random.insideUnitSphere * 0.14f;
            sp.Velocity = -fwd * 2.2f + Random.insideUnitSphere * 2.4f; sp.Drag = 3.2f; sp.Gravity = 6.5f; sp.StartScale = new Vector3(0.045f, 0.32f, 1f); sp.EndScale = new Vector3(0.015f, 0.04f, 1f);
            sp.CoreColor = core; sp.MidColor = mid; sp.EdgeColor = edge; sp.BaseIntensity = 1.65f; sp.MainTex = LoadLeiHengTex("Fx_T_Shape_Dot_01_hw");
        }

        void ApplyLhSpriteMpb(MeshRenderer mr, string tex, Color core, Color outer, float intensity)
        {
            block.Clear(); block.SetTexture(LhMainTexId, LoadLeiHengTex(tex));
            block.SetColor(LhCoreColorId, core); block.SetColor(LhOuterColorId, outer);
            block.SetFloat(LhIntensityId, intensity); block.SetFloat(LhUseLumaAlphaId, 1f); block.SetFloat(LhDissolveAmountId, 0f); block.SetFloat(LhWarpStrengthId, 0f);
            mr.SetPropertyBlock(block);
        }

        void UpdateLeiHengBoneRigs(Entry e, int entryIndex, Unit unit, LeiHengLoadoutView lv, Camera cam, Quaternion camRot)
        {
            var fx = EnsureLeiHengFxState(lv);
            bool aliveVisible = unit != null && unit.IsAlive && !e.HiddenByFog && !e.HiddenInSky && !e.MeshHidden && e.Transform != null && e.Transform.gameObject.activeSelf;
            float clock = ResolveUnitClock(entryIndex);
            float dtPop = wasWorldPaused ? 0f : frameDt * clock;
            if (unit == null || !unit.IsAlive)
            {
                DestroyLeiHengDProcPopup(fx);
                fx.EyeLasers?.Stop();
            }
            else
            {
                UpdateLeiHengDProcPopup(e, fx, aliveVisible, camRot, dtPop);
                if (fx.EyeLasers != null && fx.EyeLasers.IsActive)
                {
                    if (aliveVisible) ResolveLeiHengFxBones(e, lv, fx);
                    fx.EyeLasers.Update(e.Transform, fx.HeadBone, fx.EyeL, fx.EyeR, GetLeiHengForward(e, unit), e.HeadHeight,
                        aliveVisible, cam, camRot, dtPop, clock, block);
                }
            }
            if (!aliveVisible) { HideLeiHengFxRigs(fx, destroyExhale: e == null || e.HiddenByFog || e.MeshHidden); fx.WasPaused = wasWorldPaused; return; }

            EnsureLeiHengFxMaterials(); ResolveLeiHengFxBones(e, lv, fx);
            fx.Phase += dtPop;
            var d = LeiHengD.Of(unit);
            bool comboActive = LeiHengCombo.Of(unit)?.Active == true || unit.Casting is LeiHengCombo;
            var loadedAmmo = comboActive ? LeiHengAmmoKind.Savage : (d != null && d.Ammo > 0 ? d.LoadedKind : LeiHengAmmoKind.None);

            // 1. Cigar ember, tip smoke & post-drag exhale plume (Cigar_B / Head)
            StepLeiHengCigarRig(fx.Cigar, e.Animation, e.Clip, unit, fx.Phase, fx.InCombat, wasWorldPaused, clock, camRot);

            // 2. Dash jet trail (anchored to unit transform, never gated on WeaponBone)
            var trailMode = ResolveLeiHengSwordTrailState(unit, out var trailAmmo, out bool trailCombo, out int trailStripKey, out float trailDashElapsed);
            bool isDashTrail = trailMode == LeiHengTrailMode.Dash;
            UpdateLeiHengSwordTrailRig(e, fx, trailMode, trailAmmo, trailCombo, trailStripKey, trailDashElapsed, clock, cam);

            // 3. Weapon_R BladeRibbon + ChamberGlow + ThrusterRig
            if (lv.WeaponBone != null)
            {
                if (fx.BladeBaseAnchor == null)
                {
                    fx.BladeBaseAnchor = new GameObject("LeiHengBladeBase").transform; fx.BladeBaseAnchor.SetParent(lv.WeaponBone, false); fx.BladeBaseAnchor.localPosition = LhBladeBaseOffset;
                    fx.BladeTipAnchor = new GameObject("LeiHengBladeTip").transform; fx.BladeTipAnchor.SetParent(lv.WeaponBone, false); fx.BladeTipAnchor.localPosition = LhBladeTipOffset;
                }
                if (fx.BladeRibbon == null || !fx.BladeRibbon.IsAlive)
                    fx.BladeRibbon = VfxPlayer.CreateBladeRibbon(fx.BladeBaseAnchor, fx.BladeTipAnchor, "textures/ribbonblur1", 0.22f, 65f, 0.78f, 0f, 1f);
                bool thrusterOn = ResolveLeiHengThrusterIgnition(e, unit, fx, loadedAmmo, out var thrusterAmmo, out bool comboThrust, out bool hardCut);

                if (fx.BladeRibbon != null)
                {
                    var le = LeiHengE.Of(unit);
                    bool emit = !isDashTrail && (unit.AttackSwingRemaining > 0f
                        || unit.Casting is LeiHengQRecast or LeiHengWRecast or LeiHengE || ((e.Clip == "skill_1_q1" || e.Clip == "skill_1_q2" || e.Clip == "skill_2") && e.ActionRemaining > 0f)
                        || LeiHengQ.Of(unit)?.FlurryHitsRemaining > 0 || LeiHengW.Of(unit)?.FlurryHitsRemaining > 0 || LeiHengWRecast.Of(unit)?.PendingSecondSlash == true
                        || d?.CounterHitsRemaining > 0 || (le != null && le.Stage != LeiHengEStage.None));
                    var rAmmo = comboActive ? LeiHengAmmoKind.Savage
                        : le != null && le.Stage != LeiHengEStage.None ? (fx.LastEAmmo != LeiHengAmmoKind.None ? fx.LastEAmmo : loadedAmmo) : loadedAmmo;
                    fx.BladeRibbon.Color = rAmmo == LeiHengAmmoKind.Savage ? LhRibbonSavage : rAmmo == LeiHengAmmoKind.Tigermark ? LhRibbonTigermark : LhRibbonSteel;
                    Vector3 tipPos = fx.BladeTipAnchor.position;
                    bool jumped = fx.HasLastRibbonPos && (tipPos - fx.LastRibbonPos).sqrMagnitude > 36f;
                    fx.LastRibbonPos = tipPos; fx.HasLastRibbonPos = true;
                    if (jumped || (emit && !fx.BladeRibbon.Emitting)) fx.BladeRibbon.BreakStrip();
                    fx.BladeRibbon.TimeScale = wasWorldPaused ? 0f : clock; fx.BladeRibbon.Emitting = emit;
                }

                if (fx.ChamberGlowMr == null)
                    fx.ChamberGlowMr = CreateLeiHengRigRenderer(fx.YokeBone != null ? fx.YokeBone : lv.WeaponBone, "LeiHengChamberGlow", lhQuadMesh, lhFireAddMat, fx.YokeBone != null ? Vector3.zero : new Vector3(0f, 0.28f, 0f));
                SetRigActive(fx.ChamberGlowMr, thrusterOn);
                if (thrusterOn)
                {
                    bool sav = thrusterAmmo == LeiHengAmmoKind.Savage;
                    fx.ChamberGlowMr.transform.rotation = camRot;
                    fx.ChamberGlowMr.transform.localScale = Vector3.one * ((sav ? 0.22f : 0.16f) * (0.90f + 0.12f * Mathf.Sin(fx.Phase * (sav ? 12f : 6.5f))));
                    block.Clear();
                    block.SetTexture(LhMainTexId, LoadLeiHengTex(sav ? "Fx_T_Shape_Impact_02" : "FX_Tex_Fire")); block.SetTexture(LhNoiseTexId, LoadLeiHengTex("fx_t_noise_18")); block.SetTexture(LhDissolveTexId, LoadLeiHengTex("fx_t_noise_31_hw"));
                    block.SetColor(LhCoreColorId, sav ? new Color(4.6f, 2.6f, 3.3f, 1f) : new Color(4.2f, 3.3f, 1.4f, 1f));
                    block.SetColor(LhMidColorId, sav ? new Color(3.9f, 0.34f, 0.92f, 1f) : new Color(3.3f, 0.95f, 0.10f, 1f));
                    block.SetColor(LhOuterColorId, sav ? new Color(2.4f, 0.10f, 0.56f, 1f) : new Color(2.0f, 0.18f, 0.05f, 1f));
                    block.SetVector(LhNoiseParamsId, new Vector4(1.6f, 1.6f, 0.6f, -1.2f)); block.SetFloat(LhWarpStrengthId, 0.09f); block.SetFloat(LhPhaseId, fx.Phase * 1.4f);
                    block.SetFloat(LhIntensityId, sav ? 1.55f : 1.15f); block.SetFloat(LhDissolveAmountId, 0f); block.SetFloat(LhUseLumaAlphaId, 1f);
                    fx.ChamberGlowMr.SetPropertyBlock(block);
                }

                UpdateLeiHengThrusterRig(lv, fx, thrusterOn, thrusterAmmo, comboThrust, hardCut, isDashTrail, clock);
            }

            // 4. Eye_L & Eye_R crimson-gold glints
            int innerCount = LeiHengInnerStrengthModifier.Of(unit)?.Stacks ?? 0;
            bool laserEyesOn = fx.EyeLasers != null && fx.EyeLasers.IsActive;
            bool eyesOn = !laserEyesOn && (innerCount >= 10 || comboActive || LeiHengShinModifier.Of(unit) != null);
            if (fx.EyeL != null && fx.EyeR != null)
            {
                if (fx.EyeLGlintMr == null)
                {
                    fx.EyeLGlintMr = CreateLeiHengRigRenderer(fx.EyeL, "LeiHengEyeLGlint", lhQuadMesh, lhSpriteAddMat, Vector3.zero);
                    fx.EyeRGlintMr = CreateLeiHengRigRenderer(fx.EyeR, "LeiHengEyeRGlint", lhQuadMesh, lhSpriteAddMat, Vector3.zero);
                }
                float frontVis = 0f;
                Vector3 headFwd = Vector3.zero, headUp = Vector3.up, toCam = Vector3.zero;
                if (eyesOn)
                {
                    var head = fx.HeadBone != null ? fx.HeadBone : fx.EyeL.parent;
                    headFwd = head != null ? head.forward : GetLeiHengForward(e, unit);
                    headUp = head != null ? head.up : Vector3.up;
                    Vector3 eyeMid = (fx.EyeL.position + fx.EyeR.position) * 0.5f;
                    toCam = cam != null ? (cam.transform.position - eyeMid) : -headFwd;
                    if (toCam.sqrMagnitude > 1e-6f) toCam.Normalize();
                    frontVis = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.14f, 0.38f, Vector3.Dot(headFwd, toCam)));
                }
                bool showEyes = eyesOn && frontVis > 0.01f;
                SetRigActive(fx.EyeLGlintMr, showEyes); SetRigActive(fx.EyeRGlintMr, showEyes);
                if (showEyes)
                {
                    float gp = 0.90f + 0.14f * Mathf.Sin(fx.Phase * 10f);
                    Vector3 eyeOff = headFwd * 0.076f + headUp * 0.011f + toCam * 0.006f;
                    fx.EyeLGlintMr.transform.SetPositionAndRotation(fx.EyeL.position + eyeOff, camRot);
                    fx.EyeRGlintMr.transform.SetPositionAndRotation(fx.EyeR.position + eyeOff, camRot);
                    fx.EyeLGlintMr.transform.localScale = fx.EyeRGlintMr.transform.localScale = new Vector3(0.068f * gp, 0.036f * gp, 1f);
                    ApplyLhSpriteMpb(fx.EyeLGlintMr, "Fx_T_Shape_Dot_01_hw", new Color(4.6f, 3.6f, 1.7f, 1f), new Color(3.4f, 0.16f, 0.14f, 1f), 1.85f * gp * frontVis);
                    fx.EyeRGlintMr.SetPropertyBlock(block);
                }
            }

            // 5. High Inner Strength speed wake anchored at Chest
            bool odOn = innerCount >= 8;
            if (odOn || fx.OverdriveTrail != null)
            {
                if (fx.OverdriveTrail == null)
                {
                    var anchor = fx.ChestBone != null ? fx.ChestBone : e.Transform;
                    var localOff = fx.ChestBone != null ? Vector3.zero : new Vector3(0f, 1.45f, 0f);
                    fx.OverdriveTrail = CreateLeiHengTrail(anchor, "LeiHengOverdriveTrail", localOff, 0.26f, 0.06f, LhCurve3(0.06f, 0.28f, 0.28f, 0.02f), lhGradOverdriveTrail);
                }
                if (!odOn)
                {
                    StopTrail(fx.OverdriveTrail);
                    fx.HasLastOdTrailPos = false;
                }
                else if (wasWorldPaused)
                {
                    fx.OverdriveTrail.emitting = false;
                    fx.OverdriveTrail.time = 3600f;
                }
                else
                {
                    Vector3 rp = e.Transform.position;
                    float moveSq = fx.HasLastOdTrailPos ? (rp - fx.LastOdTrailPos).sqrMagnitude : 0f;
                    bool odJumped = moveSq > 16f;
                    float unitDt = frameDt * clock;
                    bool odMoving = fx.HasLastOdTrailPos && !odJumped && unitDt > 1e-5f && (moveSq / (unitDt * unitDt)) > 0.36f;
                    fx.LastOdTrailPos = rp; fx.HasLastOdTrailPos = true;
                    fx.OverdriveTrail.time = 0.26f / Mathf.Max(0.1f, clock);
                    if (odJumped) fx.OverdriveTrail.Clear();
                    fx.OverdriveTrail.emitting = odMoving;
                }
            }
            fx.WasPaused = wasWorldPaused;
        }

        static void SyncLeiHengPs(ParticleSystem ps, bool active, bool worldPaused, bool wasPaused, float clock)
        {
            if (ps == null) return;
            if (!active) { if (ps.isPlaying || ps.isPaused || ps.particleCount > 0) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); return; }
            var main = ps.main; main.simulationSpeed = clock;
            if (worldPaused) { if (!ps.isPaused) ps.Pause(true); } else if (!ps.isPlaying || wasPaused) ps.Play(true);
        }

        static void ConfigureRigRend(Renderer r, Material mat) { r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; }

        static MeshRenderer CreateLeiHengRigRenderer(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = go.AddComponent<MeshRenderer>(); ConfigureRigRend(mr, mat); return mr;
        }

        static TrailRenderer CreateLeiHengTrail(Transform parent, string name, Vector3 localPos, float time, float minDist, AnimationCurve width, Gradient grad)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = localPos;
            var tr = go.AddComponent<TrailRenderer>(); tr.time = time; tr.minVertexDistance = minDist; tr.numCapVertices = 0; tr.numCornerVertices = 2;
            tr.alignment = LineAlignment.View; tr.textureMode = LineTextureMode.Stretch; ConfigureRigRend(tr, lhOverdriveTrailMat); tr.widthCurve = width; tr.colorGradient = grad; tr.emitting = false; return tr;
        }

        static ParticleSystem CreateLeiHengPs(Transform parent, string name, Vector3 localPos, Quaternion localRot, Material mat, bool worldSpace, float lifeMin, float lifeMax, float speedMin, float speedMax, float sizeMin, float sizeMax, float rate, int maxParticles, ParticleSystemShapeType shapeType, Vector3 shapeParam, Gradient grad, AnimationCurve sizeCurve, float gravity, float noiseStrength, float noiseFreq, float noiseScroll, float rotZ)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.SetLocalPositionAndRotation(localPos, localRot);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.playOnAwake = false; main.duration = 2f; main.simulationSpace = worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax); main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax); main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f); main.gravityModifier = gravity; main.maxParticles = maxParticles;
            var em = ps.emission; em.enabled = true; em.rateOverTime = rate;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = shapeType;
            if (shapeType == ParticleSystemShapeType.Box) sh.scale = shapeParam; else if (shapeType == ParticleSystemShapeType.ConeVolume) { sh.angle = shapeParam.x; sh.radius = shapeParam.y; sh.length = shapeParam.z; } else sh.radius = shapeParam.x;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = grad; var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);
            if (rotZ > 0f) { var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-rotZ, rotZ); }
            var noise = ps.noise; noise.enabled = true; noise.strength = noiseStrength; noise.frequency = noiseFreq; noise.scrollSpeed = noiseScroll; noise.damping = true; noise.octaveCount = 2;
            var rend = ps.GetComponent<ParticleSystemRenderer>(); ConfigureRigRend(rend, mat); rend.renderMode = ParticleSystemRenderMode.Billboard; return ps;
        }
    }
}
