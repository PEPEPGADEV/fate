using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        enum BillyBulletTrajMode : byte
        {
            FlatFromGun,
            ToGroundFromGun,
            FromGroundUp,
            TrackingFromGun,
            TrackingChestToChest,
            FlatAtChest,
            PitchedRay,
        }

        internal static bool TryResolveBillyProjectile(Unit source, Projectile p, out string bulletPath, out BillyTrailStyle trailStyle, out float scale)
        {
            bulletPath = null;
            trailStyle = BillyTrailStyle.Normal;
            scale = 1f;
            if (source == null || p == null || p.SourceItem != ItemId.None
                || p.AbilityIndex < 0 || p.AbilityIndex >= source.Abilities.Count)
                return false;

            switch (source.Abilities[p.AbilityIndex])
            {
                case BillyD _:
                    bulletPath = AbilityVisual.BillyBulletLinearFx;
                    trailStyle = BillyTrailStyle.Normal;
                    return true;
                case BillyQ _:
                {
                    bool d = p.Variant == BillyQ.VariantPrimaryD || p.Variant == BillyQ.VariantRicochetD;
                    bulletPath = d ? AbilityVisual.BillyBulletDFx : AbilityVisual.BillyBulletLinearFx;
                    trailStyle = d ? BillyTrailStyle.Empowered : BillyTrailStyle.Normal;
                    return true;
                }
                case BillyW _:
                {
                    bool isPellet = p.Variant == BillyW.VariantPellet || p.Variant == BillyW.VariantPelletD;
                    bool d = p.Variant == BillyW.VariantPrimaryD || p.Variant == BillyW.VariantPelletD;
                    if (isPellet)
                    {
                        bulletPath = d ? AbilityVisual.BillyBulletDFx : AbilityVisual.BillyBulletLinearFx;
                        trailStyle = d ? BillyTrailStyle.PelletEmpowered : BillyTrailStyle.Pellet;
                        scale = 1.15f;
                    }
                    else
                    {
                        bulletPath = d ? AbilityVisual.BillyComboBulletDFx : AbilityVisual.BillyComboBulletFx;
                        trailStyle = d ? BillyTrailStyle.HeavySlugEmpowered : BillyTrailStyle.HeavySlug;
                    }
                    return true;
                }
                case BillyE _:
                    bulletPath = AbilityVisual.BillyBulletDFx;
                    trailStyle = BillyTrailStyle.Empowered;
                    return true;
                case BillyT _:
                    bulletPath = AbilityVisual.BillyComboShotFx;
                    trailStyle = BillyTrailStyle.Thunderer;
                    return true;
                case BillyCombo _:
                    bulletPath = AbilityVisual.BillyComboShotFx;
                    trailStyle = BillyTrailStyle.Thunderer;
                    scale = p.Variant == BillyCombo.VariantFinalShot ? 1.55f : 1.15f;
                    return true;
                default:
                    return false;
            }
        }

        static BillyBulletTrajMode ResolveBillyBulletMode(Unit source, Projectile p)
        {
            if (p.Parried || source == null || p.AbilityIndex < 0 || p.AbilityIndex >= source.Abilities.Count)
                return BillyBulletTrajMode.FlatAtChest;
            switch (source.Abilities[p.AbilityIndex])
            {
                case BillyD _:
                case BillyT _:
                    return BillyBulletTrajMode.TrackingFromGun;
                case BillyQ q:
                {
                    bool isRicochet = p.Variant == BillyQ.VariantRicochet || p.Variant == BillyQ.VariantRicochetD;
                    if (!isRicochet)
                    {
                        if (q.TryGetShotRay(p.Id, out _, out _, out _))
                            return BillyBulletTrajMode.PitchedRay;
                        return BillyTalents.HasFirstPerson(source) || p.Variant == BillyQ.VariantStance
                            ? BillyBulletTrajMode.FlatFromGun
                            : BillyBulletTrajMode.ToGroundFromGun;
                    }
                    return p.TargetUnitId >= 0 ? BillyBulletTrajMode.TrackingChestToChest : BillyBulletTrajMode.FromGroundUp;
                }
                case BillyW _:
                {
                    bool isPellet = p.Variant == BillyW.VariantPellet || p.Variant == BillyW.VariantPelletD;
                    return isPellet ? BillyBulletTrajMode.FlatAtChest : BillyBulletTrajMode.FlatFromGun;
                }
                case BillyE _:
                    return BillyBulletTrajMode.FlatFromGun;
                case BillyCombo combo:
                    return combo.TryGetShotRay(p.Id, out _, out _, out _)
                        ? BillyBulletTrajMode.PitchedRay
                        : BillyBulletTrajMode.FlatFromGun;
                default:
                    return BillyBulletTrajMode.FlatAtChest;
            }
        }

        void InitBillyBulletTrajectory(ProjectileView view, Simulation world, Unit source, Projectile p,
            out Vector3 spawnPos, out Quaternion spawnRot, out Vector3 initVelWorld, out float initLife)
        {
            var mode = ResolveBillyBulletMode(source, p);
            view.BillyMode = mode;
            view.BillySourceId = p.SourceId;
            view.BillyParried = p.Parried;
            view.BillyBatBoostCount = p.BatBoostCount;

            var dir2 = p.Direction.LengthSquared() > 1e-6f ? System.Numerics.Vector2.Normalize(p.Direction) : System.Numerics.Vector2.UnitX;
            var originSim = p.TargetUnitId < 0 ? p.Position - dir2 * p.Traveled : p.Position;
            view.BillyOriginSim = originSim;
            float totalDist = p.TargetUnitId < 0 ? Mathf.Max(1f, p.Distance) : 1f;
            view.BillyTotalDist = totalDist;

            var sourceEntry = (uint)p.SourceId < (uint)entries.Count ? entries[p.SourceId] : null;
            bool hasGun = sourceEntry != null && sourceEntry.Transform != null && sourceEntry.LoadoutView is BillyLoadoutView;
            Vector3 gunWorld = hasGun ? ((BillyLoadoutView)sourceEntry.LoadoutView).GunWorldPos(sourceEntry) : default;
            float gunRelH = hasGun ? Mathf.Clamp(gunWorld.y - sourceEntry.Transform.position.y, 1.25f, 1.95f) : BillyChestHeight;
            if (hasGun) gunWorld.y = sourceEntry.Transform.position.y + gunRelH;
            var originFlat = WorldScale.ToWorldFlat(originSim);
            float originGroundY = WorldScale.GroundY(originFlat.x, originFlat.z);

            Vector3 barrelOffsetXZ = Vector3.zero;
            if (hasGun && (mode == BillyBulletTrajMode.FlatFromGun || mode == BillyBulletTrajMode.ToGroundFromGun || mode == BillyBulletTrajMode.TrackingFromGun))
            {
                var off = new Vector3(gunWorld.x - originFlat.x, 0f, gunWorld.z - originFlat.z);
                if (off.sqrMagnitude > 1.05f * 1.05f) off = off.normalized * 1.05f;
                barrelOffsetXZ = off;
            }
            view.BillyBarrelOffsetXZ = barrelOffsetXZ;

            float speedM = Mathf.Max(1f, p.CurrentSpeed) * WorldScale.MetersPerUnit;
            var flatDir = new Vector3(dir2.X, 0f, dir2.Y);

            switch (mode)
            {
                case BillyBulletTrajMode.ToGroundFromGun:
                {
                    view.BillyStartHeight = gunRelH;
                    view.BillyEndHeight = BillyGroundImpactHeight;
                    view.BillyStartWorld = hasGun ? gunWorld : originFlat + Vector3.up * (originGroundY + gunRelH);
                    var endSim = originSim + dir2 * totalDist;
                    view.BillyEndWorld = WorldScale.ToWorld(endSim) + Vector3.up * BillyGroundImpactHeight;
                    var delta = view.BillyEndWorld - view.BillyStartWorld;
                    initVelWorld = delta.sqrMagnitude > 1e-6f ? delta.normalized * speedM : flatDir * speedM;
                    initLife = BillyLiveFxDuration;
                    view.BillyFxLife = initLife;
                    float frac0 = Mathf.Clamp01(p.Traveled / totalDist);
                    spawnPos = Vector3.Lerp(view.BillyStartWorld, view.BillyEndWorld, frac0);
                    break;
                }
                case BillyBulletTrajMode.FromGroundUp:
                {
                    view.BillyStartHeight = BillyGroundImpactHeight;
                    view.BillyEndHeight = BillyChestHeight;
                    view.BillyStartWorld = originFlat + Vector3.up * (originGroundY + BillyGroundImpactHeight);
                    var endSim = originSim + dir2 * totalDist;
                    view.BillyEndWorld = WorldScale.ToWorld(endSim) + Vector3.up * BillyChestHeight;
                    var delta = view.BillyEndWorld - view.BillyStartWorld;
                    initVelWorld = delta.sqrMagnitude > 1e-6f ? delta.normalized * speedM : flatDir * speedM;
                    initLife = BillyLiveFxDuration;
                    view.BillyFxLife = initLife;
                    float frac0 = Mathf.Clamp01(p.Traveled / totalDist);
                    spawnPos = Vector3.Lerp(view.BillyStartWorld, view.BillyEndWorld, frac0);
                    break;
                }
                case BillyBulletTrajMode.TrackingFromGun:
                case BillyBulletTrajMode.TrackingChestToChest:
                {
                    bool fromGun = mode == BillyBulletTrajMode.TrackingFromGun && hasGun;
                    view.BillyStartHeight = fromGun ? gunRelH : BillyChestHeight;
                    view.BillyEndHeight = BillyChestHeight;
                    view.BillyStartWorld = fromGun ? gunWorld : originFlat + Vector3.up * (originGroundY + BillyChestHeight);
                    var targetWorld = ResolveTargetHitWorld(p.TargetUnitId,
                        originFlat + flatDir * 4f + Vector3.up * (originGroundY + BillyChestHeight));
                    view.BillyEndWorld = targetWorld;
                    var delta = targetWorld - view.BillyStartWorld;
                    initVelWorld = delta.sqrMagnitude > 1e-6f ? delta.normalized * speedM : flatDir * speedM;
                    initLife = BillyLiveFxDuration;
                    view.BillyFxLife = initLife;
                    spawnPos = view.BillyStartWorld;
                    break;
                }
                case BillyBulletTrajMode.PitchedRay:
                {
                    bool hasRay = false;
                    System.Numerics.Vector2 rayOrigin = default;
                    float rayOriginZ = 0f, rayPitch = 0f;
                    if (source != null && p.AbilityIndex >= 0 && p.AbilityIndex < source.Abilities.Count)
                    {
                        var ab = source.Abilities[p.AbilityIndex];
                        if (ab is BillyCombo combo)
                            hasRay = combo.TryGetShotRay(p.Id, out rayOrigin, out rayOriginZ, out rayPitch);
                        else if (ab is BillyQ bq)
                            hasRay = bq.TryGetShotRay(p.Id, out rayOrigin, out rayOriginZ, out rayPitch);
                    }
                    if (hasRay)
                    {
                        view.BillyOriginSim = rayOrigin;
                        float originY = rayOriginZ * WorldScale.MetersPerUnit;
                        float slope = Mathf.Tan(rayPitch);
                        bool ownFpView = p.SourceId == FirstPersonHiddenUnitId && Camera.main != null;
                        if (ownFpView)
                        {
                            // For the local FPS player, launch visually from the revolver muzzle and converge cleanly
                            // onto the exact 3D crosshair ray so every click streaks straight where aimed (up, down, or at flying targets).
                            var fCam = Camera.main;
                            var camFwd = cachedFollowCam != null && cachedFollowCam.IsFirstPersonActive
                                ? cachedFollowCam.FirstPersonForward
                                : fCam.transform.forward;
                            var camFlat = new Vector3(camFwd.x, 0f, camFwd.z);
                            float camHoriz = camFlat.magnitude;
                            if (camHoriz > 0.05f && Vector3.Dot(camFlat / camHoriz, flatDir) > 0.92f)
                            {
                                slope = camFwd.y / camHoriz;
                                originY = fCam.transform.position.y;
                            }
                            bool freeMode = ActiveFirstPersonCamera.IsFreeMode;
                            float rightOff = freeMode ? 0.13f : 0f;
                            float downOff = freeMode ? 0.075f : 0.045f;
                            var muzzlePos = fCam.transform.position + camFwd * 0.58f + fCam.transform.right * rightOff - fCam.transform.up * downOff;
                            var rayAtMuzzle = WorldScale.ToWorldFlat(rayOrigin) + flatDir * 0.58f + Vector3.up * (originY + 0.58f * slope);
                            view.BillyBarrelOffsetXZ = muzzlePos - rayAtMuzzle;
                        }
                        else
                        {
                            view.BillyBarrelOffsetXZ = hasGun ? barrelOffsetXZ : Vector3.zero;
                        }
                        view.BillyStartHeight = originY;
                        view.BillyEndHeight = slope;
                        float traveledM = p.Traveled * WorldScale.MetersPerUnit;
                        float offsetFade = 1f - Mathf.Clamp01(traveledM / 3.5f);
                        spawnPos = WorldScale.ToWorldFlat(p.Position) + Vector3.up * (originY + traveledM * slope)
                            + view.BillyBarrelOffsetXZ * offsetFade;
                        var dir3 = new Vector3(flatDir.x, slope, flatDir.z);
                        initVelWorld = dir3.sqrMagnitude > 1e-6f ? dir3.normalized * speedM : flatDir * speedM;
                        initLife = BillyLiveFxDuration;
                        view.BillyFxLife = initLife;
                        view.BillyStartWorld = spawnPos;
                        break;
                    }
                    goto case BillyBulletTrajMode.FlatFromGun;
                }
                case BillyBulletTrajMode.FlatFromGun:
                {
                    view.BillyStartHeight = gunRelH;
                    bool isWPrimary = source != null && p.AbilityIndex >= 0 && p.AbilityIndex < source.Abilities.Count
                        && source.Abilities[p.AbilityIndex] is BillyW;
                    view.BillyEndHeight = isWPrimary ? BillyChestHeight : gunRelH;
                    view.BillyStartWorld = hasGun ? gunWorld : originFlat + Vector3.up * (originGroundY + gunRelH);
                    initVelWorld = flatDir * speedM;
                    initLife = BillyLiveFxDuration;
                    view.BillyFxLife = initLife;
                    spawnPos = view.BillyStartWorld;
                    break;
                }
                default:
                {
                    view.BillyStartHeight = BillyChestHeight;
                    view.BillyEndHeight = BillyChestHeight;
                    view.BillyStartWorld = originFlat + Vector3.up * (originGroundY + BillyChestHeight);
                    initVelWorld = flatDir * speedM;
                    initLife = BillyLiveFxDuration;
                    view.BillyFxLife = initLife;
                    spawnPos = view.BillyStartWorld;
                    break;
                }
            }

            spawnRot = initVelWorld.sqrMagnitude > 1e-6f
                ? Quaternion.LookRotation(initVelWorld.normalized)
                : (flatDir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(flatDir) : Quaternion.identity);
        }

        void UpdateBillyBulletView(ProjectileView view, Simulation world, Projectile p, System.Numerics.Vector2 simPos,
            float groundY, float clockMult, float slowScale, bool projHidden, out Vector3 pos, out Quaternion rot)
        {
            bool justRedirected = (p.Parried && !view.BillyParried) || (p.BatBoostCount != view.BillyBatBoostCount);
            if (justRedirected)
            {
                view.BillyParried = p.Parried;
                view.BillyBatBoostCount = p.BatBoostCount;
                view.BillyMode = BillyBulletTrajMode.FlatAtChest;
                view.BillyBarrelOffsetXZ = Vector3.zero;
                view.BillyStartHeight = BillyChestHeight;
                view.BillyEndHeight = BillyChestHeight;
                DetachBillyBulletTrail(view.BillyTrail, completeSelfDriven: false, finalPos: view.LastPos);
                view.BillyTrail = null;
            }

            var dir2 = p.Direction.LengthSquared() > 1e-6f ? System.Numerics.Vector2.Normalize(p.Direction) : System.Numerics.Vector2.UnitX;
            var flatDir = new Vector3(dir2.X, 0f, dir2.Y);
            float speedM = Mathf.Max(1f, p.CurrentSpeed) * WorldScale.MetersPerUnit;
            Vector3 velWorld;

            switch (view.BillyMode)
            {
                case BillyBulletTrajMode.ToGroundFromGun:
                case BillyBulletTrajMode.FromGroundUp:
                {
                    float traveled = Mathf.Clamp(System.Numerics.Vector2.Dot(simPos - view.BillyOriginSim, dir2), 0f, view.BillyTotalDist);
                    float frac = Mathf.Clamp01(traveled / Mathf.Max(1f, view.BillyTotalDist));
                    pos = Vector3.Lerp(view.BillyStartWorld, view.BillyEndWorld, frac);
                    var delta = view.BillyEndWorld - view.BillyStartWorld;
                    velWorld = delta.sqrMagnitude > 1e-6f ? delta.normalized * speedM : flatDir * speedM;
                    break;
                }
                case BillyBulletTrajMode.TrackingFromGun:
                case BillyBulletTrajMode.TrackingChestToChest:
                {
                    var target = world.GetUnit(p.TargetUnitId);
                    var targetWorld = ResolveTargetHitWorld(p.TargetUnitId,
                        WorldScale.ToWorldFlat(simPos) + Vector3.up * (groundY + BillyChestHeight));
                    float remain = target != null ? System.Numerics.Vector2.Distance(simPos, target.Position) : 0f;
                    float traveled = Mathf.Max(0f, p.Traveled + System.Numerics.Vector2.Dot(simPos - p.Position, dir2));
                    float frac = Mathf.Clamp01(traveled / Mathf.Max(1f, traveled + remain));
                    float y = Mathf.Lerp(view.BillyStartWorld.y, targetWorld.y, frac);
                    pos = WorldScale.ToWorldFlat(simPos) + view.BillyBarrelOffsetXZ * (1f - frac) + Vector3.up * y;
                    var toTarget = targetWorld - pos;
                    velWorld = toTarget.sqrMagnitude > 1e-4f ? toTarget.normalized * speedM : flatDir * speedM;
                    break;
                }
                case BillyBulletTrajMode.PitchedRay:
                {
                    float traveledM = Mathf.Max(0f, System.Numerics.Vector2.Dot(simPos - view.BillyOriginSim, dir2)) * WorldScale.MetersPerUnit;
                    float slope = view.BillyEndHeight;
                    float y = view.BillyStartHeight + traveledM * slope;
                    float offsetFade = 1f - Mathf.Clamp01(traveledM / 3.5f);
                    pos = WorldScale.ToWorldFlat(simPos) + Vector3.up * y + view.BillyBarrelOffsetXZ * offsetFade;
                    var dir3 = new Vector3(flatDir.x, slope, flatDir.z);
                    velWorld = dir3.sqrMagnitude > 1e-6f ? dir3.normalized * speedM : flatDir * speedM;
                    break;
                }
                default:
                {
                    float traveled = Mathf.Max(0f, System.Numerics.Vector2.Dot(simPos - view.BillyOriginSim, dir2));
                    float barrelBlend = Mathf.Clamp01(traveled / Mathf.Max(1f, Mathf.Min(view.BillyTotalDist, 350f)));
                    float hBlend = Mathf.Clamp01(traveled / Mathf.Max(1f, view.BillyTotalDist));
                    float h = Mathf.Lerp(view.BillyStartHeight, view.BillyEndHeight, hBlend);
                    pos = WorldScale.ToWorldFlat(simPos) + view.BillyBarrelOffsetXZ * (1f - barrelBlend) + Vector3.up * (groundY + h);
                    float nextGroundY = WorldScale.GroundY(pos.x + flatDir.x, pos.z + flatDir.z);
                    float slopeY = Mathf.Clamp(nextGroundY - groundY, -0.75f, 0.75f);
                    var dir3 = new Vector3(flatDir.x, slopeY, flatDir.z);
                    velWorld = dir3.sqrMagnitude > 1e-6f ? dir3.normalized * speedM : flatDir * speedM;
                    break;
                }
            }

            rot = velWorld.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(velWorld.normalized) : Quaternion.identity;
            ApplyBillyBulletControlPoints(view.Effect, pos, velWorld, BillyLiveFxDuration, syncParticle: true);
            if (justRedirected || (!projHidden && (view.BillyTrail == null || !view.BillyTrail.Live)))
            {
                if (view.BillyTrail != null && !justRedirected)
                    DetachBillyBulletTrail(view.BillyTrail, completeSelfDriven: false);
                view.BillyTrail = StartBillyBulletTrail(
                    view.BillyTrailStyle, pos, velWorld, p.SourceId, clockMult, view.BillyScale, projHidden,
                    slowScale: slowScale);
            }
            else
            {
                UpdateBillyBulletTrail(view.BillyTrail, pos, velWorld, clockMult, projHidden, slowScale);
            }
        }

        bool TryHandoffBillyGroundTrail(ProjectileView view)
        {
            if (view.BillyParried || view.BillyBatBoostCount > 0 || view.DestroyImmediately) return false;
            if (view.BillyMode != BillyBulletTrajMode.ToGroundFromGun && view.BillyMode != BillyBulletTrajMode.FromGroundUp)
                return false;
            if (!view.NearEnd) return false;

            if (view.Effect != null && view.Effect.IsAlive)
            {
                if (!view.Effect.Hidden) view.Effect.Stop();
                else view.Effect.Destroy();
            }

            DetachBillyBulletTrail(view.BillyTrail, completeSelfDriven: false, finalPos: view.BillyEndWorld);
            view.BillyTrail = null;
            return true;
        }

        static void ApplyBillyBulletControlPoints(VfxPlayer.Effect fx, Vector3 worldPos, Vector3 velWorld, float life, bool syncParticle)
        {
            if (fx == null || !fx.IsAlive) return;
            var rot = velWorld.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(velWorld.normalized) : Quaternion.identity;
            var velSource = new Vector3(velWorld.x, velWorld.z, velWorld.y) / WorldScale.MetersPerUnit;
            if (!syncParticle)
            {
                fx.SetControlPoint(0, worldPos, rot);
                fx.SetControlPoint(3, worldPos, rot);
                VfxPlayer.SetControlPointValue(fx, 1, velSource);
                VfxPlayer.SetControlPointValue(fx, 5, new Vector3(Mathf.Max(BillyBulletMinFxLife, life), 0f, 0f));
                return;
            }
            VfxPlayer.SetControlPointValue(fx, 1, velSource);
            if (fx.System != null && fx.System.Particles.Count == 1)
            {
                var srcPos = VfxPlayer.ToSource(worldPos);
                var srcVel = new System.Numerics.Vector3(velSource.x, velSource.y, velSource.z);
                float step = fx.System.PreviousStep > 1e-4f ? fx.System.PreviousStep : (1f / 60f);
                fx.System.Particles.Vectors(Fbt.Vfx.Field.Position)[0] = srcPos;
                fx.System.Particles.Vectors(Fbt.Vfx.Field.PositionPrevious)[0] = srcPos - srcVel * step;
                fx.SetControlPoint(3, worldPos, rot);
            }
        }
    }
}
