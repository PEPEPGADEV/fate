using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class LeiHengFxState
        {
            public Transform CigarBone, YokeBone, EyeL, EyeR, BladeBaseAnchor, BladeTipAnchor;
            public bool BonesSearched, ReloadShellEjected, ReloadSlamFlashed, PrevGuardRefunded, PrevShinActive, InCombat, WasPaused;
            public VfxPlayer.BladeRibbon BladeRibbon;
            public MeshRenderer CigarEmberMr, ChamberGlowMr, EyeLGlintMr, EyeRGlintMr, GuardArcMr;
            public ParticleSystem CigarSmokePs;
            public LeiHengThrusterRig Thrusters;
            public TrailRenderer EyeLTrail, EyeRTrail, OverdriveTrail;
            public GameObject GuardArcRoot;
            public float EChargeAccum, ECoilAccum, RLeapTrailAccum, OverdriveWindAccum, PrevAttackSwing, Phase;
            public LeiHengAmmoKind LastQAmmo;
            public Vector3 LastRibbonPos, LastEyePos, LastOverdrivePos, LastOdTrailPos, LastCigarPos;
            public bool HasLastRibbonPos, HasLastEyePos, HasLastOverdrivePos, HasLastOdTrailPos, HasLastCigarPos;
        }

        sealed class LeiHengTargetFxRig
        {
            public GameObject Root;
            public ParticleSystem BurnPs;
            public MeshRenderer PreyRingMr, PreyGlyphMr;
            public int LastBurnTier;
            public float Phase;
            public bool BurnVisible, PreyVisible, WasPaused;
        }

        static readonly Vector3 LhCigarTipOffset = new Vector3(0f, 0.106f, 0.004f), LhBladeBaseOffset = new Vector3(0f, 0.42f, 0f), LhBladeTipOffset = new Vector3(0f, 1.35f, 0f);
        static readonly Color LhRibbonSavage = new Color(1f, 0.22f, 0.18f, 0.92f), LhRibbonTigermark = new Color(1f, 0.62f, 0.12f, 0.85f), LhRibbonSteel = new Color(0.95f, 0.88f, 0.78f, 0.65f);

        readonly Dictionary<int, LeiHengTargetFxRig> lhTargetFx = new Dictionary<int, LeiHengTargetFxRig>(8);
        readonly List<int> lhStaleTargetIds = new List<int>(8);
        static Material lhCigarSmokePsMat, lhBladeFlamePsMat, lhEyeTrailMat;
        static Gradient lhGradBurnLow, lhGradBurnMid, lhGradBurnWhiteHeat, lhGradCigarSmoke, lhGradEyeTrail, lhGradOverdriveTrail;

        static LeiHengFxState EnsureLeiHengFxState(LeiHengLoadoutView lv) => lv.Fx ??= new LeiHengFxState();
        static AnimationCurve LhCurve3(float v0, float t1, float v1, float v2) => new AnimationCurve(new Keyframe(0f, v0), new Keyframe(t1, v1), new Keyframe(1f, v2));
        static void SetRigActive(Component c, bool on) { if (c != null && c.gameObject.activeSelf != on) c.gameObject.SetActive(on); }
        static void StopPs(ParticleSystem ps) { if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
        static void StopTrail(TrailRenderer tr) { if (tr != null) { tr.emitting = false; tr.Clear(); } }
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
                lhEyeTrailMat = MakeLhMode3Mat(sh, "LeiHengEyeTrail", 3057, true, "gradient3", new Color(2.6f, 2.5f, 2.2f, 1f), new Color(1.6f, 1.25f, 1.15f, 1f), 1.35f, "fx_t_noise_16_hw", 0.28f);
            }
            if (lhGradBurnLow != null) return;
            lhGradBurnLow = BuildLhGradient(new Color(1f, 0.78f, 0.22f), 0.72f, new Color(0.98f, 0.42f, 0.06f), 0.58f, new Color(0.75f, 0.14f, 0.02f), 0.16f);
            lhGradBurnMid = BuildLhGradient(new Color(1f, 0.88f, 0.35f), 0.92f, new Color(1f, 0.24f, 0.08f), 0.78f, new Color(0.82f, 0.05f, 0.14f), 0.24f);
            lhGradBurnWhiteHeat = BuildLhGradient(new Color(1f, 1f, 0.96f), 1.0f, new Color(1f, 0.90f, 0.48f), 0.92f, new Color(1f, 0.42f, 0.14f), 0.34f);
            lhGradCigarSmoke = BuildLhGradient(new Color(0.80f, 0.80f, 0.84f), 0.36f, new Color(0.66f, 0.66f, 0.70f), 0.26f, new Color(0.52f, 0.52f, 0.56f), 0.08f);
            lhGradEyeTrail = BuildLhGradient(new Color(1f, 0.94f, 0.62f), 0.95f, new Color(1f, 0.24f, 0.14f), 0.68f, new Color(0.85f, 0.05f, 0.22f), 0f, false);
            lhGradOverdriveTrail = BuildLhGradient(new Color(1f, 0.74f, 0.24f), 0.86f, new Color(0.98f, 0.18f, 0.16f), 0.56f, new Color(0.62f, 0.04f, 0.22f), 0f, false);
        }

        static void ResolveLeiHengFxBones(Entry e, LeiHengLoadoutView lv, LeiHengFxState fx)
        {
            if (fx.BonesSearched || e == null || e.Transform == null) return;
            fx.BonesSearched = true;
            var all = e.Transform.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                var tr = all[i];
                if (tr.name == "Cigar_B") fx.CigarBone = tr;
                else if (tr.name == "Gunblade_Yoke") fx.YokeBone = tr;
                else if (tr.name == "Eye_L") fx.EyeL = tr;
                else if (tr.name == "Eye_R") fx.EyeR = tr;
                else if (tr.name == "Weapon_R" && lv.WeaponBone == null) lv.WeaponBone = tr;
            }
            if (lv.WeaponBone == null && fx.YokeBone != null && fx.YokeBone.parent != null) lv.WeaponBone = fx.YokeBone.parent;
        }

        static Vector3 GetLeiHengForward(Entry e, Unit unit)
        {
            if (e != null && e.Transform != null) { var f = e.Transform.forward; f.y = 0f; if (f.sqrMagnitude > 1e-5f) return f.normalized; }
            if (unit != null) { var f = new Vector3(unit.Facing.X, 0f, unit.Facing.Y); if (f.sqrMagnitude > 1e-5f) return f.normalized; }
            return Vector3.forward;
        }

        static Vector3 GetLeiHengWeaponPos(Entry e, LeiHengLoadoutView lv, LeiHengFxState fx) =>
            fx != null && fx.YokeBone != null ? fx.YokeBone.position : lv != null && lv.WeaponBone != null ? lv.WeaponBone.TransformPoint(new Vector3(0f, 0.28f, 0f))
            : e.Transform.position + Vector3.up * 1.05f + GetLeiHengForward(e, e.CurrentUnit) * 0.45f;

        static void MarkLeiHengFxSeen(LeiHengLoadoutView lv, Unit unit, bool resetActive)
        {
            if (lv == null) return;
            var fx = EnsureLeiHengFxState(lv);
            fx.PrevAttackSwing = unit?.AttackSwingRemaining ?? 0f; fx.PrevGuardRefunded = LeiHengW.Of(unit)?.RefundedThisGuard ?? false;
            fx.PrevShinActive = LeiHengD.Of(unit)?.ShinActive ?? false; fx.LastQAmmo = LeiHengQ.Of(unit)?.ActiveDashAmmo ?? LeiHengAmmoKind.None;
            fx.ReloadShellEjected = fx.ReloadSlamFlashed = false; fx.EChargeAccum = fx.ECoilAccum = fx.RLeapTrailAccum = fx.OverdriveWindAccum = 0f;
            if (resetActive) HideLeiHengFxRigs(fx);
        }

        static void HideLeiHengFxRigs(LeiHengFxState fx)
        {
            if (fx == null) return;
            if (fx.BladeRibbon != null) { fx.BladeRibbon.Emitting = false; fx.BladeRibbon.BreakStrip(); fx.BladeRibbon.Clear(); }
            SetRigActive(fx.CigarEmberMr, false); SetRigActive(fx.ChamberGlowMr, false); SetRigActive(fx.EyeLGlintMr, false); SetRigActive(fx.EyeRGlintMr, false);
            StopPs(fx.CigarSmokePs); HideLeiHengThrusterRig(fx.Thrusters); StopTrail(fx.EyeLTrail); StopTrail(fx.EyeRTrail); StopTrail(fx.OverdriveTrail);
            if (fx.GuardArcRoot != null) fx.GuardArcRoot.SetActive(false);
            fx.HasLastRibbonPos = fx.HasLastEyePos = fx.HasLastOverdrivePos = fx.HasLastOdTrailPos = fx.HasLastCigarPos = false;
        }

        static void CleanupLeiHengFx(LeiHengLoadoutView lv)
        {
            if (lv?.Fx == null) return;
            var fx = lv.Fx; fx.BladeRibbon?.Destroy(); fx.BladeRibbon = null;
            DestroyRigGo(fx.BladeBaseAnchor); DestroyRigGo(fx.BladeTipAnchor); DestroyRigGo(fx.CigarEmberMr); DestroyRigGo(fx.CigarSmokePs);
            DestroyRigGo(fx.ChamberGlowMr); DestroyLeiHengThrusterRig(ref fx.Thrusters); DestroyRigGo(fx.EyeLGlintMr); DestroyRigGo(fx.EyeRGlintMr);
            DestroyRigGo(fx.EyeLTrail); DestroyRigGo(fx.EyeRTrail); DestroyRigGo(fx.OverdriveTrail);
            if (fx.GuardArcRoot != null) Destroy(fx.GuardArcRoot);
            lv.Fx = null;
        }

        void ClearLeiHengTargetStatusFx()
        {
            foreach (var kv in lhTargetFx) if (kv.Value != null && kv.Value.Root != null) Destroy(kv.Value.Root);
            lhTargetFx.Clear(); lhStaleTargetIds.Clear();
            DestroyRuntimeObj(ref lhCigarSmokePsMat); DestroyRuntimeObj(ref lhBladeFlamePsMat); DestroyRuntimeObj(ref lhEyeTrailMat);
        }

        void OnLeiHengFxCastStart(Entry e, LeiHengLoadoutView lv, Unit unit, int abilityIndex, bool hidden)
        {
            if (hidden || e == null || e.Transform == null || lv == null || unit == null || (uint)abilityIndex >= (uint)unit.Abilities.Count) return;
            var fx = EnsureLeiHengFxState(lv); ResolveLeiHengFxBones(e, lv, fx);
            var ab = unit.Abilities[abilityIndex]; var d = LeiHengD.Of(unit);
            var ammo = (d != null && d.Ammo > 0) ? d.LoadedKind : LeiHengAmmoKind.None;
            var pos = e.Transform.position; var fwd = GetLeiHengForward(e, unit); var breechPos = GetLeiHengWeaponPos(e, lv, fx);
            if (ab is LeiHengD) { fx.ReloadShellEjected = fx.ReloadSlamFlashed = false; SpawnLeiHengImpactSparks(unit.Id, breechPos, fwd, ammo, 0.48f); }
            else if (ab is LeiHengQ) SpawnLeiHengImpactSparks(unit.Id, breechPos, fwd, ammo, 0.65f);
            else if (ab is LeiHengE) { fx.EChargeAccum = fx.ECoilAccum = 0f; SpawnLeiHengChargeRing(unit.Id, e.Transform, new Vector3(0f, 0.90f, 0.15f), pos + Vector3.up * 0.90f, ammo == LeiHengAmmoKind.Savage, 1.25f, Mathf.Clamp(ab.CastTimeFor(unit), 0.25f, 0.55f), true); }
            else if (ab is LeiHengR)
            {
                fx.RLeapTrailAccum = 0f;
                SpawnLeiHengChargeRing(unit.Id, e.Transform, new Vector3(0f, 0.78f, 0f), pos + Vector3.up * 0.78f, ammo == LeiHengAmmoKind.Savage, 1.35f, Mathf.Clamp(ab.CastTimeFor(unit), 0.24f, 0.45f), true);
                SpawnLeiHengWindStreaks(unit.Id, pos, -fwd, ammo == LeiHengAmmoKind.None ? LeiHengAmmoKind.Tigermark : ammo, 3, 0.85f);
            }
            else if (ab is LeiHengF) SpawnLeiHengChargeRing(unit.Id, e.Transform, new Vector3(0f, 1.05f, 0f), pos + Vector3.up * 1.05f, true, 1.45f, Mathf.Clamp(ab.CastTimeFor(unit), 0.24f, 0.42f), true);
        }

        void OnLeiHengFxCastExecute(Entry e, LeiHengLoadoutView lv, Unit unit, int abilityIndex, bool hidden)
        {
            if (hidden || e == null || e.Transform == null || lv == null || unit == null || (uint)abilityIndex >= (uint)unit.Abilities.Count) return;
            var fx = EnsureLeiHengFxState(lv); ResolveLeiHengFxBones(e, lv, fx);
            var ab = unit.Abilities[abilityIndex]; var pos = e.Transform.position; var fwd = GetLeiHengForward(e, unit);
            var orient = Quaternion.LookRotation(fwd, Vector3.up); var breechPos = GetLeiHengWeaponPos(e, lv, fx);
            if (ab is LeiHengD dAb)
            {
                bool sav = dAb.LoadedKind == LeiHengAmmoKind.Savage;
                SpawnLeiHengChargeRing(unit.Id, lv.WeaponBone != null ? lv.WeaponBone : e.Transform, lv.WeaponBone != null ? new Vector3(0f, 0.36f, 0f) : new Vector3(0f, 1.05f, 0.35f), breechPos, sav, 1.05f, 0.34f);
                SpawnLeiHengFlashLight(unit.Id, breechPos, sav ? new Color(1f, 0.18f, 0.42f) : new Color(1f, 0.65f, 0.16f), 5.6f, 5.5f, 0.24f);
            }
            else if (ab is LeiHengQ q)
            {
                var ammo = fx.LastQAmmo = q.ActiveDashAmmo;
                SpawnLeiHengDashLaunch(unit.Id, pos, fwd, ammo, ammo != LeiHengAmmoKind.None ? 1.15f : 0.95f);
                if (ammo != LeiHengAmmoKind.None) { SpawnLeiHengGunBurst(unit.Id, breechPos, -fwd, ammo, 0.96f, ammo == LeiHengAmmoKind.Savage); SpawnLeiHengWindStreaks(unit.Id, pos + fwd * 0.5f, fwd, ammo, 5, 1.15f); }
            }
            else if (ab is LeiHengQRecast q2)
            {
                var ammo = q2.LastExecutedAmmo;
                // skill_1_q2 sweeps Left (-110 deg) -> Front -> High-Right (+82 deg): flipDir=false, roll=+16 deg!
                SpawnLeiHengSlashArc(unit.Id, pos + Vector3.up * 1.38f, orient, 2.85f, 205f, false, ammo, 0.30f, 16f, intensity: 1.55f);
                if (ammo != LeiHengAmmoKind.None) { SpawnLeiHengGunBurst(unit.Id, breechPos, -fwd, ammo, 1.05f, ammo == LeiHengAmmoKind.Savage); SpawnLeiHengWindStreaks(unit.Id, pos, fwd, ammo, 4, 1.12f); if (ammo == LeiHengAmmoKind.Savage) SpawnLeiHengGlyphBurst(unit.Id, pos + fwd * 1.35f, ammo, 3, 1.30f); }
            }
            else if (ab is LeiHengW) SpawnLeiHengImpactSparks(unit.Id, breechPos, fwd, LeiHengAmmoKind.Tigermark, 0.85f);
            else if (ab is LeiHengWEvade) SpawnLeiHengDashLaunch(unit.Id, pos, fwd, LeiHengD.Of(unit)?.LoadedKind ?? LeiHengAmmoKind.Tigermark, 1.0f, evadeBack: true);
            else if (ab is LeiHengE le)
            {
                // skill_2 Hit 1 sweeps High-Right (+86 deg) -> Front -> Left (-144 deg): flipDir=true, roll=+22 deg!
                SpawnLeiHengSlashArc(unit.Id, pos + Vector3.up * 1.35f, orient, 2.75f, 190f, true, le.LastHitAmmo, 0.28f, 22f, intensity: 1.48f);
                if (le.LastHitAmmo != LeiHengAmmoKind.None) SpawnLeiHengGunBurst(unit.Id, breechPos, -fwd, le.LastHitAmmo, 0.96f);
            }
            else if (ab is LeiHengR lr)
            {
                var ammo = lr.LeapAmmo;
                SpawnLeiHengGunBurst(unit.Id, pos + Vector3.up * 0.65f, (Vector3.down - fwd * 0.45f).normalized, ammo == LeiHengAmmoKind.None ? LeiHengAmmoKind.Tigermark : ammo, 1.25f, heavy: true);
                SpawnLeiHengChargeRing(unit.Id, null, Vector3.zero, pos + Vector3.up * 0.16f, ammo == LeiHengAmmoKind.Savage, 1.45f, 0.32f);
            }
            else if (ab is LeiHengF lf)
            {
                SpawnLeiHengChargeRing(unit.Id, e.Transform, new Vector3(0f, 1.05f, 0f), pos + Vector3.up * 1.05f, true, 1.85f, 0.42f);
                SpawnLeiHengShellEject(unit.Id, breechPos, e.Transform.right, Vector3.up, 6, savage: true);
                SpawnLeiHengGunBurst(unit.Id, pos + Vector3.up * 0.85f, Vector3.up, LeiHengAmmoKind.Savage, 1.15f, heavy: true);
                SpawnLeiHengFlashLight(unit.Id, pos + Vector3.up * 1.20f, new Color(1f, 0.16f, 0.30f), 8.5f, 7.5f, 0.30f);
                int pid = lf.MarkedPreyId;
                if ((uint)pid < (uint)entries.Count && entries[pid] != null && entries[pid].Transform != null && !entries[pid].HiddenByFog)
                    SpawnLeiHengChargeRing(unit.Id, entries[pid].Transform, new Vector3(0f, 1.05f, 0f), entries[pid].Transform.position + Vector3.up * 1.05f, true, 1.35f, 0.36f, true);
            }
            else if (ab is LeiHengBlastVault t)
            {
                var ammo = t.ActiveVaultAmmo == LeiHengAmmoKind.None ? LeiHengAmmoKind.Tigermark : t.ActiveVaultAmmo;
                bool sav = ammo == LeiHengAmmoKind.Savage; Vector3 cOrg = pos + Vector3.up * 0.95f + fwd * 0.25f;
                SpawnLeiHengGunBurst(unit.Id, cOrg, fwd, ammo, sav ? 1.35f : 1.15f, heavy: true);
                SpawnLeiHengGunBurst(unit.Id, cOrg, Quaternion.Euler(0f, -32f, 0f) * fwd, ammo, sav ? 1.05f : 0.88f);
                SpawnLeiHengGunBurst(unit.Id, cOrg, Quaternion.Euler(0f, 32f, 0f) * fwd, ammo, sav ? 1.05f : 0.88f);
                SpawnLeiHengWindStreaks(unit.Id, pos + fwd * 0.4f, fwd, ammo, 5, 1.25f);
                SpawnLeiHengDashLaunch(unit.Id, pos, -fwd, ammo, 1.15f, evadeBack: true);
            }
        }

        void OnLeiHengFxDashHit(Entry e, LeiHengLoadoutView lv, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (hidden || e == null || e.Transform == null || lv == null || unit == null || (uint)ev.AbilityIndex >= (uint)unit.Abilities.Count || !(unit.Abilities[ev.AbilityIndex] is LeiHengQ)) return;
            var fx = EnsureLeiHengFxState(lv); var fwd = GetLeiHengForward(e, unit);
            Vector3 hitPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) + Vector3.up * 0.95f
                : (uint)ev.SecondaryId < (uint)entries.Count && entries[ev.SecondaryId] != null && entries[ev.SecondaryId].Transform != null ? HitPos(entries[ev.SecondaryId])
                : e.Transform.position + fwd * 0.85f + Vector3.up * 0.95f;
            SpawnLeiHengImpactSparks(unit.Id, hitPos, fwd, fx.LastQAmmo, 1.15f, lanceFlash: true);
            // skill_1_q1 sweeps High-Right (+77 deg) -> Front -> Low-Left (-78 deg): flipDir=true, roll=+28 deg!
            SpawnLeiHengSlashArc(unit.Id, hitPos, Quaternion.LookRotation(fwd, Vector3.up), 1.85f, 165f, true, fx.LastQAmmo, 0.22f, 28f, withGlyphs: false, intensity: 1.40f);
        }

        void OnLeiHengFxSimEvent(Entry e, LeiHengLoadoutView lv, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (hidden || e == null || e.Transform == null || lv == null || unit == null) return;
            var fx = EnsureLeiHengFxState(lv); var pos = e.Transform.position; var fwd = GetLeiHengForward(e, unit);
            if (ev.Kind == SimEventKind.DefenseBlocked || ev.Kind == SimEventKind.DefenseParried)
            {
                Vector3 sparkPos = pos + Vector3.up * 1.05f + fwd * 0.72f;
                SpawnLeiHengImpactSparks(unit.Id, sparkPos, fwd, LeiHengAmmoKind.Tigermark, 1.35f, lanceFlash: true);
                var lw = LeiHengW.Of(unit);
                if (lw != null && lw.RefundedThisGuard && !fx.PrevGuardRefunded) { fx.PrevGuardRefunded = true; SpawnLeiHengChargeRing(unit.Id, e.Transform, new Vector3(0f, 1.05f, 0.25f), sparkPos, LeiHengTalents.HasSavageIgnition(unit), 1.12f, 0.30f); }
            }
            else if (ev.Kind == SimEventKind.DashEnd && (ev.DashEnd == DashEnd.Completed || ev.DashEnd == DashEnd.Duration)
                && (uint)ev.AbilityIndex < (uint)unit.Abilities.Count && unit.Abilities[ev.AbilityIndex] is LeiHengWEvade)
            {
                var d = LeiHengD.Of(unit); var ammo = (d != null && d.Ammo > 0) ? d.LoadedKind : LeiHengAmmoKind.None;
                // Counter-slash clip (skill_3 f66..f77) sweeps Right (+61 deg) -> Front -> Back-Left (-115 deg): CCW flipDir=true!
                SpawnLeiHengSlashArc(unit.Id, pos + Vector3.up * 1.05f, Quaternion.LookRotation(fwd, Vector3.up), 2.45f, 360f, true, ammo, 0.28f, 6f, withGlyphs: false, intensity: 1.48f);
                SpawnLeiHengImpactSparks(unit.Id, pos + Vector3.up * 1.05f, fwd, ammo, 1.05f);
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

        void TriggerLeiHengESlashStepFx(Entry e, LeiHengLoadoutView lv, Unit unit, LeiHengE le, bool localOwned, bool hidden)
        {
            if (hidden || e == null || e.Transform == null || lv == null || unit == null || le == null) return;
            var fx = EnsureLeiHengFxState(lv); ResolveLeiHengFxBones(e, lv, fx);
            var pos = e.Transform.position; var fwd = GetLeiHengForward(e, unit);
            var orient = Quaternion.LookRotation(fwd, Vector3.up); var breechPos = GetLeiHengWeaponPos(e, lv, fx); var ammo = le.LastHitAmmo;
            if (le.LastSlashIndex == 2)
            {
                // skill_2 Hit 2 sweeps Low-Left (-126 deg) -> Front -> High-Right (+82 deg): flipDir=false, roll=+22 deg!
                SpawnLeiHengSlashArc(unit.Id, pos + Vector3.up * 1.35f, orient, 2.80f, 190f, false, ammo, 0.28f, 22f, intensity: 1.52f);
                SpawnLeiHengGunBurst(unit.Id, breechPos, -fwd, ammo, ammo != LeiHengAmmoKind.None ? 1.05f : 0.72f, ammo == LeiHengAmmoKind.Savage);
                SpawnLeiHengWindStreaks(unit.Id, pos, fwd, ammo, 4, 1.10f);
            }
            else if (le.LastSlashIndex >= 3)
            {
                // skill_2 Hit 3 is a crushing Top-to-Bottom overhead guillotine: roll=-82 deg maps tail (-X) to Top (+Y) and head (+X) to Ground (-Y)!
                SpawnLeiHengSlashArc(unit.Id, pos + fwd * 0.35f + Vector3.up * 1.42f, orient, 2.85f, 195f, false, ammo, 0.34f, -82f, 10f, intensity: 1.72f);
                SpawnLeiHengSlashArc(unit.Id, pos + Vector3.up * 0.95f, orient, 2.75f, 200f, true, ammo, 0.30f, intensity: 1.50f);
                SpawnLeiHengGunBurst(unit.Id, breechPos, -fwd, ammo, 1.25f, heavy: true);
                SpawnLeiHengGroundEruption(unit.Id, pos + fwd * 1.6f, 2.35f, ammo, heavy: ammo == LeiHengAmmoKind.Savage);
                SpawnLeiHengGlyphBurst(unit.Id, pos + fwd * 1.4f, ammo, 4, 1.40f);
                if (localOwned) FollowCamera.Shake(9.5f, 0.22f);
            }
        }

        void TriggerLeiHengRSlamFx(Entry e, LeiHengLoadoutView lv, Unit unit, LeiHengR lr, bool localOwned, bool hidden)
        {
            if (e == null || e.Transform == null || lv == null || unit == null || lr == null) return;
            var slamPos = WorldScale.ToWorld(lr.LastSlamPosition); var fwd = GetLeiHengForward(e, unit); var ammo = lr.LastSlamAmmo;
            // In tanglecleaver f27..42 the buried blade strikes Z=+1.01..+1.88m ahead of Lei Heng's feet!
            var impactPos = slamPos + fwd * 1.72f;
            if (hidden && !IsPointVisible(lr.LastSlamPosition) && !IsPointVisible(WorldScale.ToSim(impactPos))) return;
            // Vertical Top-to-Bottom cleave (roll=-86 deg maps tail -X to high overhead +Y and leading head +X down into impactPos)!
            SpawnLeiHengSlashArc(unit.Id, slamPos + fwd * 0.42f + Vector3.up * 1.50f, Quaternion.LookRotation(fwd, Vector3.up), 2.75f, 195f, false, ammo, 0.34f, -86f, 12f, intensity: 1.82f);
            SpawnLeiHengGroundEruption(unit.Id, impactPos, 2.65f, ammo, heavy: true, outerWaveRadiusMeters: ammo != LeiHengAmmoKind.None ? 4.15f : 0f);
            SpawnLeiHengImpactSparks(unit.Id, impactPos + Vector3.up * 0.25f, fwd, ammo, 1.50f, lanceFlash: true);
            if (ammo == LeiHengAmmoKind.Savage) SpawnLeiHengGlyphBurst(unit.Id, impactPos, ammo, 5, 1.75f);
        }

        void StepLeiHengFxUpdate(Entry e, int entryIndex, Simulation drawnWorld, Unit unit, LeiHengLoadoutView lv, bool localOwned, bool hidden)
        {
            if (e == null || e.Transform == null || lv == null || unit == null) return;
            var fx = EnsureLeiHengFxState(lv); ResolveLeiHengFxBones(e, lv, fx);
            fx.InCombat = IsLeiHengInCombat(drawnWorld, unit);
            float dt = wasWorldPaused ? 0f : frameDt * ResolveUnitClock(entryIndex);
            var d = LeiHengD.Of(unit); var pos = e.Transform.position; var fwd = GetLeiHengForward(e, unit); var breechPos = GetLeiHengWeaponPos(e, lv, fx);

            // 1. Basic Attack swing completion
            if (!hidden && fx.PrevAttackSwing > 0f && unit.AttackSwingRemaining <= 0f && unit.IsAlive && !unit.IsStunned && unit.Casting == null && unit.Dash == null && unit.MoveTarget == null)
            {
                var ammo = (d != null && d.Ammo > 0) ? d.LoadedKind : LeiHengAmmoKind.None; bool flip = e.AttackAnimToggle;
                SpawnLeiHengSlashArc(unit.Id, pos + Vector3.up * (flip ? 1.15f : 1.30f), Quaternion.LookRotation(fwd, Vector3.up), 2.15f, 160f, flip, ammo, 0.24f, flip ? 30f : 22f, withGlyphs: false, intensity: 1.30f);
                SpawnLeiHengImpactSparks(unit.Id, pos + Vector3.up * 1.00f + fwd * 1.35f, fwd, ammo, 0.92f, lanceFlash: true);
            }
            fx.PrevAttackSwing = unit.AttackSwingRemaining;

            // 2. D Reload timed shell eject & slam flash
            if (unit.IsAlive && unit.Casting is LeiHengD reload)
            {
                float cf = Mathf.Clamp01(reload.CastFraction(unit));
                if (!hidden && cf >= 0.27f && !fx.ReloadShellEjected) { fx.ReloadShellEjected = true; SpawnLeiHengShellEject(unit.Id, fx.YokeBone != null ? fx.YokeBone.position : breechPos, e.Transform.right, Vector3.up, 5, reload.LoadedKind == LeiHengAmmoKind.Savage); }
                if (!hidden && cf >= 0.67f && !fx.ReloadSlamFlashed) { fx.ReloadSlamFlashed = true; SpawnLeiHengImpactSparks(unit.Id, breechPos, fwd, (reload.ShinActive || LeiHengOverdriveModifier.Of(unit) != null || (reload.Ammo == 0 && LeiHengTalents.HasSavageIgnition(unit))) ? LeiHengAmmoKind.Savage : LeiHengAmmoKind.Tigermark, 0.75f); }
            }
            else fx.ReloadShellEjected = fx.ReloadSlamFlashed = false;

            // 3. W Guard refund fallback
            var lw = LeiHengW.Of(unit);
            if (!(lw != null && lw.StanceActive && lw.RefundedThisGuard)) fx.PrevGuardRefunded = false;
            else if (!fx.PrevGuardRefunded && !hidden) { fx.PrevGuardRefunded = true; SpawnLeiHengChargeRing(unit.Id, e.Transform, new Vector3(0f, 1.05f, 0.25f), pos + Vector3.up * 1.05f + fwd * 0.55f, LeiHengTalents.HasSavageIgnition(unit), 1.12f, 0.30f); }

            // 4. E charge sparks + Hit3Coil pulse
            var le = LeiHengE.Of(unit);
            if (!hidden && unit.IsAlive && !unit.IsStunned && le != null)
            {
                if (unit.Casting == le) { if ((fx.EChargeAccum += dt) >= 0.11f) { fx.EChargeAccum -= 0.11f; SpawnLeiHengImpactSparks(unit.Id, breechPos, fwd, (d != null && d.Ammo > 0) ? d.LoadedKind : LeiHengAmmoKind.None, 0.58f); } }
                else fx.EChargeAccum = 0f;
                if (le.Stage == LeiHengEStage.Hit3Coil)
                {
                    var coilAmmo = (d != null && d.Ammo > 0) ? d.LoadedKind : le.LastHitAmmo;
                    if (fx.ECoilAccum <= 0f) SpawnLeiHengChargeRing(unit.Id, e.Transform, new Vector3(0f, 0.92f, 0.15f), pos + Vector3.up * 0.92f, coilAmmo == LeiHengAmmoKind.Savage, 1.32f, Mathf.Clamp(le.Hit3Coil, 0.22f, 0.42f), true);
                    int prevBeat = Mathf.FloorToInt(fx.ECoilAccum / 0.09f); fx.ECoilAccum += dt;
                    if (Mathf.FloorToInt(fx.ECoilAccum / 0.09f) > prevBeat) SpawnLeiHengImpactSparks(unit.Id, breechPos, Vector3.up, coilAmmo, 0.72f);
                }
                else fx.ECoilAccum = 0f;
            }
            else fx.EChargeAccum = fx.ECoilAccum = 0f;

            // 5. R airborne trail
            var lr = LeiHengR.Of(unit);
            if (!hidden && unit.IsAlive && lr != null && lr.Leaping)
            {
                fx.RLeapTrailAccum += dt;
                var trailAmmo = lr.LeapAmmo == LeiHengAmmoKind.None ? LeiHengAmmoKind.Tigermark : lr.LeapAmmo;
                while (fx.RLeapTrailAccum >= 0.045f) { fx.RLeapTrailAccum -= 0.045f; SpawnLeiHengLeapPuff(unit.Id, pos + Vector3.up * 0.85f, fwd, trailAmmo); }
            }
            else fx.RLeapTrailAccum = 0f;

            // 6. F Overdrive wind streaks
            if (!hidden && unit.IsAlive && LeiHengOverdriveModifier.Of(unit) != null)
            {
                if (fx.HasLastOverdrivePos)
                {
                    Vector3 delta = pos - fx.LastOverdrivePos; delta.y = 0f;
                    if (delta.sqrMagnitude > 0.0004f && delta.sqrMagnitude < 25f && (fx.OverdriveWindAccum += dt) >= 0.16f) { fx.OverdriveWindAccum = 0f; SpawnLeiHengWindStreaks(unit.Id, pos, delta.normalized, LeiHengAmmoKind.Savage, 2, 0.90f); }
                }
                fx.LastOverdrivePos = pos; fx.HasLastOverdrivePos = true;
            }
            else { fx.OverdriveWindAccum = 0f; fx.HasLastOverdrivePos = false; }

            // 7. Shin ignition flare
            bool shinNow = unit.IsAlive && d != null && d.ShinActive;
            if (shinNow && !fx.PrevShinActive && !hidden)
            {
                SpawnLeiHengChargeRing(unit.Id, e.Transform, new Vector3(0f, 1.05f, 0f), pos + Vector3.up * 1.05f, false, 1.65f, 0.42f);
                SpawnLeiHengFlashLight(unit.Id, pos + Vector3.up * 1.15f, new Color(1f, 0.72f, 0.22f), 7.5f, 7.0f, 0.32f);
            }
            fx.PrevShinActive = shinNow;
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

        void StepLeiHengLateUpdate()
        {
            var cam = Camera.main; Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
            block ??= new MaterialPropertyBlock();
            for (int i = 0; i < entries.Count; i++)
                if (entries[i]?.LoadoutView is LeiHengLoadoutView lv) UpdateLeiHengBoneRigs(entries[i], i, entries[i].CurrentUnit, lv, camRot);
            StepLeiHengTargetStatusRigs(camRot);
        }

        void ApplyLhSpriteMpb(MeshRenderer mr, string tex, Color core, Color outer, float intensity)
        {
            block.Clear(); block.SetTexture(LhMainTexId, LoadLeiHengTex(tex));
            block.SetColor(LhCoreColorId, core); block.SetColor(LhOuterColorId, outer);
            block.SetFloat(LhIntensityId, intensity); block.SetFloat(LhUseLumaAlphaId, 1f); block.SetFloat(LhDissolveAmountId, 0f); block.SetFloat(LhWarpStrengthId, 0f);
            mr.SetPropertyBlock(block);
        }

        void UpdateLeiHengBoneRigs(Entry e, int entryIndex, Unit unit, LeiHengLoadoutView lv, Quaternion camRot)
        {
            var fx = EnsureLeiHengFxState(lv);
            bool aliveVisible = unit != null && unit.IsAlive && !e.HiddenByFog && !e.HiddenInSky && !e.MeshHidden && e.Transform != null && e.Transform.gameObject.activeSelf;
            if (!aliveVisible) { HideLeiHengFxRigs(fx); fx.WasPaused = wasWorldPaused; return; }

            EnsureLeiHengFxMaterials(); ResolveLeiHengFxBones(e, lv, fx);
            float clock = ResolveUnitClock(entryIndex); fx.Phase += wasWorldPaused ? 0f : frameDt * clock;
            var d = LeiHengD.Of(unit);
            bool comboActive = LeiHengCombo.Of(unit)?.Active == true || unit.Casting is LeiHengCombo;
            var loadedAmmo = comboActive ? LeiHengAmmoKind.Savage : (d != null && d.Ammo > 0 ? d.LoadedKind : LeiHengAmmoKind.None);

            // 1. Cigar ember + curling smoke (Cigar_B)
            if (fx.CigarBone != null)
            {
                if (fx.CigarEmberMr == null) fx.CigarEmberMr = CreateLeiHengRigRenderer(fx.CigarBone, "LeiHengCigarEmber", lhQuadMesh, lhSpriteAddMat, LhCigarTipOffset);
                if (fx.CigarSmokePs == null)
                    fx.CigarSmokePs = CreateLeiHengPs(fx.CigarBone, "LeiHengCigarSmoke", LhCigarTipOffset, Quaternion.identity, lhCigarSmokePsMat, true,
                        0.85f, 1.35f, 0.03f, 0.08f, 0.055f, 0.095f, 7.5f, 28, ParticleSystemShapeType.Sphere, new Vector3(0.012f, 0f, 0f), lhGradCigarSmoke, LhCurve3(0.45f, 0.45f, 1.35f, 2.25f), -0.14f, 0.22f, 2.4f, 0.45f, 0.8f);
                Vector3 cPos = fx.CigarEmberMr.transform.position;
                bool jumped = fx.HasLastCigarPos && (cPos - fx.LastCigarPos).sqrMagnitude > 6.25f;
                fx.LastCigarPos = cPos; fx.HasLastCigarPos = true;
                SetRigActive(fx.CigarEmberMr, true);
                float breath = 0.5f + 0.5f * Mathf.Sin(fx.Phase * (fx.InCombat ? 3.8f : 1.7f));
                fx.CigarEmberMr.transform.rotation = camRot; fx.CigarEmberMr.transform.localScale = Vector3.one * Mathf.Lerp(0.055f, fx.InCombat ? 0.095f : 0.075f, breath);
                ApplyLhSpriteMpb(fx.CigarEmberMr, "FX_Tex_Fire", new Color(4.2f, 2.2f, 0.55f, 1f), new Color(2.6f, 0.35f, 0.04f, 1f), Mathf.Lerp(1.05f, fx.InCombat ? 2.15f : 1.55f, breath));
                if (jumped) fx.CigarSmokePs.Clear(true);
                SyncLeiHengPs(fx.CigarSmokePs, true, wasWorldPaused, fx.WasPaused, clock);
            }

            // 2. Weapon_R BladeRibbon + ChamberGlow + BladeFlamePs
            if (lv.WeaponBone != null)
            {
                if (fx.BladeBaseAnchor == null)
                {
                    fx.BladeBaseAnchor = new GameObject("LeiHengBladeBase").transform; fx.BladeBaseAnchor.SetParent(lv.WeaponBone, false); fx.BladeBaseAnchor.localPosition = LhBladeBaseOffset;
                    fx.BladeTipAnchor = new GameObject("LeiHengBladeTip").transform; fx.BladeTipAnchor.SetParent(lv.WeaponBone, false); fx.BladeTipAnchor.localPosition = LhBladeTipOffset;
                }
                if (fx.BladeRibbon == null || !fx.BladeRibbon.IsAlive)
                    fx.BladeRibbon = VfxPlayer.CreateBladeRibbon(fx.BladeBaseAnchor, fx.BladeTipAnchor, "textures/ribbonblur1", 0.22f, 65f, 0.78f, 0f, 1f);
                if (fx.BladeRibbon != null)
                {
                    var le = LeiHengE.Of(unit); var lr = LeiHengR.Of(unit);
                    Ability dashAb = unit.Dash != null && (uint)unit.Dash.AbilityIndex < (uint)unit.Abilities.Count ? unit.Abilities[unit.Dash.AbilityIndex] : null;
                    bool emit = unit.AttackSwingRemaining > 0f || dashAb is LeiHengQ or LeiHengWEvade or LeiHengR or LeiHengCombo
                        || unit.Casting is LeiHengQRecast or LeiHengE || ((e.Clip == "skill_1_q2" || e.Clip == "skill_3") && e.ActionRemaining > 0f)
                        || (le != null && le.Stage != LeiHengEStage.None) || (lr != null && lr.Leaping) || comboActive;
                    var rAmmo = comboActive ? LeiHengAmmoKind.Savage : dashAb is LeiHengQ qd ? (fx.LastQAmmo != LeiHengAmmoKind.None ? fx.LastQAmmo : qd.ActiveDashAmmo)
                        : lr != null && lr.Leaping ? lr.LeapAmmo : le != null && le.Stage != LeiHengEStage.None ? (le.LastHitAmmo != LeiHengAmmoKind.None ? le.LastHitAmmo : loadedAmmo) : loadedAmmo;
                    fx.BladeRibbon.Color = rAmmo == LeiHengAmmoKind.Savage ? LhRibbonSavage : rAmmo == LeiHengAmmoKind.Tigermark ? LhRibbonTigermark : LhRibbonSteel;
                    Vector3 tipPos = fx.BladeTipAnchor.position;
                    bool jumped = fx.HasLastRibbonPos && (tipPos - fx.LastRibbonPos).sqrMagnitude > 1.44f;
                    fx.LastRibbonPos = tipPos; fx.HasLastRibbonPos = true;
                    if (jumped || (emit && !fx.BladeRibbon.Emitting)) fx.BladeRibbon.BreakStrip();
                    fx.BladeRibbon.TimeScale = wasWorldPaused ? 0f : clock; fx.BladeRibbon.Emitting = emit;
                }

                bool thrusterOn = ResolveLeiHengThrusterIgnition(e, unit, loadedAmmo, out var thrusterAmmo, out bool comboThrust, out bool hardCut);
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

                UpdateLeiHengThrusterRig(e, unit, lv, fx, thrusterOn, thrusterAmmo, comboThrust, hardCut, clock);
            }

            // 3. Eye_L & Eye_R glints + additive TrailRenderer streaks
            bool eyesOn = d?.ShinActive == true || LeiHengOverdriveModifier.Of(unit) != null || comboActive;
            if (fx.EyeL != null && fx.EyeR != null)
            {
                if (fx.EyeLGlintMr == null)
                {
                    fx.EyeLGlintMr = CreateLeiHengRigRenderer(fx.EyeL, "LeiHengEyeLGlint", lhQuadMesh, lhSpriteAddMat, Vector3.zero);
                    fx.EyeRGlintMr = CreateLeiHengRigRenderer(fx.EyeR, "LeiHengEyeRGlint", lhQuadMesh, lhSpriteAddMat, Vector3.zero);
                    var ew = LhCurve3(0.058f, 0.45f, 0.032f, 0f);
                    fx.EyeLTrail = CreateLeiHengTrail(fx.EyeL, "LeiHengEyeLTrail", Vector3.zero, 0.16f, 0.025f, ew, lhGradEyeTrail);
                    fx.EyeRTrail = CreateLeiHengTrail(fx.EyeR, "LeiHengEyeRTrail", Vector3.zero, 0.16f, 0.025f, ew, lhGradEyeTrail);
                }
                SetRigActive(fx.EyeLGlintMr, eyesOn); SetRigActive(fx.EyeRGlintMr, eyesOn);
                if (eyesOn)
                {
                    float gp = 0.88f + 0.18f * Mathf.Sin(fx.Phase * 10f); Vector3 fo = GetLeiHengForward(e, unit) * 0.024f;
                    fx.EyeLGlintMr.transform.SetPositionAndRotation(fx.EyeL.position + fo, camRot);
                    fx.EyeRGlintMr.transform.SetPositionAndRotation(fx.EyeR.position + fo, camRot);
                    fx.EyeLGlintMr.transform.localScale = fx.EyeRGlintMr.transform.localScale = new Vector3(0.17f * gp, 0.095f * gp, 1f);
                    ApplyLhSpriteMpb(fx.EyeLGlintMr, "Fx_T_Shape_Impact_02", new Color(4.8f, 3.8f, 1.8f, 1f), new Color(3.6f, 0.18f, 0.16f, 1f), 1.95f * gp);
                    fx.EyeRGlintMr.SetPropertyBlock(block);
                }
                Vector3 rp = e.Transform.position; bool eyeJumped = fx.HasLastEyePos && (rp - fx.LastEyePos).sqrMagnitude > 2.25f;
                fx.LastEyePos = rp; fx.HasLastEyePos = true;
                if (!eyesOn) { StopTrail(fx.EyeLTrail); StopTrail(fx.EyeRTrail); }
                else { if (eyeJumped) { fx.EyeLTrail.Clear(); fx.EyeRTrail.Clear(); } fx.EyeLTrail.emitting = fx.EyeRTrail.emitting = !wasWorldPaused; }
            }

            // 4. W Guard curved 180° golden-crimson directional shield arc
            bool guardOn = LeiHengW.Of(unit)?.StanceActive == true;
            if (guardOn || fx.GuardArcRoot != null)
            {
                if (fx.GuardArcRoot == null)
                {
                    fx.GuardArcMr = CreateLeiHengRigRenderer(e.Transform, "LeiHengGuardArc", lhSlash210Mesh, lhSlashAddMat, new Vector3(0f, 1.05f, 0.04f));
                    fx.GuardArcRoot = fx.GuardArcMr.gameObject; fx.GuardArcRoot.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
                }
                if (fx.GuardArcRoot.activeSelf != guardOn) fx.GuardArcRoot.SetActive(guardOn);
                if (guardOn)
                {
                    float gp = 1f + 0.045f * Mathf.Sin(fx.Phase * 11f);
                    fx.GuardArcRoot.transform.localScale = new Vector3(1.35f * gp, 1.25f, 1.35f * gp);
                    block.Clear();
                    block.SetTexture(LhShapeTexId, LoadLeiHengTex("Fx_T_Shape_Slash_16")); block.SetTexture(LhNoiseTexId, LoadLeiHengTex("fx_t_noise_18"));
                    block.SetTexture(LhDissolveTexId, LoadLeiHengTex("fx_t_noise_15_hw")); block.SetTexture(LhGlyphTexId, LoadLeiHengTex("Fx_T_Shape_BlacHand_Mao_Text"));
                    block.SetColor(LhCoreColorId, new Color(4.4f, 3.5f, 1.8f, 1f)); block.SetColor(LhMidColorId, new Color(3.4f, 0.85f, 0.15f, 1f));
                    block.SetColor(LhEdgeColorId, new Color(2.4f, 0.14f, 0.18f, 1f)); block.SetColor(LhDarkColorId, new Color(0.12f, 0.02f, 0.02f, 0.80f));
                    block.SetFloat(LhProgressId, 0.19f); block.SetFloat(LhPhaseId, fx.Phase * 1.6f); block.SetFloat(LhIntensityId, 1.25f + 0.22f * Mathf.Sin(fx.Phase * 9f)); block.SetFloat(LhGlyphIntensityId, 0.85f);
                    fx.GuardArcMr.SetPropertyBlock(block);
                }
            }

            // 5. F Overdrive crimson-amber chest/coat TrailRenderer
            bool odOn = LeiHengOverdriveModifier.Of(unit) != null;
            if (odOn || fx.OverdriveTrail != null)
            {
                if (fx.OverdriveTrail == null)
                    fx.OverdriveTrail = CreateLeiHengTrail(e.Transform, "LeiHengOverdriveTrail", new Vector3(0f, 1.15f, -0.08f), 0.34f, 0.08f, LhCurve3(0.46f, 0.42f, 0.24f, 0.02f), lhGradOverdriveTrail);
                Vector3 rp = e.Transform.position; bool odJumped = fx.HasLastOdTrailPos && (rp - fx.LastOdTrailPos).sqrMagnitude > 16f;
                fx.LastOdTrailPos = rp; fx.HasLastOdTrailPos = true;
                if (!odOn) StopTrail(fx.OverdriveTrail);
                else { if (odJumped) fx.OverdriveTrail.Clear(); fx.OverdriveTrail.emitting = !wasWorldPaused; }
            }
            fx.WasPaused = wasWorldPaused;
        }

        void StepLeiHengTargetStatusRigs(Quaternion camRot)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i]; var unit = e?.CurrentUnit;
                bool aliveVisible = unit != null && unit.IsAlive && !e.HiddenByFog && !e.HiddenInSky && !e.MeshHidden && e.Transform != null && e.Transform.gameObject.activeSelf;
                var burn = aliveVisible ? LeiHengBurnModifier.Of(unit) : null;
                int burnStacks = burn != null && burn.Stacks > 0 ? burn.Stacks : 0;
                bool hasPrey = aliveVisible && LeiHengPreyModifier.Of(unit) != null;

                if (burnStacks == 0 && !hasPrey)
                {
                    if (lhTargetFx.TryGetValue(i, out var oldRig))
                    {
                        if (oldRig.BurnVisible) { oldRig.BurnVisible = false; StopPs(oldRig.BurnPs); }
                        if (oldRig.PreyVisible) { oldRig.PreyVisible = false; SetRigActive(oldRig.PreyRingMr, false); SetRigActive(oldRig.PreyGlyphMr, false); }
                        if (oldRig.Root != null && oldRig.Root.activeSelf) oldRig.Root.SetActive(false);
                        oldRig.WasPaused = wasWorldPaused;
                    }
                    continue;
                }

                EnsureLeiHengFxMaterials();
                if (!lhTargetFx.TryGetValue(i, out var rig) || rig.Root == null) lhTargetFx[i] = rig = CreateLeiHengTargetRig(i, e.Transform);
                if (rig.Root.transform.parent != e.Transform) { rig.Root.transform.SetParent(e.Transform, false); rig.Root.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity); rig.Root.transform.localScale = Vector3.one; }
                if (!rig.Root.activeSelf) rig.Root.SetActive(true);

                float clock = ResolveUnitClock(i); rig.Phase += wasWorldPaused ? 0f : frameDt * clock;
                bool burnOn = burnStacks > 0;
                if (burnOn)
                {
                    int tier = burnStacks >= 12 ? 3 : burnStacks >= 6 ? 2 : 1;
                    if (tier != rig.LastBurnTier)
                    {
                        rig.LastBurnTier = tier;
                        var main = rig.BurnPs.main;
                        main.startSize = tier == 3 ? new ParticleSystem.MinMaxCurve(0.62f, 0.96f) : tier == 2 ? new ParticleSystem.MinMaxCurve(0.46f, 0.76f) : new ParticleSystem.MinMaxCurve(0.32f, 0.54f);
                        var col = rig.BurnPs.colorOverLifetime; col.color = tier == 3 ? lhGradBurnWhiteHeat : tier == 2 ? lhGradBurnMid : lhGradBurnLow;
                    }
                    var em = rig.BurnPs.emission; em.rateOverTime = burnStacks >= 12 ? 42f : Mathf.Lerp(10f, 34f, Mathf.Clamp01((burnStacks - 1f) / 10f));
                }
                SyncLeiHengPs(rig.BurnPs, burnOn, wasWorldPaused, rig.WasPaused, clock); rig.BurnVisible = burnOn;

                SetRigActive(rig.PreyRingMr, hasPrey); SetRigActive(rig.PreyGlyphMr, hasPrey); rig.PreyVisible = hasPrey;
                if (hasPrey)
                {
                    rig.PreyRingMr.transform.localRotation = Quaternion.Euler(0f, rig.Phase * 55f, 0f);
                    rig.PreyRingMr.transform.localScale = Vector3.one * (2.15f + 0.14f * Mathf.Sin(rig.Phase * 5.2f));
                    block.Clear();
                    block.SetTexture(LhNoiseTexId, LoadLeiHengTex("fx_t_noise_18")); block.SetTexture(LhDissolveTexId, LoadLeiHengTex("fx_t_noise_31_hw"));
                    block.SetColor(LhCoreColorId, new Color(4.4f, 2.3f, 1.2f, 1f)); block.SetColor(LhMidColorId, new Color(3.6f, 0.18f, 0.24f, 1f)); block.SetColor(LhOuterColorId, new Color(2.1f, 0.04f, 0.15f, 1f));
                    block.SetVector(LhRingParamsId, new Vector4(0.76f, 0.075f, 0.22f, 0.06f)); block.SetVector(LhNoiseParamsId, new Vector4(1.4f, 1.8f, 1.1f, -1.2f));
                    block.SetFloat(LhWarpStrengthId, 0.06f); block.SetFloat(LhPhaseId, rig.Phase * 1.3f); block.SetFloat(LhIntensityId, 1.55f + 0.25f * Mathf.Sin(rig.Phase * 6.0f)); block.SetFloat(LhDissolveAmountId, 0f);
                    rig.PreyRingMr.SetPropertyBlock(block);

                    float ang = rig.Phase * 1.9f;
                    rig.PreyGlyphMr.transform.localPosition = new Vector3(Mathf.Cos(ang) * 0.85f, 1.45f + 0.12f * Mathf.Sin(rig.Phase * 3.4f), Mathf.Sin(ang) * 0.85f);
                    rig.PreyGlyphMr.transform.rotation = camRot; rig.PreyGlyphMr.transform.localScale = new Vector3(0.76f, 0.50f, 1f);
                    ApplyLhSpriteMpb(rig.PreyGlyphMr, "Fx_T_Shape_BlacHand_Mao_Text", new Color(4.6f, 3.2f, 1.4f, 1f), new Color(3.4f, 0.14f, 0.22f, 1f), 1.55f + 0.35f * Mathf.Sin(rig.Phase * 6.5f));
                }
                rig.WasPaused = wasWorldPaused;
            }
            if (lhTargetFx.Count == 0) return;
            lhStaleTargetIds.Clear();
            foreach (var kv in lhTargetFx) if (kv.Key >= entries.Count || kv.Value == null || kv.Value.Root == null) lhStaleTargetIds.Add(kv.Key);
            for (int k = 0; k < lhStaleTargetIds.Count; k++) { int id = lhStaleTargetIds[k]; if (lhTargetFx[id]?.Root != null) Destroy(lhTargetFx[id].Root); lhTargetFx.Remove(id); }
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
            var tr = go.AddComponent<TrailRenderer>(); tr.time = time; tr.minVertexDistance = minDist; tr.numCapVertices = 2; tr.numCornerVertices = 2;
            tr.alignment = LineAlignment.View; tr.textureMode = LineTextureMode.Stretch; ConfigureRigRend(tr, lhEyeTrailMat); tr.widthCurve = width; tr.colorGradient = grad; tr.emitting = false; return tr;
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

        static LeiHengTargetFxRig CreateLeiHengTargetRig(int unitId, Transform targetRoot)
        {
            var root = new GameObject($"LeiHengTargetFx_{unitId}"); root.transform.SetParent(targetRoot, false);
            var burnPs = CreateLeiHengPs(root.transform, "BurnFlames", new Vector3(0f, 0.55f, 0f), Quaternion.Euler(-90f, 0f, 0f), lhBladeFlamePsMat, false, 0.40f, 0.68f, 1.05f, 1.85f, 0.35f, 0.60f, 14f, 64, ParticleSystemShapeType.ConeVolume, new Vector3(8f, 0.42f, 0.65f), lhGradBurnLow, LhCurve3(0.48f, 0.30f, 1.12f, 0.18f), 0f, 0.28f, 2.0f, 1.2f, 0f);
            var preyRing = CreateLeiHengRigRenderer(root.transform, "PreyRing", lhGroundQuadMesh, lhRingAddMat, new Vector3(0f, 0.07f, 0f));
            var preyGlyph = CreateLeiHengRigRenderer(root.transform, "PreyGlyph", lhQuadMesh, lhSpriteAddMat, new Vector3(0.85f, 1.45f, 0f));
            preyRing.gameObject.SetActive(false); preyGlyph.gameObject.SetActive(false);
            return new LeiHengTargetFxRig { Root = root, BurnPs = burnPs, PreyRingMr = preyRing, PreyGlyphMr = preyGlyph };
        }
    }
}
