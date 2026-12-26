using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const float BillyFpEyeHeight = BillyCombo.FirstPersonEyeHeight * WorldScale.MetersPerUnit;
        const float BillyFpTargetFov = 62f;
        const float BillyFreeFpTargetFov = 74f;
        const float BillyFreeFpMinPitch = -65f;
        const float BillyFreeFpMaxPitch = 75f;
        const float BillyLenCatFpEyeHeight = 0.72f;
        const float BillyLenCatFpTargetFov = 78f;
        const float BillyLenCatFpMinPitch = -45f;
        const float BillyLenCatFpMaxPitch = 65f;
        const int BillyFpRangeRingSegments = 96;
        const float BillyFpGunFov = 50f;
        const float BillyFpGunScale = 0.96f;
        static readonly Vector3 BillyFpGunRestPos = new Vector3(0f, -0.172f, 0.415f);
        static readonly Vector3 BillyFreeFpGunRestPos = new Vector3(0.135f, -0.118f, 0.375f);
        static readonly Vector3 BillyCylinderPivot = new Vector3(0f, 0.0569f, 0.0283f);
        static readonly Vector3 BillyHammerPivot = new Vector3(0f, 0.0410f, 0.0917f);
        static readonly Vector3 BillyTriggerPivot = new Vector3(0f, 0.0020f, 0.0680f);
        static readonly Matrix4x4 BillyGunCamViewMatrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(1f, 1f, -1f));
        static readonly Quaternion BillyGunBaseRot = Quaternion.Euler(0f, 180f, 0f);

        sealed class BillyGunMeshCache
        {
            public Mesh Gun;
            public Mesh Cylinder;
            public Mesh CylinderOpener;
            public Mesh Hammer;
            public Mesh Trigger;
            public Texture BaseTex;
            public bool Attempted;
        }

        sealed class BillyComboViewState
        {
            public BillyComboStage PrevStage;
            public int SeenShotsFired;
            public float RecoilKick;
            public float RecoilKickVel;
            public float RecoilYawKick;
            public float RecoilRollKick;
            public float ShotFlash;
            public float MuzzleGlow;
            public float HitmarkerAlpha;
            public bool HitmarkerHeadshot;
            public float HeadshotBannerAlpha;
            public float CylinderAngleDeg;
            public float CylinderTargetDeg;
            public float HammerAngleDeg;
            public float TriggerPull;
            public float SwayX;
            public float SwayY;
            public float Phase;
            public float ExitFade;
            public bool WasOwnActive;
            public float FreeFpBlend;
            public float ReloadAnim;
            public float WalkBobPhase;
            public float WalkBobAmp;
            public Vector3 PrevOwnWorldPos;
            public bool HasPrevOwnPos;
            public bool PrevAirborne;
            public float JumpVelMps;
            public float LandingDip;
            public float SmoothedRangeRadiusM;
            public bool WasControllingCat;

            public void Reset()
            {
                PrevStage = BillyComboStage.None;
                SeenShotsFired = 0;
                RecoilKick = RecoilKickVel = RecoilYawKick = RecoilRollKick = 0f;
                ShotFlash = MuzzleGlow = HitmarkerAlpha = HeadshotBannerAlpha = 0f;
                HitmarkerHeadshot = false;
                CylinderAngleDeg = CylinderTargetDeg = 0f;
                HammerAngleDeg = 0f;
                TriggerPull = 0f;
                SwayX = SwayY = 0f;
                ExitFade = 0f;
                WasOwnActive = false;
                FreeFpBlend = 0f;
                ReloadAnim = 0f;
                WalkBobPhase = 0f;
                WalkBobAmp = 0f;
                HasPrevOwnPos = false;
                PrevAirborne = false;
                JumpVelMps = 0f;
                LandingDip = 0f;
                SmoothedRangeRadiusM = 0f;
                WasControllingCat = false;
            }

            public void ResetJump()
            {
                PrevAirborne = false;
                JumpVelMps = 0f;
                LandingDip = 0f;
            }
        }

        static BillyGunMeshCache billyGunCache;
        readonly BillyComboViewState billyComboState = new BillyComboViewState();
        readonly List<Renderer> billyNoirEnemies = new List<Renderer>(32);
        readonly List<HoverOutlineRenderFeature.NoirGunPart> billyNoirGunParts = new List<HoverOutlineRenderFeature.NoirGunPart>(12);
        FollowCamera cachedFollowCam;
        GameObject billyFpRangeRoot;
        LineRenderer billyFpRangeLine;
        Material billyFpRangeMat;

        void DisposeBillyFpRangeRing()
        {
            if (billyFpRangeRoot != null)
            {
                if (Application.isPlaying) Destroy(billyFpRangeRoot);
                else DestroyImmediate(billyFpRangeRoot);
                billyFpRangeRoot = null;
                billyFpRangeLine = null;
            }
            if (billyFpRangeMat != null)
            {
                if (Application.isPlaying) Destroy(billyFpRangeMat);
                else DestroyImmediate(billyFpRangeMat);
                billyFpRangeMat = null;
            }
        }

        void UpdateBillyFpRangeRing(Unit unit, float freeBlend, float dt)
        {
            if (unit == null || !unit.IsAlive || freeBlend <= 0.05f || (uint)unit.Id >= (uint)entries.Count)
            {
                HideBillyFpRangeRing();
                return;
            }
            var ownEntry = entries[unit.Id];
            if (ownEntry == null || ownEntry.Transform == null)
            {
                HideBillyFpRangeRing();
                return;
            }

            float targetRangeU = BillyQ.Of(unit)?.EffectiveRange(unit) ?? 1000f;
            float targetRadiusM = targetRangeU * WorldScale.MetersPerUnit;
            var st = billyComboState;
            if (st.SmoothedRangeRadiusM <= 0.1f)
                st.SmoothedRangeRadiusM = targetRadiusM;
            else
                st.SmoothedRangeRadiusM = Mathf.Lerp(st.SmoothedRangeRadiusM, targetRadiusM, 1f - Mathf.Exp(-14f * dt));

            if (billyFpRangeRoot == null)
            {
                billyFpRangeRoot = new GameObject("BillyFpRangeRing");
                EnsureBillyFpRangeMat();
                billyFpRangeLine = CreateBeaconLine(billyFpRangeRoot.transform, "RangeCircle", billyFpRangeMat, 0.075f, loop: true);
            }
            if (!billyFpRangeRoot.activeSelf) billyFpRangeRoot.SetActive(true);

            bool boosted = BillySkedaddleBuffModifier.Of(unit) != null;
            var col = boosted
                ? new Color(0.54f, 0.90f, 1.00f, 0.56f * freeBlend)
                : new Color(1.00f, 0.80f, 0.34f, 0.44f * freeBlend);
            UpdateBeaconRing(billyFpRangeLine, ownEntry.Transform.position, st.SmoothedRangeRadiusM,
                BillyFpRangeRingSegments, 1f, 0.08f, col);
        }

        void HideBillyFpRangeRing()
        {
            if (billyFpRangeRoot != null && billyFpRangeRoot.activeSelf)
                billyFpRangeRoot.SetActive(false);
            billyComboState.SmoothedRangeRadiusM = 0f;
        }

        static void DisposeBillyComboAssets()
        {
            DisposeBillyKnifeAssets();
            if (billyGunCache == null) return;
            DestroyBakedMesh(ref billyGunCache.Gun);
            DestroyBakedMesh(ref billyGunCache.Cylinder);
            DestroyBakedMesh(ref billyGunCache.CylinderOpener);
            DestroyBakedMesh(ref billyGunCache.Hammer);
            DestroyBakedMesh(ref billyGunCache.Trigger);
            billyGunCache = null;
        }

        static void DestroyBakedMesh(ref Mesh mesh) => ViewRuntimeUtils.DestroySafe(ref mesh);

        Material EnsureBillyFpRangeMat()
        {
            if (billyFpRangeMat != null) return billyFpRangeMat;
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;
            billyFpRangeMat = new Material(shader) { name = "BillyFpRangeRingMat" };
            VfxPlayer.EnqueueMaterialWarmup(billyFpRangeMat);
            return billyFpRangeMat;
        }

        internal void PrewarmBillyGunMeshes()
        {
            if (billyModel != null) EnsureBillyGunMeshes();
            EnsureBillyFpRangeMat();
        }

        BillyGunMeshCache EnsureBillyGunMeshes()
        {
            if (billyGunCache != null && billyGunCache.Attempted)
                return billyGunCache;

            billyGunCache = new BillyGunMeshCache { Attempted = true };
            var prefab = billyModel;
            if (prefab == null) return billyGunCache;

            var inst = Instantiate(prefab);
            inst.hideFlags = HideFlags.HideAndDontSave;
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            inst.transform.localScale = Vector3.one;

            var smrs = inst.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                var smr = smrs[i];
                if (smr == null) continue;
                switch (smr.name)
                {
                    case "gun":
                        billyGunCache.Gun = BakeGunPartToCanonicalSpace(smr);
                        if (billyGunCache.BaseTex == null && smr.sharedMaterial != null)
                            billyGunCache.BaseTex = smr.sharedMaterial.GetTexture("_BaseMap");
                        break;
                    case "cylinder":
                        billyGunCache.Cylinder = BakeGunPartToCanonicalSpace(smr);
                        break;
                    case "cylinder_opener":
                        billyGunCache.CylinderOpener = BakeGunPartToCanonicalSpace(smr);
                        break;
                    case "hammer":
                        billyGunCache.Hammer = BakeGunPartToCanonicalSpace(smr);
                        break;
                    case "trigger":
                        billyGunCache.Trigger = BakeGunPartToCanonicalSpace(smr);
                        break;
                }
            }

            if (Application.isPlaying) Destroy(inst);
            else DestroyImmediate(inst);
            return billyGunCache;
        }

        const float BillyGunBakeNormScale = 0.32f / 0.256f;

        static Mesh BakeGunPartToCanonicalSpace(SkinnedMeshRenderer smr)
        {
            var raw = new Mesh { name = "BillyFp_" + smr.name };
            smr.BakeMesh(raw, true);
            var m = smr.transform.localToWorldMatrix;
            var nMat = m.inverse.transpose;
            var verts = raw.vertices;
            var norms = raw.normals;
            for (int i = 0; i < verts.Length; i++)
                verts[i] = m.MultiplyPoint3x4(verts[i]) * BillyGunBakeNormScale;
            if (norms != null && norms.Length == verts.Length)
            {
                for (int i = 0; i < norms.Length; i++)
                {
                    var n = nMat.MultiplyVector(norms[i]);
                    norms[i] = n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up;
                }
                raw.normals = norms;
            }
            raw.vertices = verts;
            raw.RecalculateBounds();
            return raw;
        }

        bool IsOwnBillyPermanentFirstPerson(Unit unit, Simulation world = null)
        {
            if (unit == null || !unit.IsAlive || !BillyTalents.HasFirstPerson(unit)) return false;
            var w = world ?? ActiveWorld;
            if (w != null && w.Rounds.Duel.IsTriadArena) return false;
            if (w != null && w.IsBenchedInDuel(unit) && playerInput != null && playerInput.ControllingMaster)
                return false;
            bool masterBlocks = playerInput != null
                && (playerInput.CanCommandInspected || playerInput.ControllingCompanion || (playerInput.ControllingMaster && !GameSettings.Current.FirstPersonMaster));
            return !masterBlocks;
        }

        bool IsBillyComboFirstPersonBlockedByMaster(Unit unit) =>
            playerInput != null
            && (playerInput.CanCommandInspected
                || playerInput.ControllingCompanion
                || (playerInput.ControllingMaster && (!GameSettings.Current.FirstPersonMaster || !BillyTalents.HasFirstPerson(unit))));

        bool TryGetOwnFirstPersonMasterCat(Simulation world, Unit ownHero, out Unit lenCat, out Entry catEntry)
        {
            lenCat = null;
            catEntry = null;
            if (world == null || world.Rounds.Duel.IsTriadArena || ownHero == null || playerInput == null
                || !playerInput.ControllingMaster || playerInput.CanCommandInspected
                || !GameSettings.Current.FirstPersonMaster)
                return false;
            var master = world.GetMaster(ownHero);
            if (master == null || master.MasterState != MasterState.Active || !master.MasterIsLenCat)
                return false;
            if ((uint)master.Id >= (uint)entries.Count || entries[master.Id]?.Transform == null)
                return false;
            lenCat = master;
            catEntry = entries[master.Id];
            return true;
        }

        void ApplyLenCatFirstPersonCamera(Unit lenCat, Entry catEntry, float dt, bool stepBob)
        {
            var st = billyComboState;
            if (!st.WasControllingCat)
            {
                st.WasControllingCat = true;
                st.HasPrevOwnPos = false;
                st.WalkBobAmp = 0f;
                st.ResetJump();
            }
            st.FreeFpBlend = 1f;

            Vector3 catPos = catEntry.Transform.position;
            if (stepBob)
            {
                if (st.HasPrevOwnPos && dt > 1e-4f)
                {
                    Vector3 d = catPos - st.PrevOwnWorldPos;
                    d.y = 0f;
                    float speedMps = d.magnitude / dt;
                    float targetAmp = Mathf.Clamp01(speedMps / 4.2f);
                    st.WalkBobAmp = Mathf.MoveTowards(st.WalkBobAmp, targetAmp, dt * 6.5f);
                    if (st.WalkBobAmp > 0.02f)
                        st.WalkBobPhase += dt * (7.5f + speedMps * 0.65f);
                }
                else
                {
                    st.WalkBobAmp = 0f;
                }
                st.PrevOwnWorldPos = catPos;
                st.HasPrevOwnPos = true;
            }

            var aimFwd = catEntry.Transform.forward;
            aimFwd.y = 0f;
            if (aimFwd.sqrMagnitude < 1e-5f) aimFwd = Vector3.forward;
            else aimFwd.Normalize();

            ActiveFirstPersonCamera = new FirstPersonCameraState
            {
                Active = true,
                IsFreeMode = true,
                EyePosition = catPos + Vector3.up * BillyLenCatFpEyeHeight,
                InitialForward = aimFwd,
                Blend = 1f,
                TargetFov = BillyLenCatFpTargetFov,
                MinPitch = BillyLenCatFpMinPitch,
                MaxPitch = BillyLenCatFpMaxPitch,
                AimReady = true,
            };
            FirstPersonHiddenUnitId = lenCat.Id;
        }

        internal void TriggerBillyFpRecoil(Unit unit, float strength, bool spinCylinder, bool spawnMuzzleFlash = true)
        {
            if (unit == null || !IsOwnBillyPermanentFirstPerson(unit) || BillyCombo.Of(unit)?.Active == true) return;
            var st = billyComboState;
            st.RecoilKick = Mathf.Max(st.RecoilKick, strength);
            st.RecoilYawKick = Random.Range(-0.45f, 0.45f) * strength;
            st.RecoilRollKick = (Random.value < 0.5f ? -1f : 1f) * 0.65f * strength;
            st.MuzzleGlow = 1.0f;
            st.HammerAngleDeg = 0f;
            st.TriggerPull = 1f;
            if (spinCylinder) st.CylinderTargetDeg += 60f;
            TriggerRevolverHandsShoot(unit, altFire: strength >= 0.95f || !spinCylinder);
            FollowCamera.Shake(3.2f * strength, 0.10f);

            if (spawnMuzzleFlash)
            {
                var cam = Camera.main;
                if (cam != null)
                {
                    Vector3 fwd = cachedFollowCam != null && cachedFollowCam.IsFirstPersonActive
                        ? cachedFollowCam.FirstPersonForward
                        : cam.transform.forward;
                    Vector3 right = cam.transform.right;
                    Vector3 up = cam.transform.up;
                    Vector3 origin = cam.transform.position + fwd * 0.62f + right * 0.13f - up * 0.06f;
                    var rot = Quaternion.LookRotation(fwd);
                    var flash = SpawnTimed(AbilityVisual.BillyGunflashDFx, unit, -1, null, 0.25f, origin, rot);
                    if (flash != null)
                    {
                        flash.SetControlPoint(0, origin, rot);
                        flash.SetControlPoint(3, origin, rot);
                    }
                }
            }
        }

        internal void TriggerBillyFpReload(Unit unit)
        {
            if (unit == null || !IsOwnBillyPermanentFirstPerson(unit) || BillyCombo.Of(unit)?.Active == true) return;
            billyComboState.ReloadAnim = 1f;
            billyComboState.CylinderTargetDeg += 360f;
            TriggerRevolverHandsReload(unit);
        }

        internal void TriggerBillyFpHitmarker(Unit unit, bool headshot = false, bool showHeadshotBanner = true)
        {
            if (unit == null || !IsOwnBillyPermanentFirstPerson(unit) || BillyCombo.Of(unit)?.Active == true) return;
            var st = billyComboState;
            st.HitmarkerAlpha = headshot ? 1.0f : 0.92f;
            st.HitmarkerHeadshot = headshot;
            if (headshot)
            {
                if (showHeadshotBanner)
                    st.HeadshotBannerAlpha = 0.88f;
                FollowCamera.Shake(5.0f, 0.14f);
            }
        }

        bool ShowBillyCombo(Entry e, BillyLoadoutView bv, Simulation world, Unit unit, bool hidden, bool ownHeroUnit)
        {
            var gc = BillyCombo.Of(unit);
            if (gc == null || !unit.IsAlive || !gc.Active)
            {
                if (ownHeroUnit && billyComboState.WasOwnActive)
                    billyComboState.WasOwnActive = false;

                if (ownHeroUnit && IsOwnBillyPermanentFirstPerson(unit, world))
                {
                    var st = billyComboState;
                    float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                    if (TryGetOwnFirstPersonMasterCat(world, unit, out var lenCat, out var catEntry))
                    {
                        ApplyLenCatFirstPersonCamera(lenCat, catEntry, dt, stepBob: false);
                    }
                    else
                    {
                        if (st.WasControllingCat)
                        {
                            st.WasControllingCat = false;
                            st.HasPrevOwnPos = false;
                            st.WalkBobAmp = 0f;
                            st.ResetJump();
                        }
                        st.FreeFpBlend = Mathf.MoveTowards(st.FreeFpBlend, 1f, dt * 4.5f);

                        Vector3 worldPos = e.Transform.position;
                        var bd = BillyD.Of(unit);
                        float curJumpVelMps = bd != null ? bd.JumpVelocity * WorldScale.MetersPerUnit : 0f;
                        bool airborne = bd != null && bd.IsAirborne;
                        if (st.HasPrevOwnPos && dt > 1e-4f)
                        {
                            Vector3 d = worldPos - st.PrevOwnWorldPos;
                            d.y = 0f;
                            float speedMps = d.magnitude / dt;
                            float targetAmp = airborne ? 0f : Mathf.Clamp01(speedMps / 4.2f);
                            st.WalkBobAmp = Mathf.MoveTowards(st.WalkBobAmp, targetAmp, dt * 6.5f);
                            if (st.WalkBobAmp > 0.02f)
                                st.WalkBobPhase += dt * (7.5f + speedMps * 0.65f);
                        }
                        else
                        {
                            st.WalkBobAmp = 0f;
                        }
                        st.PrevOwnWorldPos = worldPos;
                        st.HasPrevOwnPos = true;

                        // Subtle camera/viewmodel landing dip driven by Core's network-synced jump arc (both ground and prop landings).
                        if (dt > 0f && !VfxPlayer.Paused)
                        {
                            if (st.PrevAirborne && !airborne)
                                st.LandingDip = Mathf.Max(st.LandingDip, 0.075f);
                            if (st.LandingDip > 0f)
                                st.LandingDip = Mathf.MoveTowards(st.LandingDip, 0f, (0.36f + st.LandingDip * 4.5f) * dt);
                        }
                        st.PrevAirborne = airborne;
                        st.JumpVelMps = curJumpVelMps;

                        var aimFwd = e.Transform.forward;
                        aimFwd.y = 0f;
                        if (aimFwd.sqrMagnitude < 1e-5f) aimFwd = Vector3.forward;
                        else aimFwd.Normalize();

                        Vector3 eyePos = worldPos + Vector3.up * (BillyFpEyeHeight - st.LandingDip);
                        ActiveFirstPersonCamera = new FirstPersonCameraState
                        {
                            Active = true,
                            IsFreeMode = true,
                            EyePosition = eyePos,
                            InitialForward = aimFwd,
                            Blend = st.FreeFpBlend,
                            TargetFov = BillyFreeFpTargetFov,
                            MinPitch = BillyFreeFpMinPitch,
                            MaxPitch = BillyFreeFpMaxPitch,
                            AimReady = true,
                            RecoilPitch = st.RecoilKick * 2.5f,
                            RecoilYaw = st.RecoilYawKick * 0.9f,
                            RecoilRoll = st.RecoilRollKick * 1.3f,
                        };
                        if (st.FreeFpBlend > 0.35f)
                            FirstPersonHiddenUnitId = unit.Id;
                    }
                }
                else if (ownHeroUnit)
                {
                    billyComboState.FreeFpBlend = 0f;
                    billyComboState.HasPrevOwnPos = false;
                    billyComboState.WasControllingCat = false;
                    billyComboState.ResetJump();
                    billyKnifeState.Reset();
                    DeactivateAllBillyViewmodelRigs();
                }
                return false;
            }

            if (ownHeroUnit)
            {
                billyComboState.WasControllingCat = false;
                billyComboState.ResetJump();
                billyKnifeState.Reset();
                DeactivateAllBillyViewmodelRigs();
            }

            if (gc.Stage == BillyComboStage.Leap)
            {
                if (e.Animation != null && e.Animation["skedaddle"] != null)
                    Play(e, "skedaddle", 1.25f * unit.TimeScale, unit.TimeScale);
            }
            else
            {
                if (e.Animation != null && e.Animation["combo_hold"] != null)
                    Play(e, "combo_hold", unit.TimeScale, unit.TimeScale);
            }

            if (ownHeroUnit)
            {
                billyComboState.WasOwnActive = true;
                bool stayInFp = BillyTalents.HasFirstPerson(unit);
                if (!IsBillyComboFirstPersonBlockedByMaster(unit))
                {
                    float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                    if (stayInFp)
                        billyComboState.FreeFpBlend = Mathf.MoveTowards(billyComboState.FreeFpBlend, 1f, dt * 4.5f);
                    float noirBlend = gc.FirstPersonBlend;
                    float camBlend = stayInFp ? Mathf.Max(billyComboState.FreeFpBlend, noirBlend) : noirBlend;
                    float noirSmooth = Mathf.SmoothStep(0f, 1f, noirBlend);
                    float targetFov = stayInFp ? Mathf.Lerp(BillyFreeFpTargetFov, BillyFpTargetFov, noirSmooth) : BillyFpTargetFov;
                    float minPitch = stayInFp ? Mathf.Lerp(BillyFreeFpMinPitch, -32f, noirSmooth) : -32f;
                    float maxPitch = stayInFp ? Mathf.Lerp(BillyFreeFpMaxPitch, 32f, noirSmooth) : 32f;

                    var aimFwd = new Vector3(gc.AimDir.X, 0f, gc.AimDir.Y);
                    if (aimFwd.sqrMagnitude < 1e-5f) aimFwd = e.Transform.forward;
                    else aimFwd.Normalize();

                    Vector3 eyePos = e.Transform.position + Vector3.up * BillyFpEyeHeight;
                    float recoilPitch = billyComboState.RecoilKick * 4.2f;
                    float recoilYaw = billyComboState.RecoilYawKick * 1.4f;
                    float recoilRoll = billyComboState.RecoilRollKick * 2.2f;

                    ActiveFirstPersonCamera = new FirstPersonCameraState
                    {
                        Active = true,
                        IsFreeMode = false,
                        EyePosition = eyePos,
                        InitialForward = aimFwd,
                        Blend = camBlend,
                        TargetFov = targetFov,
                        MinPitch = minPitch,
                        MaxPitch = maxPitch,
                        AimReady = gc.Stage == BillyComboStage.Aiming,
                        RecoilPitch = recoilPitch,
                        RecoilYaw = recoilYaw,
                        RecoilRoll = recoilRoll,
                    };
                    if (camBlend > 0.35f)
                        FirstPersonHiddenUnitId = unit.Id;
                }
            }

            return true;
        }

        void HandleBillyComboCue(BillyLoadoutView bv, Entry e, Unit unit, BillyCombo gc, in SimEvent ev, bool own, bool hidden)
        {
            BillyCombo.DecodeCue(ev.SecondaryId, out int kind, out int extra);
            var worldPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
            bool posVisible = ev.Position != default ? IsPointVisible(ev.Position) : !hidden;

            switch (kind)
            {
                case BillyCombo.CueLeapReload:
                    if (!hidden)
                    {
                        PlaySound(e, "Billy/billy_reload", 1.0f);
                        PlayBillyVoice(e, "Billy/billy_np_kuraina", 0.92f);
                    }
                    if (own)
                    {
                        billyComboState.SeenShotsFired = 0;
                        billyComboState.CylinderAngleDeg = 0f;
                        billyComboState.CylinderTargetDeg = 0f;
                        billyComboState.HammerAngleDeg = 0f;
                        billyComboState.RecoilKick = 0f;
                        billyComboState.ShotFlash = 0.25f;
                        FollowCamera.Shake(3.5f, 0.14f);
                    }
                    break;

                case BillyCombo.CueAimEnter:
                    if (!hidden) PlaySound(e, "Billy/billy_combo_cock", 0.95f);
                    break;

                case BillyCombo.CueShot:
                case BillyCombo.CueFinalShot:
                {
                    bool isFinal = kind == BillyCombo.CueFinalShot;
                    if (own)
                    {
                        billyComboState.RecoilKick = isFinal ? 1.55f : 1.05f;
                        billyComboState.RecoilYawKick = Random.Range(-0.55f, 0.55f) * (isFinal ? 1.4f : 1.0f);
                        billyComboState.RecoilRollKick = (Random.value < 0.5f ? -1f : 1f) * (isFinal ? 1.3f : 0.85f);
                        billyComboState.ShotFlash = isFinal ? 1.0f : 0.62f;
                        billyComboState.MuzzleGlow = 1.0f;
                        billyComboState.HammerAngleDeg = 0f;
                        billyComboState.TriggerPull = 1f;
                        billyComboState.CylinderTargetDeg += 60f;
                        FollowCamera.Shake(isFinal ? 9.5f : 5.5f, isFinal ? 0.24f : 0.14f);
                        SpawnBillyFpShotTracer(unit, gc, isFinal);
                    }
                    if (!hidden || own)
                    {
                        if (isFinal)
                        {
                            PlaySound(e, "Billy/billy_highnoon_fire", 1.0f);
                            PlayBillyVoice(e, "Billy/billy_np_fire", 1.0f);
                        }
                        else
                        {
                            PlaySound(e, "Billy/billy_combo_fire", 0.92f);
                            PlaySound(e, RandomBillyShotSound(), 0.72f);
                        }
                        if (!own)
                        {
                            var aim3 = new Vector3(gc.AimDir.X, 0f, gc.AimDir.Y);
                            SpawnBillyMuzzle(bv, e, unit, aim3, casingCount: 1, flashPath: AbilityVisual.BillyGunflashTFx);
                            SpawnBillyShotRing(e, unit, aim3);
                            if (e.Animation != null && e.Animation["attack"] != null)
                                PlayFromStart(e, "attack", 1.35f * unit.TimeScale, unit.TimeScale);
                        }
                    }
                    break;
                }

                case BillyCombo.CueHit:
                case BillyCombo.CueFinalHit:
                case BillyCombo.CueHeadshotHit:
                case BillyCombo.CueFinalHeadshotHit:
                {
                    bool isFinal = kind == BillyCombo.CueFinalHit || kind == BillyCombo.CueFinalHeadshotHit;
                    bool isHeadshot = kind == BillyCombo.CueHeadshotHit || kind == BillyCombo.CueFinalHeadshotHit;
                    var hitPos = isHeadshot
                        ? ResolveTargetHeadWorld(extra, worldPos + Vector3.up * 1.75f)
                        : ResolveTargetHitWorld(extra, worldPos + Vector3.up * BillyChestHeight);
                    if (posVisible || own)
                    {
                        SpawnBillyImpact(unit, hitPos, e.Transform.position, AbilityVisual.BillyBloodLFx, empowered: isFinal || isHeadshot);
                        if (isHeadshot)
                        {
                            SpawnTimed(AbilityVisual.BillyHitsparksFx, unit, -1, null, 0.75f, hitPos, Quaternion.identity);
                            AddCallout(extra, hitPos + Vector3.up * 0.35f, CombatCalloutKind.Headshot);
                        }
                        if (isFinal)
                            SpawnTimed(AbilityVisual.BillyComboBlastFx, unit, -1, null, 1.8f, hitPos, Quaternion.identity);
                    }
                    if (own)
                    {
                        billyComboState.HitmarkerAlpha = 1.0f;
                        billyComboState.HitmarkerHeadshot = isHeadshot;
                        if (isHeadshot)
                        {
                            billyComboState.HeadshotBannerAlpha = 1.0f;
                            billyComboState.ShotFlash = Mathf.Max(billyComboState.ShotFlash, isFinal ? 0.85f : 0.48f);
                            PlaySound(e, "Billy/billy_impact", 1.0f);
                            PlaySound(e, "Billy/billy_ricochet", 0.95f);
                            FollowCamera.Shake(isFinal ? 9.5f : 6.0f, isFinal ? 0.24f : 0.16f);
                        }
                        else
                        {
                            PlaySound(e, "Billy/billy_impact", isFinal ? 1.0f : 0.85f);
                            FollowCamera.Shake(isFinal ? 7.0f : 3.5f, isFinal ? 0.20f : 0.10f);
                        }
                    }
                    break;
                }

                case BillyCombo.CueEnd:
                    if (own) billyComboState.ExitFade = 0.22f;
                    break;
            }
        }

        Vector3 ResolveTargetHeadWorld(int targetId, Vector3 fallback)
        {
            if ((uint)targetId >= (uint)entries.Count) return fallback;
            var te = entries[targetId];
            if (te == null || te.Transform == null) return fallback;
            var u = te.CurrentUnit;
            var headBone = ResolveHeadBone(te.Transform, u?.Loadout);
            if (headBone != null) return headBone.position + Vector3.up * 0.06f;
            float headMeters = Loadouts.HeadHeight(u?.Loadout) * WorldScale.MetersPerUnit;
            return te.Transform.position + Vector3.up * headMeters;
        }

        void SpawnBillyFpShotTracer(Unit unit, BillyCombo gc, bool isFinal)
        {
            var cam = Camera.main;
            if (cam == null || unit == null) return;
            Vector3 fwd = cachedFollowCam != null && cachedFollowCam.IsFirstPersonActive
                ? cachedFollowCam.FirstPersonForward
                : cam.transform.forward;
            Vector3 origin = cam.transform.position + fwd * 0.58f - cam.transform.up * 0.045f;
            float rangeM = (gc != null ? gc.ShotRange : 25000f) * WorldScale.MetersPerUnit;
            Vector3 endPos = origin + fwd * Mathf.Min(rangeM, 250f);
            SpawnBillyTracer(unit, origin, endPos, empowered: true, showBulletModel: false);
            var rot = Quaternion.LookRotation(fwd);
            var flash = SpawnTimed(isFinal ? AbilityVisual.BillyGunflashTFx : AbilityVisual.BillyGunflashDFx,
                unit, -1, null, 0.35f, origin, rot);
            if (flash != null)
            {
                flash.SetControlPoint(0, origin, rot);
                flash.SetControlPoint(3, origin, rot);
            }
        }

        void CommitBillyNoirAimFrame(Simulation world, Unit ownUnit, bool worldPaused)
        {
            float dt = worldPaused ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            var st = billyComboState;
            st.Phase += dt;

            // Decay punch/flash timers smoothly every frame.
            if (dt > 0f)
            {
                st.RecoilKick = Mathf.MoveTowards(st.RecoilKick, 0f, (3.2f + st.RecoilKick * 5.2f) * dt);
                st.RecoilYawKick = Mathf.MoveTowards(st.RecoilYawKick, 0f, 4.5f * dt);
                st.RecoilRollKick = Mathf.MoveTowards(st.RecoilRollKick, 0f, 5.0f * dt);
                st.ShotFlash = Mathf.MoveTowards(st.ShotFlash, 0f, 4.2f * dt);
                st.MuzzleGlow = Mathf.MoveTowards(st.MuzzleGlow, 0f, 7.0f * dt);
                st.HitmarkerAlpha = Mathf.MoveTowards(st.HitmarkerAlpha, 0f, (st.HitmarkerHeadshot ? 2.6f : 3.8f) * dt);
                st.HeadshotBannerAlpha = Mathf.MoveTowards(st.HeadshotBannerAlpha, 0f, 1.35f * dt);
                st.TriggerPull = Mathf.MoveTowards(st.TriggerPull, 0f, 8.0f * dt);
                st.ReloadAnim = Mathf.MoveTowards(st.ReloadAnim, 0f, 2.3f * dt);
                float cylRate = st.ReloadAnim > 0.05f ? 980f : 380f;
                st.CylinderAngleDeg = Mathf.MoveTowardsAngle(st.CylinderAngleDeg, st.CylinderTargetDeg, cylRate * dt);
            }

            FirstPersonHitmarkerAlpha = st.HitmarkerAlpha;
            FirstPersonHitmarkerHeadshot = st.HitmarkerHeadshot && st.HitmarkerAlpha > 0.01f;
            FirstPersonHeadshotBannerAlpha = st.HeadshotBannerAlpha;

            var gc = ownUnit != null && ownUnit.IsAlive && ownUnit.Loadout == Loadouts.Billy
                ? BillyCombo.Of(ownUnit)
                : null;
            bool active = gc != null && gc.Active && !IsBillyComboFirstPersonBlockedByMaster(ownUnit);

            if (!active)
            {
                if (IsOwnBillyPermanentFirstPerson(ownUnit, world))
                {
                    if (TryGetOwnFirstPersonMasterCat(world, ownUnit, out var lenCat, out var catEntry))
                    {
                        st.ExitFade = 0f;
                        ApplyLenCatFirstPersonCamera(lenCat, catEntry, dt, stepBob: true);
                        DeactivateAllBillyViewmodelRigs();
                        HideBillyFpRangeRing();
                        HoverOutlineRenderFeature.ClearNoirAim();
                        FirstPersonKnifeEquipped = false;
                        FirstPersonTargetLock = FirstPersonLockKind.None;
                        FirstPersonLockedTargetDistance = -1f;
                        return;
                    }

                    bool controllingNonCatMaster = playerInput != null
                        && playerInput.ControllingMaster
                        && GameSettings.Current.FirstPersonMaster;
                    SyncAndStepBillyViewmodels(ownUnit, dt, worldPaused);
                    FirstPersonKnifeEquipped = billyKnifeState.Equipped;
                    st.ExitFade = 0f;
                    float freeBlend = Mathf.SmoothStep(0f, 1f, st.FreeFpBlend);
                    int bullets = BillyD.Of(ownUnit)?.Bullets ?? 0;
                    float freeHammer = bullets > 0 && st.ReloadAnim <= 0.08f ? 32f : 0f;
                    st.HammerAngleDeg = dt > 0f
                        ? Mathf.MoveTowards(st.HammerAngleDeg, freeHammer, 240f * dt)
                        : freeHammer;

                    if (cachedFollowCam == null) cachedFollowCam = FindFirstObjectByType<FollowCamera>();
                    Vector2 fmd = cachedFollowCam != null ? cachedFollowCam.FirstPersonMouseDelta : Vector2.zero;
                    if (dt > 0f)
                    {
                        float tx = Mathf.Clamp(-fmd.x * 0.00055f, -0.018f, 0.018f);
                        float ty = Mathf.Clamp(-fmd.y * 0.00045f, -0.014f, 0.014f);
                        float k = 1f - Mathf.Exp(-14f * dt);
                        st.SwayX = Mathf.Lerp(st.SwayX, tx, k);
                        st.SwayY = Mathf.Lerp(st.SwayY, ty, k);
                    }

                    // Exact 3D body, head & out-of-range reticle lock shared with authoritative Red 1 BillyQ (works on grounded & flying enemies).
                    var freeLock = FirstPersonLockKind.None;
                    var fCam = Camera.main;
                    var billyQ = BillyQ.Of(ownUnit);
                    if (!controllingNonCatMaster && world != null && fCam != null && billyQ != null && freeBlend > 0.4f)
                    {
                        Vector3 rayD = cachedFollowCam != null && cachedFollowCam.IsFirstPersonActive
                            ? cachedFollowCam.FirstPersonForward
                            : fCam.transform.forward;
                        var fDir2 = new System.Numerics.Vector2(rayD.x, rayD.z);
                        if (fDir2.LengthSquared() > 1e-5f)
                        {
                            fDir2 = System.Numerics.Vector2.Normalize(fDir2);
                            float fPitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(rayD.y, -0.97f, 0.97f)),
                                -BillyTalents.FirstPersonQMaxPitchRad, BillyTalents.FirstPersonQMaxPitchRad);
                            float fGroundZ = world.Nav != null && world.Nav.IsLoaded
                                ? world.Nav.GroundHeight(ownUnit.Position.X, ownUnit.Position.Y)
                                : 0f;
                            float fOriginZ = fGroundZ + world.UnitHeight(ownUnit) + BillyCombo.FirstPersonEyeHeight;
                            for (int i = 0; i < entries.Count; i++)
                            {
                                var te = entries[i];
                                var u = te?.CurrentUnit;
                                if (u == null || !u.IsAlive || u.Id == ownUnit.Id || !ownUnit.IsSkillOpponent(u) || u.Kind == UnitKind.Ward) continue;
                                if (te.HiddenByFog || te.MeshHidden || te.Transform == null || !te.Transform.gameObject.activeSelf) continue;
                                if (u.Kind == UnitKind.Master && u.MasterState != MasterState.Active && u.MasterState != MasterState.LenLastStand) continue;
                                var zone = billyQ.EvaluateFpShotZone(world, ownUnit.Position, fOriginZ, fDir2, fPitch, ownUnit, u);
                                if (zone == BillyShotZone.Head)
                                {
                                    freeLock = FirstPersonLockKind.Head;
                                    break;
                                }
                                if (zone == BillyShotZone.Body)
                                {
                                    freeLock = FirstPersonLockKind.Body;
                                }
                                else if (freeLock == FirstPersonLockKind.None && !billyKnifeState.Equipped
                                    && billyQ.EvaluateFpShotZone(world, ownUnit.Position, fOriginZ, fDir2, fPitch, ownUnit, u, rangeOverride: 8000f) != BillyShotZone.Miss)
                                {
                                    freeLock = FirstPersonLockKind.OutOfRange;
                                }
                            }
                        }
                    }
                    FirstPersonTargetLock = freeLock;
                    FirstPersonLockedTargetDistance = -1f;

                    billyNoirGunParts.Clear();
                    Texture viewmodelTex;
                    if (billyKnifeState.Equipped)
                    {
                        viewmodelTex = BuildBillyFpKnifeParts(
                            GameSettings.Current.FirstPersonKnife,
                            freeBlend, st.Phase, st.SwayX, st.SwayY,
                            st.WalkBobPhase, st.WalkBobAmp, st.JumpVelMps, st.LandingDip,
                            billyNoirGunParts);
                    }
                    else
                    {
                        var freeCache = EnsureBillyGunMeshes();
                        if (!TryBuildBillyFpRevolverHandsParts(freeCache, freeBlend, billyNoirGunParts) && freeCache.Gun != null)
                            BuildBillyFpGunParts(freeCache, gc: null, freeBlend, isFreeMode: true, billyNoirGunParts);
                        viewmodelTex = freeCache.BaseTex;
                    }

                    float freeAspect = fCam != null && fCam.aspect > 0.1f ? fCam.aspect : (float)Screen.width / Mathf.Max(1, Screen.height);
                    Matrix4x4 freeGunProj = Matrix4x4.Perspective(BillyFreeFpGunFov, freeAspect, 0.01f, 8.0f);
                    HoverOutlineRenderFeature.SetFirstPersonGun(
                        billyNoirGunParts,
                        viewmodelTex,
                        BillyGunCamViewMatrix,
                        freeGunProj,
                        alpha: freeBlend,
                        muzzleGlow: billyKnifeState.Equipped ? 0f : st.MuzzleGlow,
                        phase: st.Phase);
                    if (controllingNonCatMaster)
                        HideBillyFpRangeRing();
                    else
                        UpdateBillyFpRangeRing(ownUnit, freeBlend, dt);
                    return;
                }

                HideBillyFpRangeRing();
                DeactivateAllBillyViewmodelRigs();
                FirstPersonKnifeEquipped = false;
                if (st.ExitFade > 0f && dt > 0f)
                {
                    st.ExitFade = Mathf.Max(0f, st.ExitFade - dt);
                    float exitIntensity = Mathf.Clamp01(st.ExitFade / 0.22f);
                    HoverOutlineRenderFeature.SetNoirAim(null, null, null,
                        BillyGunCamViewMatrix, Matrix4x4.identity,
                        exitIntensity * 0.65f, exitIntensity * 0.7f, 0f, 0f, st.Phase, suppressFog: false);
                }
                else
                {
                    HoverOutlineRenderFeature.ClearNoirAim();
                }
                FirstPersonTargetLock = FirstPersonLockKind.None;
                FirstPersonLockedTargetDistance = -1f;
                return;
            }

            HideBillyFpRangeRing();
            DeactivateAllBillyViewmodelRigs();
            st.ExitFade = 0f;
            float blend = Mathf.SmoothStep(0f, 1f, gc.FirstPersonBlend);

            // Smoothly cock the hammer back as the revolver readies the next round.
            float targetHammer = gc.Stage == BillyComboStage.Aiming && gc.ShotsRemaining > 0
                ? (gc.ShotDelayRemaining <= 0.14f ? 36f : Mathf.Lerp(0f, 36f, 1f - gc.ShotDelayRemaining / Mathf.Max(0.05f, gc.ShotCooldown)))
                : (gc.Stage == BillyComboStage.Leap ? Mathf.Lerp(0f, 36f, blend) : 0f);
            if (dt > 0f)
                st.HammerAngleDeg = Mathf.MoveTowards(st.HammerAngleDeg, targetHammer, 240f * dt);
            else
                st.HammerAngleDeg = targetHammer;

            // Mouse sway inertia for tactile 1st-person gun weight.
            if (cachedFollowCam == null) cachedFollowCam = FindFirstObjectByType<FollowCamera>();
            Vector2 md = cachedFollowCam != null ? cachedFollowCam.FirstPersonMouseDelta : Vector2.zero;
            if (dt > 0f)
            {
                float targetSwayX = Mathf.Clamp(-md.x * 0.00055f, -0.016f, 0.016f);
                float targetSwayY = Mathf.Clamp(-md.y * 0.00045f, -0.012f, 0.012f);
                float k = 1f - Mathf.Exp(-14f * dt);
                st.SwayX = Mathf.Lerp(st.SwayX, targetSwayX, k);
                st.SwayY = Mathf.Lerp(st.SwayY, targetSwayY, k);
            }

            // Gather all living visible enemies for X-ray & vivid color pop, and test exact 3D model/head crosshair alignment.
            billyNoirEnemies.Clear();
            var targetLock = FirstPersonLockKind.None;
            float lockedDist = -1f;
            Vector3 camFwd = cachedFollowCam != null && cachedFollowCam.IsFirstPersonActive
                ? cachedFollowCam.FirstPersonForward
                : (Camera.main != null ? Camera.main.transform.forward : Vector3.forward);
            var rayDir2 = new System.Numerics.Vector2(camFwd.x, camFwd.z);
            bool hasRayDir = rayDir2.LengthSquared() > 1e-5f;
            if (hasRayDir) rayDir2 = System.Numerics.Vector2.Normalize(rayDir2);
            float rayPitch = Mathf.Asin(Mathf.Clamp(camFwd.y, -0.60f, 0.60f));
            float ownGroundZ = world?.Nav != null && world.Nav.IsLoaded && ownUnit != null
                ? world.Nav.GroundHeight(ownUnit.Position.X, ownUnit.Position.Y)
                : 0f;
            float rayOriginZ = ownUnit != null
                ? ownGroundZ + world.UnitHeight(ownUnit) + BillyCombo.FirstPersonEyeHeight
                : BillyCombo.FirstPersonEyeHeight;

            if (world != null && ownUnit != null)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    var te = entries[i];
                    var u = te?.CurrentUnit;
                    if (u == null || !u.IsAlive || u.Id == ownUnit.Id || !ownUnit.IsSkillOpponent(u) || u.Kind == UnitKind.Ward) continue;
                    if (te.HiddenByFog || te.MeshHidden || te.Transform == null || !te.Transform.gameObject.activeSelf) continue;
                    if (u.Kind == UnitKind.Master && u.MasterState != MasterState.Active && u.MasterState != MasterState.LenLastStand) continue;
                    if (te.Renderers != null)
                    {
                        for (int r = 0; r < te.Renderers.Length; r++)
                        {
                            var ren = te.Renderers[r];
                            if (ren != null && ren != te.Ring && ren.enabled && ren.gameObject.activeInHierarchy)
                                billyNoirEnemies.Add(ren);
                        }
                    }

                    // Exact same 3D model / head silhouette evaluation as BillyCombo in Core!
                    if (hasRayDir)
                    {
                        var zone = gc.EvaluateShotZone(world, ownUnit.Position, rayOriginZ, rayDir2, rayPitch, u);
                        if (zone == BillyShotZone.Head)
                        {
                            float d = System.Numerics.Vector2.Distance(ownUnit.Position, u.Position);
                            if (targetLock != FirstPersonLockKind.Head || lockedDist < 0f || d < lockedDist)
                            {
                                targetLock = FirstPersonLockKind.Head;
                                lockedDist = d;
                            }
                        }
                        else if (zone == BillyShotZone.Body && targetLock != FirstPersonLockKind.Head)
                        {
                            float d = System.Numerics.Vector2.Distance(ownUnit.Position, u.Position);
                            if (targetLock != FirstPersonLockKind.Body || lockedDist < 0f || d < lockedDist)
                            {
                                targetLock = FirstPersonLockKind.Body;
                                lockedDist = d;
                            }
                        }
                    }
                }
            }
            FirstPersonTargetLock = targetLock;
            FirstPersonLockedTargetDistance = lockedDist;

            // Assemble 1st-person revolver viewmodel matrices in camera-local space!
            bool stayInFp = BillyTalents.HasFirstPerson(ownUnit);
            float gunBlend = stayInFp ? Mathf.Max(Mathf.SmoothStep(0f, 1f, st.FreeFpBlend), blend) : blend;
            FirstPersonKnifeEquipped = false;
            billyNoirGunParts.Clear();
            var cache = EnsureBillyGunMeshes();
            if (cache.Gun != null)
            {
                BuildBillyFpGunParts(cache, gc, gunBlend, isFreeMode: false, billyNoirGunParts);
            }

            var mainCam = Camera.main;
            float aspect = mainCam != null && mainCam.aspect > 0.1f ? mainCam.aspect : (float)Screen.width / Mathf.Max(1, Screen.height);
            Matrix4x4 gunProj = Matrix4x4.Perspective(BillyFpGunFov, aspect, 0.015f, 4.0f);

            HoverOutlineRenderFeature.SetNoirAim(
                billyNoirEnemies,
                billyNoirGunParts,
                cache.BaseTex,
                BillyGunCamViewMatrix,
                gunProj,
                intensity: blend,
                vignette: 0.92f * blend,
                shotFlash: st.ShotFlash,
                muzzleGlow: st.MuzzleGlow,
                phase: st.Phase,
                suppressFog: blend > 0.35f,
                edgeStrength: 1.12f,
                gunAlpha: gunBlend);
        }

        void BuildBillyFpGunParts(BillyGunMeshCache cache, BillyCombo gc, float blend, bool isFreeMode, List<HoverOutlineRenderFeature.NoirGunPart> outParts)
        {
            var st = billyComboState;
            // Subtle breathing idle motion + smooth figure-8 walk bob in free FPS mode.
            float breatheX = Mathf.Sin(st.Phase * 1.6f) * 0.0010f;
            float breatheY = Mathf.Sin(st.Phase * 3.2f) * 0.0012f;
            float bobX = isFreeMode ? Mathf.Cos(st.WalkBobPhase) * 0.0075f * st.WalkBobAmp : 0f;
            float bobY = isFreeMode ? Mathf.Abs(Mathf.Sin(st.WalkBobPhase)) * -0.0095f * st.WalkBobAmp : 0f;
            float jumpLagY = isFreeMode ? Mathf.Clamp(-st.JumpVelMps * 0.0055f, -0.024f, 0.026f) - st.LandingDip * 0.35f : 0f;
            float jumpLagPitch = isFreeMode ? Mathf.Clamp(-st.JumpVelMps * 0.85f, -4.5f, 5.5f) + st.LandingDip * 26f : 0f;

            // Reload dip + flick tilt in permanent FPS mode.
            float reloadCurve = isFreeMode ? Mathf.Sin(Mathf.Clamp01(st.ReloadAnim) * Mathf.PI) : 0f;
            float reloadDrop = reloadCurve * 0.075f;
            float reloadRoll = reloadCurve * 42f;
            float reloadPitch = reloadCurve * 16f;

            Vector3 inspectPos = Vector3.zero;
            Vector3 inspectEuler = Vector3.zero;
            if (isFreeMode)
                GetBillyRevolverFallbackInspectOffsets(out inspectPos, out inspectEuler);

            // Entry draw sweep during Leap / FPS activation + gentle drop on FinishHold exit.
            float drawDrop = (1f - blend) * 0.24f;
            float drawPitch = (1f - blend) * 38f;
            float drawRoll = gc != null && gc.Stage == BillyComboStage.Leap ? (1f - blend) * -28f : 0f;

            // Recoil kickback along -Z and crisp muzzle climb upward (-X pitch in Unity camera space raises +Z barrel!).
            float recoilZ = -st.RecoilKick * (isFreeMode ? 0.036f : 0.044f);
            float recoilY = st.RecoilKick * (isFreeMode ? 0.012f : 0.016f);
            float recoilPitch = -st.RecoilKick * (isFreeMode ? 14.5f : 17.5f);
            float recoilRoll = st.RecoilRollKick * 5.5f;

            Vector3 restPos = isFreeMode ? BillyFreeFpGunRestPos : BillyFpGunRestPos;
            Vector3 gunPos = restPos + inspectPos + new Vector3(
                st.SwayX + breatheX + bobX,
                st.SwayY + breatheY + bobY + jumpLagY - drawDrop - reloadDrop + recoilY,
                recoilZ);

            float freeYawTilt = isFreeMode ? -4.5f : 0f;
            Quaternion gunRot = Quaternion.Euler(
                drawPitch + recoilPitch + reloadPitch + jumpLagPitch + inspectEuler.x + st.SwayY * 220f,
                freeYawTilt + inspectEuler.y - st.SwayX * 260f,
                drawRoll + recoilRoll + reloadRoll + inspectEuler.z - st.SwayX * 420f) * BillyGunBaseRot;

            float gunScale = isFreeMode ? BillyFreeFpGunFallbackScale : BillyFpGunScale;
            Matrix4x4 rootMat = Matrix4x4.TRS(gunPos, gunRot, Vector3.one * gunScale);
            EmitBillyThundererMeshes(cache, rootMat, cache.BaseTex, BillyRevolverMatParams, outParts);
        }

        void EmitBillyThundererMeshes(
            BillyGunMeshCache cache, Matrix4x4 rootMat, Texture tex, Vector4 matParams,
            List<HoverOutlineRenderFeature.NoirGunPart> outParts)
        {
            var st = billyComboState;
            AddGunMesh(outParts, cache.Gun, rootMat, tex, matParams);
            if (cache.CylinderOpener != null)
                AddGunMesh(outParts, cache.CylinderOpener, rootMat, tex, matParams);

            if (cache.Cylinder != null)
            {
                Matrix4x4 cylLocal = PivotRotation(BillyCylinderPivot, Quaternion.Euler(0f, 0f, st.CylinderAngleDeg));
                AddGunMesh(outParts, cache.Cylinder, rootMat * cylLocal, tex, matParams);
            }

            if (cache.Hammer != null)
            {
                Matrix4x4 hamLocal = PivotRotation(BillyHammerPivot, Quaternion.Euler(st.HammerAngleDeg, 0f, 0f));
                AddGunMesh(outParts, cache.Hammer, rootMat * hamLocal, tex, matParams);
            }

            if (cache.Trigger != null)
            {
                Matrix4x4 trigLocal = PivotRotation(BillyTriggerPivot, Quaternion.Euler(-st.TriggerPull * 24f, 0f, 0f));
                AddGunMesh(outParts, cache.Trigger, rootMat * trigLocal, tex, matParams);
            }
        }

        static Matrix4x4 PivotRotation(Vector3 pivot, Quaternion rot) =>
            Matrix4x4.Translate(pivot) * Matrix4x4.Rotate(rot) * Matrix4x4.Translate(-pivot);

        static void AddGunMesh(
            List<HoverOutlineRenderFeature.NoirGunPart> list, Mesh mesh, Matrix4x4 matrix,
            Texture tex = null, Vector4 matParams = default)
        {
            if (mesh == null) return;
            int subCount = Mathf.Max(1, mesh.subMeshCount);
            for (int s = 0; s < subCount; s++)
            {
                list.Add(new HoverOutlineRenderFeature.NoirGunPart
                {
                    Mesh = mesh,
                    Matrix = matrix,
                    Submesh = s,
                    Texture = tex,
                    MatParams = matParams,
                });
            }
        }
    }
}
