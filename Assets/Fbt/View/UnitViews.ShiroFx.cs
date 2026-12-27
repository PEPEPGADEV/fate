using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed partial class MasterLoadoutView
        {
            public Transform Hand;
            public Transform ShiroLeftHand;
            public Transform ShiroWeaponLeft;
            public Transform ShiroRootY;
            public Transform ShiroRootX;
            public Quaternion ShiroRootYRestRot;
            public bool ShiroHasRootYRestRot;
            public bool HandSearched;
            public VfxPlayer.Effect ShiroCastFx;
            public bool ShiroProjSealFired;
            public float ShiroRouteLingerTime;
            public int ShiroNineLivesSlashIdx;
            public int SeenShiroHomingTarget = -1;
            public byte SeenShiroHomingSeq;
            public float ShiroHomingSummonTime = -10f;
            public readonly HashSet<byte> SeenShiroMatSeqs = new HashSet<byte>();

            public void CleanupShiro()
            {
                ShiroCastFx?.Destroy();
                ShiroCastFx = null;
                HandSearched = false;
                Hand = null;
                ShiroLeftHand = null;
                ShiroWeaponLeft = null;
                ShiroRootY = null;
                ShiroRootX = null;
                ShiroHasRootYRestRot = false;
                ShiroProjSealFired = false;
                ShiroRouteLingerTime = 0f;
                ShiroNineLivesSlashIdx = 0;
                SeenShiroHomingTarget = -1;
                SeenShiroHomingSeq = 0;
                ShiroHomingSummonTime = -10f;
                SeenShiroMatSeqs.Clear();
            }

            public void OnLateUpdate(UnitViews owner, Entry e, int entryIndex) => ApplyRouteRootOffset(e);

            public static bool IsShiroRouteClip(string clip) =>
                clip == "caliburn" || clip == "nine_lives" || clip == "azoth" || clip == "azoth_strike"
                || clip == "nl_chop" || clip == "nl_uppercut" || clip == "nl_cleave" || clip == "nl_slam";

            public void ApplyRouteRootOffset(Entry e)
            {
                if (e == null || e.Animation == null || ShiroRootY == null) return;
                string clip = e.Clip;
                if (!IsShiroRouteClip(clip))
                {
                    // stand / shirou_anim have no RootNode/Y position/rotation curve: reset any prior route offset cleanly.
                    var restY = ShiroRootY.localPosition;
                    if (Mathf.Abs(restY.z) > 1e-5f || Mathf.Abs(restY.x) > 1e-5f)
                    {
                        restY.x = 0f;
                        restY.z = 0f;
                        ShiroRootY.localPosition = restY;
                    }
                    if (ShiroHasRootYRestRot)
                        ShiroRootY.localRotation = ShiroRootYRestRot;
                    if (ShiroRootX != null)
                    {
                        var restX = ShiroRootX.localPosition;
                        if (Mathf.Abs(restX.x) > 1e-5f || Mathf.Abs(restX.z) > 1e-5f)
                        {
                            restX.x = 0f;
                            restX.z = 0f;
                            ShiroRootX.localPosition = restX;
                        }
                    }
                    return;
                }
                var st = e.Animation[clip];
                if (st == null || st.clip == null) return;

                // Re-sample exact pose so root-motion adjustment is strictly idempotent even while paused.
                e.Animation.Sample();
                if (ShiroHasRootYRestRot)
                    ShiroRootY.localRotation = ShiroRootYRestRot;
                var pY = ShiroRootY.localPosition;
                if (clip == "caliburn")
                {
                    // Trim 2.7 m FUC lunge down to a crisp ~0.95 m forward heroic step right into the cleave.
                    pY.x = 0f;
                    pY.z *= 0.35f;
                    ShiroRootY.localPosition = pY;
                }
                else
                {
                    // Strip horizontal root drift cleanly while keeping vertical jump/leap height intact on every FUC strike clip.
                    pY.x = 0f;
                    pY.z = 0f;
                    ShiroRootY.localPosition = pY;
                    if (ShiroRootX != null)
                    {
                        var pX = ShiroRootX.localPosition;
                        pX.x = 0f;
                        pX.z = 0f;
                        ShiroRootX.localPosition = pX;
                    }
                }
            }

            public void OnAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
            {
                if (ev.AbilityIndex < 0 || ev.AbilityIndex >= unit.Abilities.Count) return;
                if (TryHandleSealAbilityCue(owner, unit, in ev)) return;
                if (unit.Abilities[ev.AbilityIndex] is RinBoundedField rf)
                {
                    HandleRinFieldCue(owner, this, e, unit, rf, in ev, own, hidden);
                    return;
                }
                if (unit.Abilities[ev.AbilityIndex] is DarkSakuraShadowGiant dsg)
                {
                    HandleDarkSakuraGiantCue(owner, e, unit, dsg, in ev, own, hidden);
                    return;
                }
                if (unit.Abilities[ev.AbilityIndex] is DarkSakuraCorruption dsc)
                {
                    HandleDarkSakuraCorruptionCue(owner, e, unit, dsc, in ev, own, hidden);
                    return;
                }
                if (unit.Abilities[ev.AbilityIndex] is DarkSakuraDevourCorpse dsd)
                {
                    HandleDarkSakuraDevourCue(owner, e, unit, dsd, in ev, own, hidden);
                    return;
                }
                if (unit.Abilities[ev.AbilityIndex] is DarkSakuraProvisionPassive dsp)
                {
                    HandleDarkSakuraPassiveCue(owner, e, unit, dsp, in ev, own, hidden);
                    return;
                }
                if (unit.Abilities[ev.AbilityIndex] is LenSleepOrb)
                {
                    HandleLenOrbCue(owner, e, unit, in ev, own, hidden);
                    return;
                }
                var ab = unit.Abilities[ev.AbilityIndex];
                if (ab is ShiroCaliburn || ab is ShiroAvalon || ab is ShiroNineLives || ab is ShiroAzoth)
                {
                    HandleShiroRouteAbilityCue(owner, this, e, unit, ab, in ev, own);
                    return;
                }
                if (!(ab is ShiroSwordBarrage sb)) return;
                if (ev.Position != default && !owner.IsPointVisible(ev.Position)) return;

                var worldPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                var hitPos = worldPos + Vector3.up * ShiroWeaponHeight;
                switch (ev.SecondaryId)
                {
                    case ShiroSwordBarrage.CueSwordHit:
                    {
                        var rot = Quaternion.LookRotation(owner.ResolveShiroImpactDir(e, sb, hitPos, isHoming: false), Vector3.up);
                        float seed = owner.shiroVisualTime * 7.3f + (ev.Id & 31) * 0.41f;
                        owner.SpawnShiroFxBurst(hitPos, rot, 0.82f, 0.22f, ShiroWeaponMeshes.FxModeImpactBurst, seed + 1.3f, warmTint: false, horizontal: true);
                        owner.SpawnShiroFxBurst(hitPos, rot, 0.84f, 0.22f, ShiroWeaponMeshes.FxModeLaunchRing, seed, warmTint: false, horizontal: false);
                        owner.PlayShiroSound("Vespa/vespa_r_hit", worldPos, unit, ref owner.shiroLastImpactSoundTime, 0.09f, 0.24f);
                        break;
                    }
                    case ShiroSwordBarrage.CueHomingSwordHit:
                    {
                        var homingPos = hitPos + Vector3.up * 0.04f;
                        var rot = Quaternion.LookRotation(owner.ResolveShiroImpactDir(e, sb, homingPos, isHoming: true), Vector3.up);
                        float seed = owner.shiroVisualTime * 11.1f + (ev.Id & 31) * 0.57f;
                        owner.SpawnShiroFxBurst(homingPos, rot, 0.94f, 0.24f, ShiroWeaponMeshes.FxModePierceSlash, seed, warmTint: true, horizontal: false);
                        owner.SpawnShiroFxBurst(homingPos, rot, 0.88f, 0.24f, ShiroWeaponMeshes.FxModeImpactBurst, seed + 1.7f, warmTint: true, horizontal: true);
                        owner.SpawnShiroFxBurst(homingPos, rot, 0.70f, 0.20f, ShiroWeaponMeshes.FxModeLaunchRing, seed + 2.9f, warmTint: true, horizontal: false);
                        owner.PlayShiroSound("Vespa/vespa_r_hit", worldPos, unit, ref owner.shiroLastImpactSoundTime, 0.09f, 0.24f);
                        break;
                    }
                    case ShiroSwordBarrage.CuePipeHit:
                    {
                        var rot = Quaternion.LookRotation(owner.ResolveShiroImpactDir(e, sb, hitPos, isHoming: false), Vector3.up);
                        float seed = owner.shiroVisualTime * 5.9f + (ev.Id & 31) * 0.37f;
                        owner.SpawnShiroFxBurst(hitPos, rot, 0.74f, 0.20f, ShiroWeaponMeshes.FxModeImpactBurst, seed, warmTint: false, horizontal: true);
                        owner.PlayShiroSound("LiShuwen/K-UW-HitDuang", worldPos, unit, ref owner.shiroLastImpactSoundTime, 0.09f, 0.28f);
                        break;
                    }
                    case ShiroSwordBarrage.CueSwordClashLatch:
                    {
                        var rot = Quaternion.LookRotation(owner.ResolveShiroImpactDir(e, sb, hitPos, isHoming: false), Vector3.up);
                        float seed = owner.shiroVisualTime * 9.7f + (ev.Id & 31) * 0.49f;
                        owner.SpawnShiroFxBurst(hitPos, rot, 0.64f, 0.13f, ShiroWeaponMeshes.FxModeImpactBurst, seed, warmTint: false, horizontal: true);
                        owner.SpawnShiroFxBurst(hitPos, rot, 0.84f, 0.16f, ShiroWeaponMeshes.FxModeLaunchRing, seed + 1.1f, warmTint: false, horizontal: false);
                        owner.PlayShiroSound("Vespa/vespa_slash_2", worldPos, unit, ref owner.shiroLastClashSoundTime, 0.09f, 0.24f);
                        break;
                    }
                    case ShiroSwordBarrage.CueSelfOrbit:
                    case ShiroSwordBarrage.CueEnemyHoming:
                    case ShiroSwordBarrage.CueRouteSelected:
                        owner.PlayShiroSound("Masters/rin_f_gem", worldPos, unit, ref owner.shiroLastTraceSoundTime, 0.16f, 0.30f);
                        break;
                }
            }

            // 1:1 blade-plane alignment matching each FUC Nine Lives strike clip:
            // 0: 0197 dash rising-vertical cleave | 1,5: 0163 overhead downward chop | 2,6: 0149 rising sky uppercut | 3,7: 0168 wide horizontal cleave | 4: 0197 heavy diagonal cleave
            static readonly (float yaw, float pitch, float roll, bool crimson)[] NineLivesSlashAngles =
            {
                (   0f,   8f,   86f, true),
                (   0f,  -6f,  -88f, false),
                (  -8f,  14f,   74f, true),
                (   0f,   4f,    8f, false),
                (  -6f,  10f,  -30f, true),
                (   4f,  -6f,  -84f, false),
                (   8f,  14f,  106f, true),
                (   0f,  -4f,  172f, false),
            };

            static void HandleShiroRouteAbilityCue(UnitViews owner, MasterLoadoutView mv, Entry e, Unit unit, Ability ab, in SimEvent ev, bool own)
            {
                if (ev.Position != default && !owner.IsPointVisible(ev.Position)) return;
                var worldPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                var fxPos = worldPos + Vector3.up * ShiroWeaponHeight;
                var dir3 = ab is ShiroCaliburn cDir && cDir.AimDirection.LengthSquared() > 1e-4f
                    ? new Vector3(cDir.AimDirection.X, 0f, cDir.AimDirection.Y).normalized
                    : (e.Transform != null ? e.Transform.forward : Vector3.forward);
                var rot = Quaternion.LookRotation(dir3, Vector3.up);
                float seed = owner.shiroVisualTime * 9.3f + (ev.Id & 31) * 0.43f;

                if (ab is ShiroCaliburn cal)
                {
                    if (ev.SecondaryId == ShiroCaliburn.CueStrike)
                    {
                        // Pixel-locked linear golden wave synced 1:1 to Core ShiroCaliburn.WaveSpeed!
                        float waveMeters = cal.WaveLength * WorldScale.MetersPerUnit;
                        float travelDur = Mathf.Max(0.14f, (cal.WaveLength - 100f) / Mathf.Max(200f, cal.WaveSpeed)) + 0.05f;
                        owner.SpawnShiroMovingWave(fxPos + dir3 * 0.45f, fxPos + dir3 * waveMeters, rot, 1.18f, travelDur, ShiroGoldTint, seed);

                        // Vertical golden sword-cleave light arc sweeping straight down along Caliburn's blade plane.
                        owner.SpawnShiroFxBurst(fxPos + dir3 * 0.35f, rot * Quaternion.Euler(0f, 0f, 88f), 1.32f, 0.22f,
                            ShiroWeaponMeshes.FxModeNineLivesArc, seed + 0.8f, ShiroGoldTint, horizontal: false);
                        owner.SpawnShiroFxBurst(worldPos + Vector3.up * 0.10f, rot, 1.65f, 0.30f,
                            ShiroWeaponMeshes.FxModeLaunchRing, seed, ShiroGoldTint, horizontal: true);
                        // Subtle golden ground crack scar only (zero black-smoke Vespa MDX clutter).
                        owner.SpawnTimed(AbilityVisual.ShiroCaliburnCracksEffect, unit, -1, null, 0.95f, worldPos + dir3 * 0.8f + Vector3.up * 0.03f, rot, destroyImmediate: true);
                        owner.PlayShiroSound("Vespa/vespa_slash_2", worldPos, unit, ref owner.shiroLastClashSoundTime, 0.06f, 0.42f);
                        if (own) FollowCamera.Shake(6.0f, 0.20f);
                    }
                    else if (ev.SecondaryId == ShiroCaliburn.CueHit)
                    {
                        // Clean radiant gold impact star + tight shockwave ring right as the wave touches the enemy.
                        owner.SpawnShiroFxBurst(fxPos, rot, 1.38f, 0.24f, ShiroWeaponMeshes.FxModeImpactBurst, seed, ShiroGoldTint, horizontal: true);
                        owner.SpawnShiroFxBurst(worldPos + Vector3.up * 0.10f, rot, 1.28f, 0.22f, ShiroWeaponMeshes.FxModeLaunchRing, seed + 1.2f, ShiroGoldTint, horizontal: true);
                        owner.PlayShiroSound("Vespa/vespa_r_hit", worldPos, unit, ref owner.shiroLastImpactSoundTime, 0.07f, 0.36f);
                    }
                    else if (ev.SecondaryId == ShiroCaliburn.CueAvalonHeal)
                    {
                        owner.SpawnShiroFxBurst(worldPos + Vector3.up * 0.08f, Quaternion.identity, 1.55f, 0.44f, ShiroWeaponMeshes.FxModeTraceSeal, seed, ShiroGoldTint, horizontal: true);
                        owner.SpawnShiroFxBurst(worldPos + Vector3.up * 0.02f, Quaternion.identity, 1.10f, 0.36f, ShiroWeaponMeshes.FxModeAvalonDome, seed + 1.1f, ShiroGoldTint, horizontal: false);
                    }
                }
                else if (ab is ShiroAvalon)
                {
                    if (ev.SecondaryId == ShiroAvalon.CueActivate)
                    {
                        // Clean golden activation shockwave on ground — 3D golden Avalon Sanctuary dome blooms cleanly on hero!
                        owner.SpawnShiroFxBurst(worldPos + Vector3.up * 0.08f, Quaternion.identity, 2.05f, 0.40f, ShiroWeaponMeshes.FxModeLaunchRing, seed, ShiroGoldTint, horizontal: true);
                        owner.SpawnShiroFxBurst(worldPos + Vector3.up * 0.04f, Quaternion.identity, 1.25f, 0.32f, ShiroWeaponMeshes.FxModeAvalonDome, seed + 1.3f, new Color(1.0f, 0.94f, 0.62f, 1f), horizontal: false);
                        owner.PlayShiroSound("Masters/rin_f_gem", worldPos, unit, ref owner.shiroLastTraceSoundTime, 0.08f, 0.42f);
                    }
                    else if (ev.SecondaryId == ShiroAvalon.CueCounterPulse)
                    {
                        // Pure Fate Avalon counter-pulse: 3D golden spherical barrier shockwave expanding cleanly to CounterRadius (3.4m), zero sky lasers!
                        owner.SpawnShiroFxBurst(worldPos + Vector3.up * 0.04f, Quaternion.identity, 3.35f, 0.36f, ShiroWeaponMeshes.FxModeAvalonDome, seed, ShiroGoldTint, horizontal: false);
                        owner.SpawnShiroFxBurst(worldPos + Vector3.up * 0.12f, Quaternion.identity, 3.30f, 0.38f, ShiroWeaponMeshes.FxModeLaunchRing, seed + 1.1f, ShiroGoldTint, horizontal: true);
                        owner.SpawnShiroFxBurst(fxPos, Quaternion.identity, 1.85f, 0.26f, ShiroWeaponMeshes.FxModeImpactBurst, seed + 1.9f, new Color(1.0f, 0.94f, 0.60f, 1f), horizontal: true);
                        owner.PlayShiroSound("Vespa/vespa_r_hit", worldPos, unit, ref owner.shiroLastImpactSoundTime, 0.08f, 0.44f);
                        if (own) FollowCamera.Shake(8.5f, 0.24f);
                    }
                }
                else if (ab is ShiroNineLives nlAb)
                {
                    if (ev.SecondaryId == ShiroNineLives.CueDashStart)
                    {
                        mv.ShiroNineLivesSlashIdx = 0;
                        owner.SpawnShiroDarkBurst(fxPos, rot, 1.30f, 0.24f, ShiroWeaponMeshes.DarkModeSpatialRift, seed, ShiroNineLivesDarkTint, horizontal: false);
                        owner.SpawnShiroFxBurst(fxPos, rot, 1.25f, 0.22f, ShiroWeaponMeshes.FxModeLaunchRing, seed + 0.5f, ShiroCrimsonTint, horizontal: false);
                        owner.PlayShiroSound("Masters/rin_f_gem", worldPos, unit, ref owner.shiroLastTraceSoundTime, 0.08f, 0.34f);
                    }
                    else if (ev.SecondaryId == ShiroNineLives.CueSlash)
                    {
                        int idx = nlAb.SlashesDone % NineLivesSlashAngles.Length;
                        var spec = NineLivesSlashAngles[idx];
                        mv.ShiroNineLivesSlashIdx = idx + 1;
                        // Pivot curved BuildSlashArcMesh (outerR=1.48m along +Z) right at Shirou's swinging shoulder so the razor edge cuts dead-center through the enemy!
                        var casterPos = e.Transform != null ? e.Transform.position : worldPos - dir3 * 1.45f;
                        var slashOrigin = casterPos + Vector3.up * 1.06f;
                        var slashRot = rot * Quaternion.Euler(spec.pitch, spec.yaw, spec.roll);
                        var tint = spec.crimson ? ShiroCrimsonTint : ShiroSteelEmberTint;
                        // 2-layer anime Heaven's Feel slash: bold dark crimson-black sumi-e ink trail + razor glowing edge!
                        owner.SpawnShiroDarkBurst(slashOrigin, slashRot, 1.18f, 0.20f, ShiroWeaponMeshes.DarkModeSlashArc, seed, ShiroNineLivesDarkTint, horizontal: false);
                        owner.SpawnShiroFxBurst(slashOrigin, slashRot, 1.18f, 0.18f, ShiroWeaponMeshes.FxModeNineLivesArc, seed, tint, horizontal: false);
                        owner.SpawnShiroFxBurst(fxPos, rot * Quaternion.Euler(0f, spec.yaw * 1.2f, spec.roll * 0.4f), 0.88f, 0.14f,
                            ShiroWeaponMeshes.FxModeImpactBurst, seed + 1.1f, tint, horizontal: true);
                        owner.PlayShiroSound("Vespa/vespa_slash_2", worldPos, unit, ref owner.shiroLastClashSoundTime, 0.04f, 0.32f);
                    }
                    else if (ev.SecondaryId == ShiroNineLives.CueFinisher)
                    {
                        mv.ShiroNineLivesSlashIdx = 0;
                        // Colossal 9th leaping meteor overhead slam (0166):
                        // 1) Towering vertical downward sumi-e crimson-black cleave arc pivoting from Shirou straight down through the enemy to earth!
                        var casterPos = e.Transform != null ? e.Transform.position : worldPos - dir3 * 1.45f;
                        var cleaveOrigin = casterPos + Vector3.up * 1.18f;
                        var cleaveRotVert = rot * Quaternion.Euler(0f, 0f, -90f);
                        var cleaveRotCross = rot * Quaternion.Euler(14f, 0f, -14f);
                        owner.SpawnShiroDarkBurst(cleaveOrigin, cleaveRotVert, 1.38f, 0.34f, ShiroWeaponMeshes.DarkModeSlashArc, seed, ShiroNineLivesDarkTint, horizontal: false);
                        owner.SpawnShiroFxBurst(cleaveOrigin, cleaveRotVert, 1.38f, 0.30f, ShiroWeaponMeshes.FxModeNineLivesArc, seed, ShiroCrimsonTint, horizontal: false);
                        owner.SpawnShiroDarkBurst(cleaveOrigin, cleaveRotCross, 1.24f, 0.28f, ShiroWeaponMeshes.DarkModeSlashArc, seed + 1.3f, ShiroNineLivesDarkTint, horizontal: false);
                        owner.SpawnShiroFxBurst(cleaveOrigin, cleaveRotCross, 1.24f, 0.24f, ShiroWeaponMeshes.FxModeNineLivesArc, seed + 1.3f, ShiroSteelEmberTint, horizontal: false);

                        // 2) Crushing impact blowout aligned with knockback + crimson ground shockwave + fissure cracks!
                        owner.SpawnShiroDarkBurst(fxPos + dir3 * 0.35f, rot, 1.55f, 0.28f, ShiroWeaponMeshes.DarkModeSpatialRift, seed + 2.0f, ShiroNineLivesDarkTint, horizontal: false);
                        owner.SpawnShiroFxBurst(fxPos + dir3 * 0.35f, rot, 1.55f, 0.26f, ShiroWeaponMeshes.FxModePierceSlash, seed + 2.0f, ShiroCrimsonTint, horizontal: false);
                        owner.SpawnShiroFxBurst(fxPos, rot, 1.68f, 0.26f, ShiroWeaponMeshes.FxModeImpactBurst, seed + 2.7f, ShiroSteelEmberTint, horizontal: true);
                        owner.SpawnShiroFxBurst(worldPos + Vector3.up * 0.08f, rot, 2.20f, 0.32f, ShiroWeaponMeshes.FxModeLaunchRing, seed + 3.1f, ShiroCrimsonTint, horizontal: true);
                        var crackMdx = owner.SpawnTimed(AbilityVisual.ShiroNineLivesFinisherCrackEffect, unit, -1, null, 1.25f, worldPos + dir3 * 0.35f + Vector3.up * 0.05f, rot, destroyImmediate: true);
                        crackMdx?.SetUniformScale(0.56f);
                        owner.PlayShiroSound("LiShuwen/K-UW-HitDuang", worldPos, unit, ref owner.shiroLastImpactSoundTime, 0.05f, 0.46f);
                        if (own) FollowCamera.Shake(12f, 0.30f);
                    }
                }
                else if (ab is ShiroAzoth)
                {
                    bool dispelled = ev.SecondaryId == ShiroAzoth.CueDispelHit;
                    var stabDir = e.Transform != null ? (worldPos - e.Transform.position) : dir3;
                    stabDir.y = 0f;
                    var stabRot = stabDir.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(stabDir.normalized, Vector3.up) : rot;
                    var stabFwd = stabDir.sqrMagnitude > 1e-4f ? stabDir.normalized : dir3;
                    var stabMid = fxPos + stabFwd * 0.28f;

                    // 0) Tight downward amethyst plunge arc pivoting from Shirou's raised hand straight into the enemy's chest (never overshooting behind target!)
                    var casterPos = e.Transform != null ? e.Transform.position : worldPos - stabFwd * 0.96f;
                    var arcOrigin = casterPos + Vector3.up * 1.15f;
                    var arcRot = stabRot * Quaternion.Euler(0f, 0f, -90f);
                    owner.SpawnShiroDarkBurst(arcOrigin, arcRot, dispelled ? 0.82f : 0.74f, 0.22f, ShiroWeaponMeshes.DarkModeSlashArc, seed + 0.2f, ShiroAzothDarkTint, horizontal: false);
                    owner.SpawnShiroFxBurst(arcOrigin, arcRot, dispelled ? 0.82f : 0.74f, 0.20f, ShiroWeaponMeshes.FxModeNineLivesArc, seed + 0.2f, ShiroAzothAmethystTint, horizontal: false);

                    // 1) Surgical 2-layer Azoth chest pierce: obsidian-amethyst spatial rift + diamond-white through-needle & rear crystal spray!
                    owner.SpawnShiroDarkBurst(stabMid, stabRot, dispelled ? 1.56f : 1.34f, 0.30f, ShiroWeaponMeshes.DarkModeSpatialRift, seed, ShiroAzothDarkTint, horizontal: false);
                    owner.SpawnShiroFxBurst(stabMid, stabRot, dispelled ? 1.62f : 1.38f, 0.28f, ShiroWeaponMeshes.FxModeAzothPierce, seed, ShiroAzothAmethystTint, horizontal: false);

                    // Tight vertical shock ring perpendicular to dagger entry right at the chest
                    owner.SpawnShiroFxBurst(fxPos - stabFwd * 0.06f, stabRot, dispelled ? 1.24f : 0.98f, 0.20f, ShiroWeaponMeshes.FxModeLaunchRing, seed + 0.6f, ShiroCyanTint, horizontal: false);

                    if (dispelled)
                    {
                        // 2) Strong Dispel: snappy fracturing hexagonal mystic seal shattering into prismatic amethyst-cyan crystal shards!
                        //    (NO Avalon bubble dome — breaks immediately while the dagger is still embedded in the target's chest!)
                        owner.SpawnShiroDarkBurst(worldPos + Vector3.up * 0.08f, Quaternion.identity, 2.15f, 0.38f,
                            ShiroWeaponMeshes.DarkModeDispelFracture, seed + 1.0f, ShiroAzothDarkTint, horizontal: true);
                        owner.SpawnShiroFxBurst(worldPos + Vector3.up * 0.12f, Quaternion.identity, 2.22f, 0.38f,
                            ShiroWeaponMeshes.FxModeAzothDispelShatter, seed + 1.0f, ShiroAzothAmethystTint, horizontal: true);
                        // Elevated 3D oblique crystal shatter plane bursting cleanly around the torso from top-down camera!
                        var burstTilt = stabRot * Quaternion.Euler(48f, 18f, 0f);
                        owner.SpawnShiroDarkBurst(fxPos + Vector3.up * 0.06f, burstTilt, 1.72f, 0.32f,
                            ShiroWeaponMeshes.DarkModeDispelFracture, seed + 2.1f, ShiroAzothDarkTint, horizontal: false);
                        owner.SpawnShiroFxBurst(fxPos + Vector3.up * 0.06f, burstTilt, 1.80f, 0.32f,
                            ShiroWeaponMeshes.FxModeAzothDispelShatter, seed + 2.1f, ShiroCyanTint, horizontal: false);
                        if (own) FollowCamera.Shake(7.0f, 0.22f);
                    }
                    else
                    {
                        // Crisp non-dispel strike: subtle dark-violet impact accent on ground without crystal seal shatter
                        owner.SpawnShiroFxBurst(fxPos, stabRot, 1.05f, 0.20f, ShiroWeaponMeshes.FxModeImpactBurst, seed + 1.2f, ShiroAzothAmethystTint, horizontal: true);
                        owner.SpawnShiroFxBurst(worldPos + Vector3.up * 0.09f, Quaternion.identity, 1.20f, 0.24f, ShiroWeaponMeshes.FxModeLaunchRing, seed + 1.8f, ShiroArcaneTint, horizontal: true);
                    }
                    owner.PlayShiroSound("Vespa/vespa_r_hit", worldPos, unit, ref owner.shiroLastImpactSoundTime, 0.08f, 0.34f);
                    if (dispelled)
                        owner.PlayShiroSound("Masters/rin_f_gem", worldPos, unit, ref owner.shiroLastTraceSoundTime, 0.08f, 0.42f);
                }
            }
        }

        sealed class ShiroWeaponSlot
        {
            public GameObject Go;
            public Transform Transform;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public bool HasBlock;
        }

        static readonly Color ShiroCyanTint = new Color(0.22f, 0.96f, 0.96f, 1f);
        static readonly Color ShiroGoldTint = new Color(1.0f, 0.84f, 0.30f, 1f);
        static readonly Color ShiroCrimsonTint = new Color(1.0f, 0.14f, 0.10f, 1f);
        static readonly Color ShiroSteelEmberTint = new Color(1.0f, 0.54f, 0.32f, 1f);
        static readonly Color ShiroNineLivesDarkTint = new Color(0.14f, 0.015f, 0.025f, 0.92f);
        static readonly Color ShiroSteelGoldTint = new Color(1.0f, 0.84f, 0.46f, 1f);
        static readonly Color ShiroArcaneTint = new Color(0.58f, 0.40f, 1.0f, 1f);
        static readonly Color ShiroAzothAmethystTint = new Color(0.68f, 0.34f, 1.0f, 1f);
        static readonly Color ShiroAzothDarkTint = new Color(0.10f, 0.03f, 0.22f, 0.90f);

        struct ShiroFxBurst
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public float Age;
            public float Duration;
            public float Scale;
            public float Mode;
            public float Seed;
            public Color Tint;
            public bool Horizontal;
            public bool Dark;
        }

        struct ShiroMovingWave
        {
            public Vector3 StartPos;
            public Vector3 EndPos;
            public Quaternion Rotation;
            public float Age;
            public float Duration;
            public float Scale;
            public float Seed;
            public Color Tint;
            public int WakeRingsSpawned;
        }

        readonly List<ShiroWeaponSlot> shiroWeaponPool = new List<ShiroWeaponSlot>(64);
        readonly List<ShiroFxBurst> shiroFxBursts = new List<ShiroFxBurst>(48);
        readonly List<ShiroMovingWave> shiroMovingWaves = new List<ShiroMovingWave>(8);

        Mesh shiroPipeMesh;
        Mesh shiroSwordMesh;
        Mesh shiroFxQuadXY;
        Mesh shiroSpeedWakeMesh;
        Mesh shiroTraceMotesMesh;
        Mesh shiroClashSparksMesh;
        Mesh shiroImpactConeMesh;
        Mesh shiroCaliburnWaveMesh;
        Mesh shiroAvalonDomeMesh;
        Mesh shiroSlashArcMesh;
        Material shiroPipeMat;
        Material shiroSwordMat;
        Material shiroHomingSwordMat;
        Material shiroTraceFxMat;
        Material shiroDarkFxMat;
        MaterialPropertyBlock shiroPropBlock;
        const float ShiroSoundMinDist = 7f;
        const float ShiroSoundMaxDist = 42f;
        float shiroVisualTime;
        float shiroLastTraceSoundTime = -10f;
        float shiroLastImpactSoundTime = -10f;
        float shiroLastClashSoundTime = -10f;

        void PlayShiroSound(string clipPath, Vector3 worldPos, Unit unit, ref float lastTime, float minGap, float volumeScale)
        {
            if (shiroVisualTime - lastTime < minGap && shiroVisualTime >= lastTime) return;
            lastTime = shiroVisualTime;
            PlayPositionalSound(clipPath, worldPos, unit.TimeScale, unit.Id, volumeScale, ShiroSoundMinDist, ShiroSoundMaxDist);
        }

        Vector3 ResolveShiroImpactDir(Entry masterEntry, ShiroSwordBarrage sb, Vector3 hitPos, bool isHoming)
        {
            float bestDistSq = 20f;
            int bestIndex = -1;
            for (int i = 0; i < shiroProjHistory.Count; i++)
            {
                var tr = shiroProjHistory[i];
                if (tr.CueConsumed || tr.IsHoming != isHoming) continue;
                var delta = tr.Position - hitPos;
                delta.y = 0f;
                float d2 = delta.sqrMagnitude;
                if (d2 < bestDistSq) { bestDistSq = d2; bestIndex = i; }
            }
            if (bestIndex >= 0)
            {
                var tr = shiroProjHistory[bestIndex];
                tr.CueConsumed = true;
                shiroProjHistory[bestIndex] = tr;
                if (tr.Direction.sqrMagnitude > 1e-4f) return tr.Direction.normalized;
            }

            var latched = sb.LatchedSwords;
            if (!isHoming && latched.Count > 0)
            {
                var last = latched[latched.Count - 1];
                return new Vector3(Mathf.Cos(last.PushAngle), 0f, Mathf.Sin(last.PushAngle)).normalized;
            }
            if (masterEntry?.Transform != null)
            {
                var fromMaster = hitPos - masterEntry.Transform.position;
                fromMaster.y = 0f;
                if (fromMaster.sqrMagnitude > 1e-4f) return fromMaster.normalized;
                var fwd = masterEntry.Transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 1e-4f) return fwd.normalized;
            }
            return Vector3.forward;
        }

        void SpawnShiroFxBurst(Vector3 pos, Quaternion rot, float scale, float duration, float mode, float seed, bool warmTint, bool horizontal) =>
            SpawnShiroFxBurst(pos, rot, scale, duration, mode, seed,
                warmTint ? ShiroSteelGoldTint : ShiroCyanTint, horizontal);

        void SpawnShiroFxBurst(Vector3 pos, Quaternion rot, float scale, float duration, float mode, float seed, Color tint, bool horizontal)
        {
            if (shiroFxBursts.Count >= 64) shiroFxBursts.RemoveAt(0);
            shiroFxBursts.Add(new ShiroFxBurst
            {
                Position = pos,
                Rotation = rot,
                Age = 0f,
                Duration = duration,
                Scale = scale,
                Mode = mode,
                Seed = seed,
                Tint = tint,
                Horizontal = horizontal,
                Dark = false,
            });
        }

        void SpawnShiroDarkBurst(Vector3 pos, Quaternion rot, float scale, float duration, float mode, float seed, Color tint, bool horizontal)
        {
            if (shiroFxBursts.Count >= 64) shiroFxBursts.RemoveAt(0);
            shiroFxBursts.Add(new ShiroFxBurst
            {
                Position = pos,
                Rotation = rot,
                Age = 0f,
                Duration = duration,
                Scale = scale,
                Mode = mode,
                Seed = seed,
                Tint = tint,
                Horizontal = horizontal,
                Dark = true,
            });
        }

        void SpawnShiroMovingWave(Vector3 startPos, Vector3 endPos, Quaternion rot, float scale, float duration, Color tint, float seed)
        {
            if (shiroMovingWaves.Count >= 8) shiroMovingWaves.RemoveAt(0);
            shiroMovingWaves.Add(new ShiroMovingWave
            {
                StartPos = startPos,
                EndPos = endPos,
                Rotation = rot,
                Age = 0f,
                Duration = Mathf.Max(0.05f, duration),
                Scale = scale,
                Seed = seed,
                Tint = tint,
            });
        }

        void StepAndDrawShiroFxBursts(bool worldPaused, ref int used)
        {
            if (shiroFxBursts.Count == 0 && shiroMovingWaves.Count == 0) return;
            EnsureShiroWeaponAssets();

            for (int i = shiroMovingWaves.Count - 1; i >= 0; i--)
            {
                var w = shiroMovingWaves[i];
                if (!worldPaused) w.Age += frameDt;
                if (w.Age >= w.Duration)
                {
                    shiroMovingWaves.RemoveAt(i);
                    continue;
                }
                float u = Mathf.Clamp01(w.Age / w.Duration);
                // Strictly linear wave front travel so visual crescent matches Core ShiroCaliburn.WaveProgress 1:1!
                var pos = Vector3.Lerp(w.StartPos, w.EndPos, u);
                float alpha = (1f - Mathf.SmoothStep(0.76f, 1f, u)) * 0.96f;
                float scale = w.Scale * Mathf.Lerp(0.92f, 1.18f, u);
                var col = new Color(w.Tint.r, w.Tint.g, w.Tint.b, alpha);
                PlaceShiroShaderFx(ref used, shiroCaliburnWaveMesh, pos, w.Rotation, scale,
                    ShiroWeaponMeshes.FxModeCaliburnWave, u, w.Seed, col);

                int targetRings = Mathf.FloorToInt(u * 3f);
                if (!worldPaused && targetRings > w.WakeRingsSpawned && w.WakeRingsSpawned < 2)
                {
                    w.WakeRingsSpawned++;
                    SpawnShiroFxBurst(pos - Vector3.up * 0.86f, w.Rotation, 1.05f + w.WakeRingsSpawned * 0.12f, 0.22f,
                        ShiroWeaponMeshes.FxModeLaunchRing, w.Seed + w.WakeRingsSpawned * 1.1f, w.Tint, horizontal: true);
                }
                shiroMovingWaves[i] = w;
            }

            for (int i = shiroFxBursts.Count - 1; i >= 0; i--)
            {
                var b = shiroFxBursts[i];
                if (!worldPaused) b.Age += frameDt;
                if (b.Age >= b.Duration)
                {
                    shiroFxBursts.RemoveAt(i);
                    continue;
                }
                shiroFxBursts[i] = b;

                float u = Mathf.Clamp01(b.Age / b.Duration);
                float easeOut = 1f - (1f - u) * (1f - u);

                if (b.Dark)
                {
                    if (b.Mode < 0.5f)
                    {
                        // Heavy sumi-e dark crimson-black blade slash arc underlay (Nine Lives)
                        PlaceShiroShaderFxWithMat(ref used, shiroDarkFxMat, shiroSlashArcMesh, b.Position, b.Rotation,
                            Vector3.one * (b.Scale * Mathf.Lerp(0.92f, 1.14f, easeOut)), b.Mode, u, b.Seed, b.Tint);
                    }
                    else if (b.Mode < 1.5f)
                    {
                        // Obsidian-amethyst / dark crimson spatial rift pierce underlay (Azoth / Nine Lives 9th)
                        PlaceShiroShaderFxWithMat(ref used, shiroDarkFxMat, shiroImpactConeMesh, b.Position, b.Rotation,
                            Vector3.one * b.Scale, b.Mode, u, b.Seed, b.Tint);
                    }
                    else
                    {
                        // Dark-indigo fractured dispel seal & shadow shard underlay (Azoth Strong Dispel)
                        var rotD = b.Horizontal ? Quaternion.Euler(90f, b.Seed * 35f, 0f) : b.Rotation;
                        PlaceShiroShaderFxWithMat(ref used, shiroDarkFxMat, shiroFxQuadXY, b.Position, rotD,
                            Vector3.one * (b.Scale * Mathf.Lerp(0.84f, 1.18f, easeOut)), b.Mode, u, b.Seed, b.Tint);
                    }
                    continue;
                }

                if (b.Mode < 0.5f)
                {
                    float alpha = u < 0.18f ? (u / 0.18f) : Mathf.Pow(1f - (u - 0.18f) / 0.82f, 1.5f);
                    float scale = b.Scale * Mathf.Lerp(0.45f, 1.12f, easeOut);
                    var col = new Color(b.Tint.r, b.Tint.g, b.Tint.b, alpha * 0.88f);
                    var sealRot = b.Horizontal
                        ? Quaternion.Euler(90f, b.Age * 45f, 0f)
                        : b.Rotation * Quaternion.Euler(0f, 0f, b.Age * 90f);
                    PlaceShiroShaderFx(ref used, shiroFxQuadXY, b.Position, sealRot, scale, b.Mode, u, b.Seed, col);
                }
                else if (b.Mode < 1.5f)
                {
                    float alpha = (1f - u) * 0.90f;
                    var col = new Color(b.Tint.r, b.Tint.g, b.Tint.b, alpha);
                    var ringRot = b.Horizontal ? Quaternion.Euler(90f, b.Seed * 40f, 0f) : b.Rotation;
                    PlaceShiroShaderFx(ref used, shiroFxQuadXY, b.Position, ringRot, b.Scale * Mathf.Lerp(0.70f, 1.32f, easeOut), b.Mode, u, b.Seed, col);
                }
                else if (b.Mode < 5.5f)
                {
                    float alpha = (1f - u * 0.88f) * 0.92f;
                    var col = new Color(b.Tint.r, b.Tint.g, b.Tint.b, alpha);
                    var burstRot = b.Horizontal ? Quaternion.Euler(90f, b.Seed * 40f, 0f) : b.Rotation;
                    PlaceShiroShaderFx(ref used, shiroFxQuadXY, b.Position, burstRot, b.Scale * Mathf.Lerp(0.80f, 1.20f, easeOut), b.Mode, u, b.Seed, col);
                }
                else if (b.Mode < 6.5f)
                {
                    float alpha = (1f - u * 0.86f) * 0.94f;
                    var col = new Color(b.Tint.r, b.Tint.g, b.Tint.b, alpha);
                    PlaceShiroShaderFx(ref used, shiroImpactConeMesh, b.Position, b.Rotation, b.Scale, b.Mode, u, b.Seed, col);
                }
                else if (b.Mode < 8.5f)
                {
                    // 3D expanding sanctuary / counter-pulse dome shell (graceful hemisphere, never stretched vertically)
                    float domeScale = Mathf.Lerp(b.Scale * 0.38f, b.Scale, easeOut);
                    float yScale = Mathf.Min(domeScale, 1.65f + (domeScale - 1.65f) * 0.35f);
                    var col = new Color(b.Tint.r, b.Tint.g, b.Tint.b, 0.95f);
                    PlaceShiroShaderFxScale3(ref used, shiroAvalonDomeMesh, b.Position,
                        Quaternion.Euler(0f, b.Age * 90f + b.Seed * 35f, 0f), new Vector3(domeScale, yScale, domeScale), b.Mode, u, b.Seed, col);
                }
                else if (b.Mode < 9.5f)
                {
                    // Swept 3D anime crescent blade slash ribbon (Nine Lives / Caliburn vertical arc)
                    var col = new Color(b.Tint.r, b.Tint.g, b.Tint.b, 0.96f);
                    PlaceShiroShaderFx(ref used, shiroSlashArcMesh, b.Position, b.Rotation,
                        b.Scale * Mathf.Lerp(0.92f, 1.12f, easeOut), b.Mode, u, b.Seed, col);
                }
                else if (b.Mode < 10.5f)
                {
                    // Azoth surgical through-pierce needle, diamond gem-star & rear crystal spray
                    var col = new Color(b.Tint.r, b.Tint.g, b.Tint.b, 0.98f);
                    PlaceShiroShaderFx(ref used, shiroImpactConeMesh, b.Position, b.Rotation, b.Scale, b.Mode, u, b.Seed, col);
                }
                else
                {
                    // Azoth Strong Dispel fracturing hexagonal seal & flying prismatic crystal shards
                    var rotS = b.Horizontal ? Quaternion.Euler(90f, b.Seed * 35f, 0f) : b.Rotation;
                    var col = new Color(b.Tint.r, b.Tint.g, b.Tint.b, 0.96f);
                    PlaceShiroShaderFx(ref used, shiroFxQuadXY, b.Position, rotS,
                        b.Scale * Mathf.Lerp(0.84f, 1.18f, easeOut), b.Mode, u, b.Seed, col);
                }
            }
        }

        void PlaceShiroSpeedWake(ref int used, Vector3 pos, Quaternion rot, float scale, bool warmTint, float thrustPulse, float seed, float alphaScale = 1f)
        {
            float baseAlpha = Mathf.Lerp(0.46f, 0.68f, Mathf.Clamp01(thrustPulse * 0.65f)) * alphaScale;
            var col = warmTint
                ? new Color(1.0f, 0.76f, 0.28f, baseAlpha)
                : new Color(0.22f, 0.92f, 1.0f, baseAlpha);
            PlaceShiroShaderFx(ref used, shiroSpeedWakeMesh, pos, rot, scale,
                ShiroWeaponMeshes.FxModeSpeedWake, thrustPulse, seed, col);
        }

        void PlaceShiroShaderFx(ref int used, Mesh mesh, Vector3 pos, Quaternion rot, float scale, float mode, float progress, float seed, Color color) =>
            PlaceShiroShaderFxWithMat(ref used, shiroTraceFxMat, mesh, pos, rot, Vector3.one * scale, mode, progress, seed, color);

        void PlaceShiroShaderFxScale3(ref int used, Mesh mesh, Vector3 pos, Quaternion rot, Vector3 scale, float mode, float progress, float seed, Color color) =>
            PlaceShiroShaderFxWithMat(ref used, shiroTraceFxMat, mesh, pos, rot, scale, mode, progress, seed, color);

        void PlaceShiroShaderFxWithMat(ref int used, Material mat, Mesh mesh, Vector3 pos, Quaternion rot, Vector3 scale, float mode, float progress, float seed, Color color)
        {
            if (color.a <= 0.01f || mat == null) return;
            var slot = AcquireShiroSlot(ref used);
            if (slot.Filter.sharedMesh != mesh) slot.Filter.sharedMesh = mesh;
            if (slot.Renderer.sharedMaterial != mat) slot.Renderer.sharedMaterial = mat;
            shiroPropBlock ??= new MaterialPropertyBlock();
            shiroPropBlock.Clear();
            shiroPropBlock.SetColor(ShiroWeaponMeshes.IdColor, color);
            shiroPropBlock.SetFloat(ShiroWeaponMeshes.IdMode, mode);
            shiroPropBlock.SetFloat(ShiroWeaponMeshes.IdProgress, progress);
            shiroPropBlock.SetFloat(ShiroWeaponMeshes.IdSeed, seed);
            slot.Renderer.SetPropertyBlock(shiroPropBlock);
            slot.HasBlock = true;
            slot.Transform.SetPositionAndRotation(pos, rot);
            slot.Transform.localScale = scale;
            if (!slot.Go.activeSelf) slot.Go.SetActive(true);
        }

        ShiroWeaponSlot AcquireShiroSlot(ref int used)
        {
            if (used < shiroWeaponPool.Count) return shiroWeaponPool[used++];
            var go = new GameObject("ShiroProjectedWeapon") { hideFlags = HideFlags.DontSave };
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var slot = new ShiroWeaponSlot { Go = go, Transform = go.transform, Filter = mf, Renderer = mr };
            shiroWeaponPool.Add(slot);
            used++;
            return slot;
        }

        void PlaceShiroWeapon(ref int used, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, float scale, float materializeProgress = 1f)
        {
            var slot = AcquireShiroSlot(ref used);
            if (slot.Filter.sharedMesh != mesh) slot.Filter.sharedMesh = mesh;
            if (slot.Renderer.sharedMaterial != mat) slot.Renderer.sharedMaterial = mat;
            if (materializeProgress < 0.999f || materializeProgress > 1.001f)
            {
                shiroPropBlock ??= new MaterialPropertyBlock();
                shiroPropBlock.Clear();
                shiroPropBlock.SetFloat(ShiroWeaponMeshes.IdProgress, materializeProgress);
                slot.Renderer.SetPropertyBlock(shiroPropBlock);
                slot.HasBlock = true;
            }
            else if (slot.HasBlock)
            {
                slot.Renderer.SetPropertyBlock(null);
                slot.HasBlock = false;
            }
            slot.Transform.SetPositionAndRotation(pos, rot);
            slot.Transform.localScale = Vector3.one * scale;
            if (!slot.Go.activeSelf) slot.Go.SetActive(true);
        }

        void HideShiroWorldVisuals()
        {
            shiroFxBursts.Clear();
            shiroMovingWaves.Clear();
            shiroProjHistory.Clear();
            shiroSeenProjIds.Clear();
            shiroLatchVisuals.Clear();
            shiroLastTraceSoundTime = -10f;
            shiroLastImpactSoundTime = -10f;
            shiroLastClashSoundTime = -10f;
            for (int i = 0; i < shiroWeaponPool.Count; i++)
                if (shiroWeaponPool[i].Go != null && shiroWeaponPool[i].Go.activeSelf)
                    shiroWeaponPool[i].Go.SetActive(false);
        }

        void DisposeShiroWorldVisuals()
        {
            HideShiroWorldVisuals();
            for (int i = 0; i < shiroWeaponPool.Count; i++)
                if (shiroWeaponPool[i].Go != null) Destroy(shiroWeaponPool[i].Go);
            shiroWeaponPool.Clear();
            if (shiroPipeMesh != null) { Destroy(shiroPipeMesh); shiroPipeMesh = null; }
            if (shiroSwordMesh != null) { Destroy(shiroSwordMesh); shiroSwordMesh = null; }
            if (shiroFxQuadXY != null) { Destroy(shiroFxQuadXY); shiroFxQuadXY = null; }
            if (shiroSpeedWakeMesh != null) { Destroy(shiroSpeedWakeMesh); shiroSpeedWakeMesh = null; }
            if (shiroTraceMotesMesh != null) { Destroy(shiroTraceMotesMesh); shiroTraceMotesMesh = null; }
            if (shiroClashSparksMesh != null) { Destroy(shiroClashSparksMesh); shiroClashSparksMesh = null; }
            if (shiroImpactConeMesh != null) { Destroy(shiroImpactConeMesh); shiroImpactConeMesh = null; }
            if (shiroCaliburnWaveMesh != null) { Destroy(shiroCaliburnWaveMesh); shiroCaliburnWaveMesh = null; }
            if (shiroAvalonDomeMesh != null) { Destroy(shiroAvalonDomeMesh); shiroAvalonDomeMesh = null; }
            if (shiroSlashArcMesh != null) { Destroy(shiroSlashArcMesh); shiroSlashArcMesh = null; }
            if (shiroPipeMat != null) { Destroy(shiroPipeMat); shiroPipeMat = null; }
            if (shiroSwordMat != null) { Destroy(shiroSwordMat); shiroSwordMat = null; }
            if (shiroHomingSwordMat != null) { Destroy(shiroHomingSwordMat); shiroHomingSwordMat = null; }
            if (shiroTraceFxMat != null) { Destroy(shiroTraceFxMat); shiroTraceFxMat = null; }
            if (shiroDarkFxMat != null) { Destroy(shiroDarkFxMat); shiroDarkFxMat = null; }
        }

        void EnsureShiroWeaponAssets()
        {
            if (shiroPipeMesh == null) shiroPipeMesh = ShiroWeaponMeshes.BuildPipeMesh();
            if (shiroSwordMesh == null) shiroSwordMesh = ShiroWeaponMeshes.BuildSwordMesh();
            if (shiroFxQuadXY == null) shiroFxQuadXY = ShiroWeaponMeshes.BuildUnitQuadXY(0.75f);
            if (shiroSpeedWakeMesh == null) shiroSpeedWakeMesh = ShiroWeaponMeshes.BuildCrossedBladeQuad("ShiroSpeedWakeQuad", 0.19f, -1.75f, 0.72f);
            if (shiroTraceMotesMesh == null) shiroTraceMotesMesh = ShiroWeaponMeshes.BuildCrossedBladeQuad("ShiroTraceMotesQuad", 0.42f, -0.68f, 1.16f);
            // Tip-anchored braking bow-shock & sparks (tip z=1.08 sits at uv.y=0.891): cone & sparks stream strictly backward off the tip.
            if (shiroClashSparksMesh == null) shiroClashSparksMesh = ShiroWeaponMeshes.BuildCrossedBladeQuad("ShiroClashSparksQuad", 0.78f, -0.55f, 1.28f);
            if (shiroImpactConeMesh == null) shiroImpactConeMesh = ShiroWeaponMeshes.BuildCrossedBladeQuad("ShiroImpactConeQuad", 0.72f, -1.05f, 0.95f);
            if (shiroCaliburnWaveMesh == null) shiroCaliburnWaveMesh = ShiroWeaponMeshes.BuildCaliburnWaveQuad();
            if (shiroAvalonDomeMesh == null) shiroAvalonDomeMesh = ShiroWeaponMeshes.BuildAvalonDomeMesh();
            if (shiroSlashArcMesh == null) shiroSlashArcMesh = ShiroWeaponMeshes.BuildSlashArcMesh();
            if (shiroPipeMat == null)
                shiroPipeMat = ShiroWeaponMeshes.CreateWeaponMaterial("ShiroPipeMat",
                    new Color(0.58f, 0.63f, 0.70f), new Color(0.32f, 0.36f, 0.42f),
                    new Color(0.08f, 0.20f, 0.28f), new Color(0.12f, 0.96f, 0.88f));
            if (shiroSwordMat == null)
                shiroSwordMat = ShiroWeaponMeshes.CreateWeaponMaterial("ShiroSwordMat",
                    new Color(0.76f, 0.84f, 0.94f), new Color(0.28f, 0.38f, 0.54f),
                    new Color(0.12f, 0.46f, 0.76f), new Color(0.10f, 0.96f, 0.88f));
            if (shiroHomingSwordMat == null)
                shiroHomingSwordMat = ShiroWeaponMeshes.CreateWeaponMaterial("ShiroHomingSwordMat",
                    new Color(0.88f, 0.84f, 0.76f), new Color(0.76f, 0.52f, 0.18f),
                    new Color(0.78f, 0.44f, 0.12f), new Color(0.24f, 0.98f, 0.86f));
            if (shiroTraceFxMat == null)
                shiroTraceFxMat = ShiroWeaponMeshes.CreateTraceFxMaterial();
            if (shiroDarkFxMat == null)
                shiroDarkFxMat = ShiroWeaponMeshes.CreateDarkFxMaterial();
        }
    }
}
