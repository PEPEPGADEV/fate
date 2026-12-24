using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        struct ShiroProjTrack
        {
            public int Id;
            public Vector3 Position;
            public Vector3 DrawPos;
            public Quaternion Rotation;
            public Vector3 Direction;
            public float LastSeenTime;
            public bool IsHoming;
            public bool CueConsumed;
            public bool LatchConsumed;
        }

        readonly struct ShiroLatchKey : IEquatable<ShiroLatchKey>
        {
            public readonly int MasterId, AttackId, TargetUnitId, ProjectileId, OxQ, OyQ, AngQ;

            public ShiroLatchKey(int masterId, in ShiroLatchedSword ls)
            {
                MasterId = masterId;
                AttackId = ls.AttackId;
                TargetUnitId = ls.TargetUnitId;
                ProjectileId = ls.ProjectileId;
                OxQ = Mathf.RoundToInt(ls.OffsetX * 2f);
                OyQ = Mathf.RoundToInt(ls.OffsetY * 2f);
                AngQ = Mathf.RoundToInt(ls.PushAngle * 50f);
            }

            public bool Equals(ShiroLatchKey o) =>
                MasterId == o.MasterId && AttackId == o.AttackId && TargetUnitId == o.TargetUnitId
                && ProjectileId == o.ProjectileId && OxQ == o.OxQ && OyQ == o.OyQ && AngQ == o.AngQ;

            public override bool Equals(object obj) => obj is ShiroLatchKey o && Equals(o);

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = MasterId;
                    h = (h * 397) ^ AttackId;
                    h = (h * 397) ^ TargetUnitId;
                    h = (h * 397) ^ ProjectileId;
                    h = (h * 397) ^ OxQ;
                    h = (h * 397) ^ OyQ;
                    h = (h * 397) ^ AngQ;
                    return h;
                }
            }
        }

        struct ShiroLatchVisual
        {
            public Vector3 StartOffset;
            public Quaternion StartRot;
            public float BlendElapsed;
            public float LatchAge;
            public float Seed;
            public Vector3 LastTipPos;
            public Quaternion LastRot;
            public bool FromHoming;
            public bool Seen;
        }

        const float ShiroSealDuration = 0.24f;
        const float ShiroLaunchRingDuration = 0.19f;
        const float ShiroHomingMaterializeDuration = 0.20f;
        const float ShiroLatchBlendDuration = 0.045f;
        const float ShiroSwordScale = 1.12f;
        const float ShiroPipeScale = 1.05f;
        // Shift rendered flying/materializing weapons back along -forward so the 3D tip (+1.21 m sword / +0.63 m pipe)
        // aligns with ForwardRadius (0.26 m sword / 0.36 m pipe) while keeping CollisionRadius >= ForwardRadius.
        const float ShiroSwordVisualBackOffset = 0.96f;
        const float ShiroPipeVisualBackOffset = 0.26f;
        const float ShiroWeaponHeight = 1.02f;

        readonly List<ShiroProjTrack> shiroProjHistory = new List<ShiroProjTrack>(24);
        readonly HashSet<int> shiroSeenProjIds = new HashSet<int>();
        readonly HashSet<int> shiroLiveProjIds = new HashSet<int>();
        readonly List<int> shiroDeadProjIds = new List<int>(8);
        readonly HashSet<byte> shiroLiveMatSeqs = new HashSet<byte>();
        readonly Dictionary<ShiroLatchKey, ShiroLatchVisual> shiroLatchVisuals = new Dictionary<ShiroLatchKey, ShiroLatchVisual>(16);
        readonly List<ShiroLatchKey> shiroLatchKeyScratch = new List<ShiroLatchKey>(16);

        bool ShowShiroMaster(Entry e, MasterLoadoutView mv, Simulation drawnWorld, Unit unit, bool hidden)
        {
            var sp = ShiroProjection.Of(unit);
            var sb = ShiroSwordBarrage.Of(unit);
            if (sp == null && sb == null) return false;

            if ((!mv.HandSearched || mv.ShiroRootY == null) && e.Transform != null)
            {
                mv.HandSearched = true;
                mv.Hand = null;
                mv.ShiroLeftHand = null;
                mv.ShiroWeaponLeft = null;
                mv.ShiroRootY = null;
                mv.ShiroRootX = null;
                mv.ShiroHasRootYRestRot = false;
                foreach (var at in e.Transform.GetComponentsInChildren<Transform>(true))
                {
                    if (at.name == "attach_hand") mv.Hand = at;
                    else if (at.name == "L_hand") mv.ShiroLeftHand = at;
                    else if (at.name == "w_151L") mv.ShiroWeaponLeft = at;
                    else if (at.name == "Y" && at.parent != null && at.parent.name == "RootNode")
                    {
                        mv.ShiroRootY = at;
                        mv.ShiroRootYRestRot = at.localRotation;
                        mv.ShiroHasRootYRestRot = true;
                    }
                    else if (at.name == "X" && at.parent != null && at.parent.name == "Y") mv.ShiroRootX = at;
                }
            }

            var cal = ShiroCaliburn.Of(unit);
            var nl = ShiroNineLives.Of(unit);
            var az = ShiroAzoth.Of(unit);

            bool activeCaliburn = !hidden && unit.MasterState == MasterState.Active && cal != null && unit.Casting == cal;
            bool activeNineLives = !hidden && unit.MasterState == MasterState.Active && nl != null && (unit.Casting == nl || nl.IsActiveSequence);
            bool activeAzoth = !hidden && unit.MasterState == MasterState.Active && az != null && unit.Casting == az;

            if (activeCaliburn || activeNineLives || activeAzoth)
            {
                if (mv.ShiroCastFx != null) { mv.ShiroCastFx.Stop(); mv.ShiroCastFx = null; }
                mv.ShiroRouteLingerTime = 0f;

                if (activeCaliburn)
                {
                    float castDur = Mathf.Max(0.05f, cal.CastTimeFor(unit));
                    float p = Mathf.Clamp01(1f - unit.CastRemaining / castDur);
                    // Trim dead pre-summon frames (0..21): materialize Caliburn at f=25, leap & swing through exact impact at f=38.0!
                    float clipTime = Mathf.Lerp(22f / 60f, 38.0f / 60f, p);
                    PlayShiroPose(e, "caliburn", clipTime);
                    mv.ApplyRouteRootOffset(e);
                    if (clipTime >= 25f / 60f && !mv.ShiroProjSealFired)
                    {
                        mv.ShiroProjSealFired = true;
                        var sealPos = mv.Hand != null ? mv.Hand.position : e.Transform.position + Vector3.up * 1.1f;
                        SpawnShiroFxBurst(sealPos, e.Transform.rotation, 0.92f, 0.30f, ShiroWeaponMeshes.FxModeTraceSeal,
                            shiroVisualTime * 7f, ShiroGoldTint, horizontal: false);
                        PlayShiroSound("Masters/rin_f_gem", sealPos, unit, ref shiroLastTraceSoundTime, 0.12f, 0.28f);
                    }
                    return true;
                }

                if (activeNineLives)
                {
                    string nlClip = "nine_lives";
                    float clipTime;
                    if (unit.Casting == nl)
                    {
                        float castDur = Mathf.Max(0.05f, nl.CastTimeFor(unit));
                        float p = Mathf.Clamp01(1f - unit.CastRemaining / castDur);
                        // Skip static FUC super-freeze (f=26..51): project Berserker's axe at f=23, then immediately coil & brace (f=52..70).
                        clipTime = p < 0.28f
                            ? Mathf.Lerp(17f / 60f, 25f / 60f, p / 0.28f)
                            : Mathf.Lerp(51f / 60f, 69f / 60f, (p - 0.28f) / 0.72f);
                        if (clipTime >= 22f / 60f && !mv.ShiroProjSealFired)
                        {
                            mv.ShiroProjSealFired = true;
                            var sealPos = mv.ShiroLeftHand != null ? mv.ShiroLeftHand.position : e.Transform.position + Vector3.up * 1.65f;
                            SpawnShiroFxBurst(sealPos, e.Transform.rotation, 1.18f, 0.34f, ShiroWeaponMeshes.FxModeTraceSeal,
                                shiroVisualTime * 7f, ShiroCrimsonTint, horizontal: false);
                            PlayShiroSound("Masters/rin_f_gem", sealPos, unit, ref shiroLastTraceSoundTime, 0.12f, 0.32f);
                        }
                    }
                    else if (nl.Phase == ShiroNineLives.StrikePhase.Dashing)
                    {
                        var enemy = drawnWorld?.GetUnit(nl.TargetUnitId);
                        float remDist = enemy != null
                            ? Mathf.Max(0f, System.Numerics.Vector2.Distance(unit.Position, enemy.Position) - nl.DashStopDistance)
                            : 0f;
                        float dp = nl.DashStartDistance > 1f
                            ? Mathf.Clamp01(1f - remDist / nl.DashStartDistance)
                            : Mathf.Clamp01(1f - nl.PhaseTimer / Mathf.Max(0.05f, nl.DashMaxDuration));
                        // Explosive forward lunge priming the giant axe right up to the entry cleave
                        clipTime = Mathf.Lerp(69f / 60f, 73.5f / 60f, dp);
                    }
                    else if (nl.Phase == ShiroNineLives.StrikePhase.Flurry)
                    {
                        // Real FUC full-body heavy strikes on w_151L synced 1:1 to Core SlashImpactFraction (0.58):
                        // 0..0.58 accelerates blade straight through target chest; 0.58..1.00 renders clean follow-through during hit-flash!
                        int k = nl.SlashesDone;
                        float slashP = Mathf.Clamp01(1f - nl.PhaseTimer / Mathf.Max(0.02f, nl.SlashInterval));
                        const float hitF = ShiroNineLives.SlashImpactFraction;
                        float f0, fHit, fEnd;
                        switch (k % 8)
                        {
                            case 0:  nlClip = "nine_lives";  f0 = 73.5f;  fHit = 76.5f;  fEnd = 81.0f;  break; // Flying dash cleave
                            case 1:
                            case 5:  nlClip = "nl_chop";     f0 = 5.0f;   fHit = 14.0f;  fEnd = 19.0f;  break; // Towering overhead downward chop (0163)
                            case 2:
                            case 6:  nlClip = "nl_uppercut"; f0 = 3.0f;   fHit = 7.5f;   fEnd = 13.0f;  break; // Explosive skyward uppercut cleave (0149)
                            case 3:
                            case 7:  nlClip = "nl_cleave";   f0 = 15.0f;  fHit = 31.2f;  fEnd = 34.0f;  break; // Wide heavy horizontal cleave (0168)
                            default: nlClip = "nine_lives";  f0 = 124.0f; fHit = 132.0f; fEnd = 137.0f; break; // Heavy diagonal torso cleave (0197)
                        }
                        clipTime = slashP <= hitF
                            ? Mathf.Lerp(f0 / 60f, fHit / 60f, slashP / hitF)
                            : Mathf.Lerp(fHit / 60f, fEnd / 60f, (slashP - hitF) / (1f - hitF));
                    }
                    else
                    {
                        // FinisherWait: authentic FUC leaping meteor overhead slam (0166) landing dead-center through target at f=11.0!
                        nlClip = "nl_slam";
                        float fp = Mathf.Clamp01(1f - nl.PhaseTimer / Mathf.Max(0.02f, nl.FinisherDelay));
                        clipTime = fp < 0.65f
                            ? Mathf.Lerp(3.0f / 60f, 8.5f / 60f, fp / 0.65f)
                            : Mathf.Lerp(8.5f / 60f, 11.0f / 60f, (fp - 0.65f) / 0.35f);
                    }
                    PlayShiroPose(e, nlClip, clipTime);
                    mv.ApplyRouteRootOffset(e);
                    return true;
                }

                // activeAzoth: clean upright FUC overhead dagger raise -> pinpoint chest pierce (0163, f=3..14.5), zero grapple freeze!
                {
                    float castDur = Mathf.Max(0.05f, az.CastTimeFor(unit));
                    float p = Mathf.Clamp01(1f - unit.CastRemaining / castDur);
                    float clipTime = p < 0.72f
                        ? Mathf.Lerp(3.0f / 60f, 11.0f / 60f, p / 0.72f)
                        : Mathf.Lerp(11.0f / 60f, 14.5f / 60f, (p - 0.72f) / 0.28f);
                    PlayShiroPose(e, "azoth_strike", clipTime);
                    mv.ApplyRouteRootOffset(e);
                    if (!mv.ShiroProjSealFired)
                    {
                        mv.ShiroProjSealFired = true;
                        var stepPos = e.Transform.position + Vector3.up * 0.92f;
                        SpawnShiroDarkBurst(stepPos, e.Transform.rotation, 0.95f, 0.24f, ShiroWeaponMeshes.DarkModeSpatialRift,
                            shiroVisualTime * 7f, ShiroAzothDarkTint, horizontal: false);
                        SpawnShiroFxBurst(e.Transform.position + Vector3.up * 0.12f, e.Transform.rotation, 0.95f, 0.24f,
                            ShiroWeaponMeshes.FxModeLaunchRing, shiroVisualTime * 7f + 0.5f, ShiroArcaneTint, horizontal: true);
                        PlayShiroSound("Masters/rin_f_gem", stepPos, unit, ref shiroLastTraceSoundTime, 0.12f, 0.26f);
                    }
                    return true;
                }
            }

            mv.ShiroProjSealFired = false;

            var av = ShiroAvalon.Of(unit);
            bool castingProjection = !hidden && unit.MasterState == MasterState.Active && sp != null && unit.Casting == sp;
            bool castingBarrage = !hidden && unit.MasterState == MasterState.Active && sb != null && unit.Casting == sb;
            bool castingAvalon = !hidden && unit.MasterState == MasterState.Active && av != null && unit.Casting == av;
            bool casting = castingProjection || castingBarrage || castingAvalon;
            bool lingering = !hidden && !casting && unit.MasterState == MasterState.Active && sb != null
                && MasterCoreAbility.Of(unit)?.HasReturnTimer == true;

            var hand = mv.Hand != null ? mv.Hand : e.Transform;
            bool isBone = mv.Hand != null;

            if (casting)
            {
                if (castingAvalon)
                {
                    if (mv.ShiroCastFx != null) { mv.ShiroCastFx.Stop(); mv.ShiroCastFx = null; }
                    // Dignified upright guard stance for Avalon sanctuary cast (immediately clears any prior route pose & hides weapons).
                    float castDur = Mathf.Max(0.05f, av.CastTimeFor(unit));
                    float p = Mathf.Clamp01(1f - unit.CastRemaining / castDur);
                    PlayShiroPose(e, "stand", p * 0.35f);
                    return true;
                }

                if (mv.ShiroCastFx == null || !mv.ShiroCastFx.IsAlive)
                {
                    var fx = VfxPlayer.Play(AbilityVisual.ShiroCastEffect, hand.position, hand.rotation, boneAttachment: isBone);
                    if (fx != null)
                    {
                        fx.BindClock(unit.Id);
                        fx.Attachment = hand;
                        fx.AttachmentIsBone = isBone;
                        if (isBone) fx.SetBoneAttachmentControlPoint(0, hand.position, hand.rotation);
                        else fx.SetControlPoint(0, hand.position, hand.rotation);
                        mv.ShiroCastFx = fx;
                    }
                }
                else
                {
                    mv.ShiroCastFx.Attachment = hand;
                    mv.ShiroCastFx.AttachmentIsBone = isBone;
                    if (isBone) mv.ShiroCastFx.SetBoneAttachmentControlPoint(0, hand.position, hand.rotation);
                    else mv.ShiroCastFx.SetControlPoint(0, hand.position, hand.rotation);
                }

                float baseRate = castingBarrage
                    ? (sb.CastTime > 1e-3f ? 0.77f / sb.CastTime : 0.77f)
                    : 0.5f;
                float rate = baseRate * unit.TimeScale;
                if (e.Clip != "shirou_anim") PlayFromStart(e, "shirou_anim", rate, unit.TimeScale);
                else if (e.Animation != null && e.Animation["shirou_anim"] != null)
                    e.Animation["shirou_anim"].speed = rate;
                return true;
            }

            if (mv.ShiroCastFx != null)
            {
                if (hidden) mv.ShiroCastFx.Destroy();
                else mv.ShiroCastFx.Stop();
                mv.ShiroCastFx = null;
            }

            if (lingering)
            {
                if (MasterLoadoutView.IsShiroRouteClip(e.Clip))
                {
                    mv.ShiroRouteLingerTime += frameDt * unit.TimeScale;
                    float clipTime;
                    if (e.Clip == "caliburn")
                    {
                        // Snappy follow-through sweep (38..44 in 0.15s) into braced heroic knight hold (44..54), keeping Caliburn visible.
                        clipTime = mv.ShiroRouteLingerTime < 0.15f
                            ? Mathf.Lerp(38.0f / 60f, 44.0f / 60f, mv.ShiroRouteLingerTime / 0.15f)
                            : Mathf.Min(56f / 60f, 44.0f / 60f + (mv.ShiroRouteLingerTime - 0.15f) * 0.55f);
                    }
                    else if (e.Clip == "nl_slam")
                    {
                        // Heavy crushing meteor-slam follow-through (11..15 in 0.13s) -> grounded recovery hold (15..25).
                        clipTime = mv.ShiroRouteLingerTime < 0.13f
                            ? Mathf.Lerp(11.0f / 60f, 15.0f / 60f, mv.ShiroRouteLingerTime / 0.13f)
                            : Mathf.Min(24.8f / 60f, 15.0f / 60f + (mv.ShiroRouteLingerTime - 0.13f) * 0.42f);
                    }
                    else if (e.Clip == "azoth_strike")
                    {
                        // Crisp chest-plunge follow-through (14.5..16.5 in 0.08s) -> clean blade withdrawal & upright stance (16.5..22.8).
                        clipTime = mv.ShiroRouteLingerTime < 0.08f
                            ? Mathf.Lerp(14.5f / 60f, 16.5f / 60f, mv.ShiroRouteLingerTime / 0.08f)
                            : Mathf.Min(22.8f / 60f, 16.5f / 60f + (mv.ShiroRouteLingerTime - 0.08f) * 0.30f);
                    }
                    else if (e.Clip == "nine_lives")
                    {
                        clipTime = Mathf.Min(150f / 60f - 0.002f, 132f / 60f + mv.ShiroRouteLingerTime * 0.62f);
                    }
                    else
                    {
                        var stLen = e.Animation != null && e.Animation[e.Clip] != null ? e.Animation[e.Clip].length : 0.35f;
                        clipTime = Mathf.Min(stLen - 0.002f, stLen * 0.60f + mv.ShiroRouteLingerTime * 0.45f);
                    }
                    PlayShiroPose(e, e.Clip, clipTime);
                    mv.ApplyRouteRootOffset(e);
                    return true;
                }
                if (e.Clip == "stand")
                {
                    mv.ShiroRouteLingerTime += frameDt * unit.TimeScale;
                    PlayShiroPose(e, "stand", (0.35f + mv.ShiroRouteLingerTime * 0.65f) % 1.0f);
                    return true;
                }
                Play(e, "shirou_anim", 0.77f * unit.TimeScale, unit.TimeScale);
                return true;
            }
            mv.ShiroRouteLingerTime = 0f;
            return false;
        }

        void PlayShiroPose(Entry e, string clip, float targetTime)
        {
            if (e.Animation == null) return;
            var st = e.Animation[clip];
            if (st == null || st.clip == null) return;
            float clamped = Mathf.Clamp(targetTime, 0f, Mathf.Max(0f, st.length - 0.001f));
            if (e.Clip != clip)
            {
                e.Clip = clip;
                e.Animation.Stop();
            }
            e.ActionRemaining = 0f;
            e.Animation.Play(clip, PlayMode.StopAll);
            st.enabled = true;
            st.weight = 1f;
            st.speed = 0f;
            st.time = clamped;
            e.Animation.Sample();
            e.Bodygroups?.ApplyAt(st.clip, clamped);
        }

        void UpdateShiroWorldVisuals(Simulation ownWorld, Simulation remoteWorld, float ownT, float remoteT, int ownUnitId, bool worldPaused)
        {
            if (!worldPaused) shiroVisualTime += frameDt;
            var visionWorld = boundClient?.World ?? ownWorld;
            var ownUnit = ownUnitId >= 0 && visionWorld != null ? visionWorld.GetUnit(ownUnitId) : null;
            int ownTeam = ownUnit?.Team ?? -1;
            int used = 0;

            shiroLiveProjIds.Clear();
            CollectShiroProjectiles(ownWorld, ownT, visionWorld, ownUnitId, ownTeam, ownUnit, own: true, ref used);
            CollectShiroProjectiles(remoteWorld, remoteT, visionWorld, ownUnitId, ownTeam, ownUnit, own: false, ref used);

            shiroDeadProjIds.Clear();
            foreach (int id in shiroSeenProjIds)
                if (!shiroLiveProjIds.Contains(id)) shiroDeadProjIds.Add(id);
            for (int i = 0; i < shiroDeadProjIds.Count; i++) shiroSeenProjIds.Remove(shiroDeadProjIds[i]);
            for (int i = shiroProjHistory.Count - 1; i >= 0; i--)
                if (shiroVisualTime - shiroProjHistory[i].LastSeenTime > 0.30f) shiroProjHistory.RemoveAt(i);

            BeginShiroLatchFrame();
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                var unit = e?.CurrentUnit;
                if (unit == null || e.Transform == null) continue;

                if (unit.Kind == UnitKind.Master && ShiroSwordBarrage.Of(unit) is ShiroSwordBarrage sb)
                {
                    var mv = e.LoadoutView as MasterLoadoutView;
                    DrawShiroMaterializingSwords(unit, sb, mv, visionWorld, ownTeam, ownUnit, ref used);
                    DrawShiroPendingHomingRing(sb, mv, ref used);
                    DrawShiroLatchedSwords(unit.Id, sb, ownWorld, ownT, remoteWorld, remoteT, visionWorld, ownUnitId, ownTeam, worldPaused, ref used);
                    if (!e.HiddenByFog && unit.MasterState == MasterState.Active && unit.Casting is ShiroAvalon)
                    {
                        EnsureShiroWeaponAssets();
                        var hPos = mv?.Hand != null ? mv.Hand.position : e.Transform.position + Vector3.up * 1.15f;
                        PlaceShiroShaderFx(ref used, shiroFxQuadXY, hPos + e.Transform.forward * 0.25f,
                            e.Transform.rotation * Quaternion.Euler(0f, 0f, shiroVisualTime * 110f),
                            0.92f, ShiroWeaponMeshes.FxModeTraceSeal, 0.5f, unit.Id * 0.7f,
                            new Color(1.0f, 0.86f, 0.34f, 0.88f));
                    }
                    else if (!e.HiddenByFog && unit.MasterState == MasterState.Active && unit.Casting is ShiroAzoth azCast)
                    {
                        // Signature Tohsaka-gem diamond glint + contracting mystic focus ring right on the raised overhead Azoth dagger tip!
                        float castDur = Mathf.Max(0.05f, azCast.CastTimeFor(unit));
                        float p = Mathf.Clamp01(1f - unit.CastRemaining / castDur);
                        if (p >= 0.08f && p <= 0.92f)
                        {
                            EnsureShiroWeaponAssets();
                            // azot blade extends along -up of w_151L (reverse grip, 0.43m) -> anchor glint directly on the gleaming blade tip!
                            var dPos = mv?.ShiroWeaponLeft != null
                                ? mv.ShiroWeaponLeft.position - mv.ShiroWeaponLeft.up * 0.24f
                                : (mv?.ShiroLeftHand != null ? mv.ShiroLeftHand.position + Vector3.up * 0.24f : e.Transform.position + Vector3.up * 2.05f);
                            float glintU = Mathf.Clamp01((p - 0.08f) / 0.84f);
                            var cam = Camera.main;
                            var billRot = cam != null
                                ? Quaternion.LookRotation(cam.transform.forward, cam.transform.up)
                                : e.Transform.rotation;
                            PlaceShiroShaderFx(ref used, shiroFxQuadXY, dPos, billRot,
                                Mathf.Lerp(0.58f, 0.96f, Mathf.Sin(glintU * Mathf.PI)),
                                ShiroWeaponMeshes.FxModeAzothBladeGlint, glintU, unit.Id * 1.7f,
                                new Color(0.76f, 0.42f, 1.0f, 0.98f));
                        }
                    }
                }
                else if (unit.IsAlive && !e.HiddenByFog && e.Transform.gameObject.activeSelf && ShiroAvalonModifier.Of(unit) is ShiroAvalonModifier avalonMod)
                {
                    EnsureShiroWeaponAssets();
                    float elapsed = Mathf.Max(0f, avalonMod.TotalDuration - avalonMod.Remaining);
                    float bloomIn = Mathf.Clamp01(elapsed / 0.14f);
                    float bloomEase = 1f - (1f - bloomIn) * (1f - bloomIn);
                    float fadeOut = Mathf.Clamp01(avalonMod.Remaining / 0.22f);
                    float pulse = 0.86f + 0.14f * Mathf.Sin(shiroVisualTime * 6.5f + unit.Id);
                    var basePos = e.Transform.position;

                    // Pure Fate/stay night golden Fresnel 3D Avalon sanctuary dome (balanced hemisphere, zero blue Guard Charm overlap!)
                    float domeScale = Mathf.Lerp(0.72f, 1.24f, bloomEase);
                    PlaceShiroShaderFx(ref used, shiroAvalonDomeMesh, basePos + Vector3.up * 0.02f,
                        Quaternion.Euler(0f, shiroVisualTime * 22f, 0f),
                        domeScale, ShiroWeaponMeshes.FxModeAvalonDome, -1f, unit.Id * 1.1f,
                        new Color(1.0f, 0.85f, 0.34f, 0.92f * bloomEase * fadeOut));

                    // Single clean rotating golden Avalon seal on the ground
                    PlaceShiroShaderFx(ref used, shiroFxQuadXY, basePos + Vector3.up * 0.05f,
                        Quaternion.Euler(90f, shiroVisualTime * 38f, 0f),
                        1.78f * Mathf.Lerp(0.75f, 1.0f, bloomEase), ShiroWeaponMeshes.FxModeTraceSeal, 0.5f, unit.Id * 1.3f,
                        new Color(1.0f, 0.86f, 0.34f, 0.80f * pulse * fadeOut));
                }
            }
            EndShiroLatchFrame(worldPaused);

            StepAndDrawShiroFxBursts(worldPaused, ref used);

            for (int i = used; i < shiroWeaponPool.Count; i++)
                if (shiroWeaponPool[i].Go.activeSelf) shiroWeaponPool[i].Go.SetActive(false);
        }

        void BeginShiroLatchFrame()
        {
            if (shiroLatchVisuals.Count == 0) return;
            shiroLatchKeyScratch.Clear();
            foreach (var k in shiroLatchVisuals.Keys) shiroLatchKeyScratch.Add(k);
            for (int i = 0; i < shiroLatchKeyScratch.Count; i++)
            {
                var key = shiroLatchKeyScratch[i];
                var v = shiroLatchVisuals[key];
                v.Seen = false;
                shiroLatchVisuals[key] = v;
            }
        }

        void EndShiroLatchFrame(bool worldPaused)
        {
            if (shiroLatchVisuals.Count == 0) return;
            shiroLatchKeyScratch.Clear();
            foreach (var kv in shiroLatchVisuals)
                if (!kv.Value.Seen) shiroLatchKeyScratch.Add(kv.Key);
            for (int i = 0; i < shiroLatchKeyScratch.Count; i++)
            {
                var key = shiroLatchKeyScratch[i];
                var vis = shiroLatchVisuals[key];
                shiroLatchVisuals.Remove(key);
                if (!worldPaused)
                {
                    float seed = shiroVisualTime * 8.3f + (key.GetHashCode() & 31) * 0.29f;
                    SpawnShiroFxBurst(vis.LastTipPos, vis.LastRot, 0.60f, 0.18f, ShiroWeaponMeshes.FxModeImpactBurst,
                        seed, warmTint: vis.FromHoming, horizontal: true);
                    SpawnShiroFxBurst(vis.LastTipPos, vis.LastRot, 0.50f, 0.14f, ShiroWeaponMeshes.FxModeLaunchRing,
                        seed + 0.7f, warmTint: vis.FromHoming, horizontal: false);
                }
            }
        }

        void DrawShiroMaterializingSwords(Unit master, ShiroSwordBarrage sb, MasterLoadoutView mv, Simulation visionWorld, int ownTeam, Unit ownUnit, ref int used)
        {
            var list = sb.MaterializingSwords;
            shiroLiveMatSeqs.Clear();
            if (list.Count == 0)
            {
                mv?.SeenShiroMatSeqs.Clear();
                return;
            }

            EnsureShiroWeaponAssets();

            bool masterIsEnemy = ownUnit != null
                ? (visionWorld != null ? !visionWorld.AreAllies(master, ownUnit) : !master.IsAlly(ownUnit))
                : (ownTeam >= 0 && master.Team != ownTeam);
            for (int k = 0; k < list.Count; k++)
            {
                var m = list[k];
                shiroLiveMatSeqs.Add(m.SeqId);
                if (masterIsEnemy && visionWorld != null
                    && !(FogOfWarView.TrySampleSimPointVisible(m.Position, out bool matVis, ownTeam)
                        ? matVis
                        : (ownUnit != null ? visionWorld.HasSightFor(ownUnit, m.Position) : visionWorld.HasTeamSight(m.Position, ownTeam))))
                    continue;

                var dir = new Vector3(m.Direction.X, 0f, m.Direction.Y);
                var rot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir, Vector3.up) : Quaternion.identity;
                var fwd = rot * Vector3.forward;
                Vector3 anchor;
                int anchorId = m.AnchorUnitId >= 0 ? m.AnchorUnitId : master.OwnerUnitId;
                Entry anchorEntry = (uint)anchorId < (uint)entries.Count ? entries[anchorId] : null;
                bool followAnchorTransform = anchorEntry != null && anchorEntry.Transform != null && anchorEntry.Transform.gameObject.activeSelf && !anchorEntry.HiddenByFog;
                if (m.TargetAttackId >= 0 && followAnchorTransform)
                {
                    var worldOff = new Vector3(m.HeroOffset.X, 0f, m.HeroOffset.Y) * WorldScale.MetersPerUnit;
                    var flat = anchorEntry.Transform.position + worldOff;
                    anchor = new Vector3(flat.x, WorldScale.GroundY(flat.x, flat.z) + ShiroWeaponHeight, flat.z);
                }
                else
                {
                    float groundY = SampleGroundY(m.Position, m.Direction);
                    anchor = WorldScale.ToWorldFlat(m.Position) + Vector3.up * (groundY + ShiroWeaponHeight);
                }
                var pos = anchor - fwd * (m.IsPipe ? ShiroPipeVisualBackOffset : ShiroSwordVisualBackOffset);
                float matProgress = Mathf.Clamp01(m.Elapsed / Mathf.Max(0.02f, m.Duration));

                if (m.IsPipe)
                    PlaceShiroWeapon(ref used, shiroPipeMesh, shiroPipeMat, pos, rot, ShiroPipeScale, matProgress);
                else
                    PlaceShiroWeapon(ref used, shiroSwordMesh, shiroSwordMat, pos, rot, ShiroSwordScale, matProgress);

                PlaceShiroShaderFx(ref used, shiroTraceMotesMesh, pos, rot, 1.05f,
                    ShiroWeaponMeshes.FxModeTraceMotes, matProgress, m.SeqId * 0.37f,
                    new Color(0.24f, 0.98f, 0.92f, 0.92f));

                if (mv != null && mv.SeenShiroMatSeqs.Add(m.SeqId))
                {
                    var hiltPos = pos - fwd * 0.22f;
                    SpawnShiroFxBurst(hiltPos, rot, 0.84f, ShiroSealDuration, ShiroWeaponMeshes.FxModeTraceSeal,
                        m.SeqId * 0.61f, warmTint: false, horizontal: false);
                    PlayShiroSound("Masters/rin_f_gem", pos, master, ref shiroLastTraceSoundTime, 0.16f, 0.30f);
                }
            }

            if (mv != null && mv.SeenShiroMatSeqs.Count > 0)
                mv.SeenShiroMatSeqs.IntersectWith(shiroLiveMatSeqs);
        }

        void DrawShiroPendingHomingRing(ShiroSwordBarrage sb, MasterLoadoutView mv, ref int used)
        {
            if (sb.PendingHomingTargetId >= 0 && sb.PendingHomingFired < sb.PendingHomingTotal
                && (uint)sb.PendingHomingTargetId < (uint)entries.Count)
            {
                var te = entries[sb.PendingHomingTargetId];
                if (te == null || te.Transform == null || !te.Transform.gameObject.activeSelf || te.HiddenByFog) return;

                EnsureShiroWeaponAssets();
                bool newlySummoned = mv != null && (mv.SeenShiroHomingTarget != sb.PendingHomingTargetId
                    || mv.SeenShiroHomingSeq != sb.PendingHomingSeq);
                if (mv != null && newlySummoned)
                {
                    mv.SeenShiroHomingTarget = sb.PendingHomingTargetId;
                    mv.SeenShiroHomingSeq = sb.PendingHomingSeq;
                    mv.ShiroHomingSummonTime = shiroVisualTime;
                }

                float summonAge = mv != null ? Mathf.Max(0f, shiroVisualTime - mv.ShiroHomingSummonTime) : ShiroHomingMaterializeDuration;
                float matProgress = Mathf.Clamp01(summonAge / ShiroHomingMaterializeDuration);
                float ringR = sb.EnemySwordRingRadius * WorldScale.MetersPerUnit;
                float pull = Mathf.Clamp01(sb.PendingHomingTimer / Mathf.Max(0.05f, sb.EnemySwordDelay)) * 0.16f;
                var targetChest = te.Transform.position + Vector3.up * ShiroWeaponHeight;

                for (int k = sb.PendingHomingFired; k < sb.PendingHomingTotal; k++)
                {
                    float ang = sb.PendingHomingBaseAngle + k * (Mathf.PI * 2f / sb.PendingHomingTotal);
                    float bob = 0.04f * Mathf.Sin(shiroVisualTime * 4.5f + k * 1.6f);
                    var dirOut = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    var pos = te.Transform.position + dirOut * (ringR + ShiroSwordVisualBackOffset + pull) + Vector3.up * (1.14f + bob);
                    var rot = Quaternion.LookRotation((targetChest - pos).normalized, Vector3.up);
                    PlaceShiroWeapon(ref used, shiroSwordMesh, shiroHomingSwordMat, pos, rot, ShiroSwordScale, matProgress);
                    if (matProgress < 0.98f)
                    {
                        PlaceShiroShaderFx(ref used, shiroTraceMotesMesh, pos, rot, 1.02f,
                            ShiroWeaponMeshes.FxModeTraceMotes, matProgress, k * 0.73f + sb.PendingHomingSeq,
                            new Color(1.0f, 0.80f, 0.36f, 0.90f));
                    }
                    if (newlySummoned)
                    {
                        var hiltPos = pos - (rot * Vector3.forward) * 0.24f;
                        SpawnShiroFxBurst(hiltPos, rot, 0.84f, ShiroSealDuration, ShiroWeaponMeshes.FxModeTraceSeal,
                            k * 0.91f, warmTint: true, horizontal: false);
                    }
                }
            }
            else if (mv != null)
            {
                mv.SeenShiroHomingTarget = -1;
            }
        }

        void DrawShiroLatchedSwords(int masterId, ShiroSwordBarrage sb, Simulation ownWorld, float ownT, Simulation remoteWorld, float remoteT,
            Simulation visionWorld, int ownUnitId, int ownTeam, bool worldPaused, ref int used)
        {
            var latched = sb.LatchedSwords;
            for (int k = 0; k < latched.Count; k++)
            {
                var ls = latched[k];
                Vector3 anchorPos;
                if (ls.TargetUnitId >= 0 && (uint)ls.TargetUnitId < (uint)entries.Count)
                {
                    var te = entries[ls.TargetUnitId];
                    if (te == null || te.Transform == null || !te.Transform.gameObject.activeSelf || te.HiddenByFog) continue;
                    anchorPos = te.Transform.position + Vector3.up * ShiroWeaponHeight;
                }
                else if (ls.ProjectileId > 0)
                {
                    if (!TryFindProjectileWorldPose(ownWorld, ownT, remoteWorld, remoteT, visionWorld, ownUnitId, ownTeam, ls.ProjectileId, out anchorPos))
                        continue;
                }
                else
                {
                    continue;
                }

                EnsureShiroWeaponAssets();
                const float tipLocalZ = 1.08f * ShiroSwordScale;
                var tipOffset = new Vector3(ls.OffsetX, 0f, ls.OffsetY) * WorldScale.MetersPerUnit;
                var swordMat = ls.FromHoming ? shiroHomingSwordMat : shiroSwordMat;

                Vector3 pushDir;
                Vector3 tipContact;
                Vector3 contactPoint;
                Vector3 baseTargetPos;
                Quaternion targetRot;
                Quaternion weaponRot;

                if (ls.AttackId < 0)
                {
                    // Carry-knockback: tip embeds cleanly into the front chest (14 cm) so the enemy rides on the sword tip, never impaled to the hilt.
                    const float carryEmbed = 0.14f;
                    float yOff = (k & 1) == 0 ? 0.02f : -0.02f;
                    tipContact = anchorPos + tipOffset + Vector3.up * yOff;
                    pushDir = new Vector3(Mathf.Cos(ls.PushAngle), -0.03f, Mathf.Sin(ls.PushAngle)).normalized;
                    float drive = Mathf.Sin(shiroVisualTime * 22f + k * 2.1f) * 0.012f;
                    contactPoint = tipContact + pushDir * carryEmbed;
                    baseTargetPos = contactPoint - pushDir * tipLocalZ + pushDir * drive;
                    targetRot = Quaternion.LookRotation(pushDir, Vector3.up);
                    weaponRot = targetRot;
                }
                else
                {
                    // Stage 7 clash-slow: tip digs into the front surface of the enemy dash/projectile (10-14 cm) while driving hard against its momentum.
                    float clashEmbed = ls.TargetUnitId >= 0 ? 0.10f : 0.14f;
                    float yOff = ((k % 3) - 1) * 0.06f;
                    float pitchY = -0.025f + ((k % 3) - 1) * 0.025f;
                    tipContact = anchorPos + tipOffset + Vector3.up * yOff;
                    pushDir = new Vector3(Mathf.Cos(ls.PushAngle), pitchY, Mathf.Sin(ls.PushAngle)).normalized;
                    float cycle = Mathf.Repeat(shiroVisualTime * 6.5f + k * 0.37f, 1f);
                    float ramDrive = (Mathf.Pow(cycle, 0.45f) - 0.5f) * 0.036f + Mathf.Sin(shiroVisualTime * 68f + k * 4.1f) * 0.008f;
                    contactPoint = tipContact + pushDir * clashEmbed;
                    baseTargetPos = contactPoint - pushDir * tipLocalZ + pushDir * ramDrive;
                    targetRot = Quaternion.LookRotation(pushDir, Vector3.up);
                    weaponRot = targetRot * Quaternion.Euler(0f, 0f, Mathf.Sin(shiroVisualTime * 58f + k * 3.1f) * 2.2f);
                }

                // Smoothly seat newly-latched swords from their exact last in-flight pose over 45 ms and preserve trail seed for zero discontinuity.
                var key = new ShiroLatchKey(masterId, in ls);
                if (!shiroLatchVisuals.TryGetValue(key, out var vis))
                {
                    vis = new ShiroLatchVisual
                    {
                        BlendElapsed = ShiroLatchBlendDuration,
                        StartRot = targetRot,
                        Seed = k * 0.81f + (ls.AttackId & 15) * 0.23f,
                    };
                    if (TryConsumeFlyingTrackForLatch(baseTargetPos, pushDir, ls.FromHoming, out var prevPos, out var prevRot, out float prevSeed))
                    {
                        var delta = prevPos - baseTargetPos;
                        if (delta.sqrMagnitude > 1.4f * 1.4f) delta = delta.normalized * 1.4f;
                        vis.StartOffset = delta;
                        vis.StartRot = prevRot;
                        vis.Seed = prevSeed;
                        vis.BlendElapsed = 0f;
                    }
                }
                else if (!worldPaused)
                {
                    if (vis.BlendElapsed < ShiroLatchBlendDuration)
                        vis.BlendElapsed = Mathf.Min(ShiroLatchBlendDuration, vis.BlendElapsed + frameDt);
                    vis.LatchAge += frameDt;
                }

                float blendU = Mathf.Clamp01(vis.BlendElapsed / ShiroLatchBlendDuration);
                float remain = (1f - blendU) * (1f - blendU) * (1f - blendU);
                float contactFade = Mathf.SmoothStep(0.30f, 1f, blendU);
                float impactSurge = Mathf.Exp(-vis.LatchAge * 9.5f);
                float punchDepth = (ls.AttackId < 0 ? 0.035f : 0.055f) * impactSurge * contactFade;
                var targetPos = baseTargetPos + pushDir * punchDepth;

                var drawPos = targetPos + vis.StartOffset * remain;
                var drawRot = remain > 0.001f ? Quaternion.Slerp(weaponRot, vis.StartRot, remain) : weaponRot;
                var fxRot = remain > 0.001f ? Quaternion.Slerp(targetRot, vis.StartRot, remain) : targetRot;
                var fxFwd = fxRot * Vector3.forward;
                var liveTip = drawPos + fxFwd * tipLocalZ;

                vis.LastTipPos = liveTip;
                vis.LastRot = fxRot;
                vis.FromHoming = ls.FromHoming;
                vis.Seen = true;
                shiroLatchVisuals[key] = vis;

                int sameCount = 0;
                for (int j = 0; j < latched.Count; j++)
                    if (latched[j].AttackId == ls.AttackId && latched[j].TargetUnitId == ls.TargetUnitId && latched[j].ProjectileId == ls.ProjectileId)
                        sameCount++;
                float stackFade = 1f / Mathf.Sqrt(Mathf.Max(1, sameCount));
                float flareStackFade = 1f / Mathf.Pow(Mathf.Max(1, sameCount), 0.68f);

                // Render the 3D sword with kinetic tip-strain glow (> 1.0) and NEVER drop its SpeedWake trail on impact.
                float tipStrain = ls.AttackId < 0
                    ? 1f + (0.32f + 0.42f * impactSurge) * contactFade
                    : 1f + (0.58f + 0.42f * impactSurge) * contactFade;
                PlaceShiroWeapon(ref used, shiroSwordMesh, swordMat, drawPos, drawRot, ShiroSwordScale, tipStrain);

                if (ls.AttackId < 0)
                {
                    // Carry-knockback: keep the full kinetic SpeedWake streaming behind the blade so the sword visibly drives the enemy forward.
                    float wakeScale = Mathf.Lerp(0.84f, 0.88f + 0.06f * impactSurge, blendU);
                    float wakeThrust = Mathf.Lerp(0.84f, 1.24f + 0.36f * impactSurge, blendU);
                    float wakeAlpha = Mathf.Lerp(1f, 0.74f + 0.26f * stackFade, blendU);
                    PlaceShiroSpeedWake(ref used, drawPos, fxRot, wakeScale, ls.FromHoming, wakeThrust, vis.Seed, wakeAlpha);

                    if (contactFade <= 0.01f) continue;

                    // Dual Mach pressure rings peeling back along the blade + cool aerodynamic contact cone at the tip.
                    for (int rIdx = 0; rIdx < 2; rIdx++)
                    {
                        float ringPhase = (shiroVisualTime * 5.2f + k * 0.37f + rIdx * 0.5f) % 1f;
                        float ringAlpha = (0.52f + 0.16f * impactSurge) * stackFade * contactFade * (1f - ringPhase * 0.90f);
                        var entryCol = ls.FromHoming
                            ? new Color(1.0f, 0.80f, 0.36f, ringAlpha)
                            : new Color(0.24f, 0.94f, 1.0f, ringAlpha);
                        PlaceShiroShaderFx(ref used, shiroFxQuadXY, liveTip - fxFwd * (0.04f + ringPhase * 0.76f), fxRot,
                            Mathf.Lerp(0.18f, 0.50f, ringPhase), ShiroWeaponMeshes.FxModeLaunchRing, 0.16f + ringPhase * 0.76f, vis.Seed + rIdx * 1.7f, entryCol);
                    }

                    float carryForce = (0.52f + 0.24f * impactSurge) * (0.90f + 0.10f * Mathf.Sin(shiroVisualTime * 32f + k * 1.5f));
                    var carryConeCol = ls.FromHoming
                        ? new Color(1.0f, 0.80f, 0.36f, 0.54f * flareStackFade * contactFade)
                        : new Color(0.24f, 0.92f, 1.0f, 0.54f * flareStackFade * contactFade);
                    PlaceShiroShaderFx(ref used, shiroClashSparksMesh, drawPos, fxRot, ShiroSwordScale * 0.82f,
                        ShiroWeaponMeshes.FxModeClashFlare, carryForce, vis.Seed, carryConeCol);
                }
                else
                {
                    // Stage 7 clash-slow: overdrive kinetic SpeedWake rushing backward while the tip brakes the enemy dash/projectile head-on.
                    float wakeScale = Mathf.Lerp(0.88f, 0.92f + 0.10f * impactSurge, blendU);
                    float wakeThrust = Mathf.Lerp(0.94f, 1.52f + 0.46f * impactSurge, blendU);
                    float wakeAlpha = Mathf.Lerp(1f, 0.56f + 0.44f * flareStackFade, blendU);
                    PlaceShiroSpeedWake(ref used, drawPos, fxRot, wakeScale, ls.FromHoming, wakeThrust, vis.Seed, wakeAlpha);

                    if (contactFade <= 0.01f) continue;

                    // Dual high-speed braking shock rings shedding backward from tip to crossguard to sell opposing-velocity cancellation.
                    for (int rIdx = 0; rIdx < 2; rIdx++)
                    {
                        float ringPhase = (shiroVisualTime * 6.0f + k * 0.31f + rIdx * 0.5f) % 1f;
                        float ringAlpha = (0.64f + 0.18f * impactSurge) * flareStackFade * contactFade * (1f - ringPhase * 0.88f);
                        var ringCol = ls.FromHoming
                            ? new Color(1.0f, 0.82f, 0.38f, ringAlpha)
                            : new Color(0.24f, 0.94f, 1.0f, ringAlpha);
                        PlaceShiroShaderFx(ref used, shiroFxQuadXY, liveTip - fxFwd * (0.04f + ringPhase * 0.98f), fxRot,
                            Mathf.Lerp(0.22f, 0.72f + 0.10f * impactSurge, ringPhase), ShiroWeaponMeshes.FxModeLaunchRing,
                            0.14f + ringPhase * 0.78f, vis.Seed + rIdx * 2.1f, ringCol);
                    }

                    float pulse = 0.88f + 0.12f * Mathf.Sin(shiroVisualTime * 46f + k * 1.7f);
                    float clashForce = (0.94f + 0.44f * impactSurge) * pulse;
                    var flareCol = ls.FromHoming
                        ? new Color(1.0f, 0.80f, 0.34f, 0.86f * flareStackFade * contactFade)
                        : new Color(0.20f, 0.90f, 1.0f, 0.86f * flareStackFade * contactFade);
                    PlaceShiroShaderFx(ref used, shiroClashSparksMesh, drawPos, fxRot, ShiroSwordScale,
                        ShiroWeaponMeshes.FxModeClashFlare, clashForce, vis.Seed, flareCol);
                }
            }
        }

        bool TryConsumeFlyingTrackForLatch(Vector3 targetPos, Vector3 pushDir, bool isHoming, out Vector3 prevDrawPos, out Quaternion prevRot, out float prevSeed)
        {
            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < shiroProjHistory.Count; i++)
            {
                var tr = shiroProjHistory[i];
                if (tr.LatchConsumed || tr.IsHoming != isHoming) continue;
                if (shiroVisualTime - tr.LastSeenTime > 0.12f) continue;
                float dot = Vector3.Dot(tr.Direction, pushDir);
                if (dot < 0.35f) continue;
                var delta = tr.DrawPos - targetPos;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist > 2.4f) continue;
                float score = dist + (1f - dot) * 1.5f;
                if (score < bestScore) { bestScore = score; best = i; }
            }
            if (best < 0)
            {
                prevDrawPos = default;
                prevRot = Quaternion.identity;
                prevSeed = 0f;
                return false;
            }
            var chosen = shiroProjHistory[best];
            chosen.LatchConsumed = true;
            shiroProjHistory[best] = chosen;
            prevDrawPos = chosen.DrawPos;
            prevRot = chosen.Rotation;
            prevSeed = chosen.Id * 0.29f;
            return true;
        }

        void CollectShiroProjectiles(Simulation world, float t, Simulation visionWorld, int ownUnitId, int ownTeam, Unit ownUnit, bool own, ref int used)
        {
            if (world == null) return;
            var projectiles = world.Projectiles;
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                var source = world.GetUnit(p.SourceId);
                if (IsLocalOwned(world, source, ownUnitId) != own) continue;
                if (source == null || p.AbilityIndex < 0 || p.AbilityIndex >= source.Abilities.Count) continue;
                if (!(source.Abilities[p.AbilityIndex] is ShiroSwordBarrage sbProj)) continue;

                shiroLiveProjIds.Add(p.Id);
                var simPos = SampleTrackedProjectileSimPos(p, world, t, own, out _, out _);
                bool projIsEnemy = ownUnit != null
                    ? (visionWorld != null && visionWorld.IsProjectileHostileTo(p, ownUnit))
                    : (ownTeam >= 0 && p.Team != ownTeam);
                if (projIsEnemy && visionWorld != null
                    && !(FogOfWarView.TrySampleSimPointVisible(simPos, out bool projVis, ownTeam)
                        ? projVis
                        : (ownUnit != null ? visionWorld.HasSightFor(ownUnit, simPos) : visionWorld.HasTeamSight(simPos, ownTeam))))
                    continue;

                EnsureShiroWeaponAssets();
                float groundY = SampleGroundY(simPos, p.Direction);
                bool isPipe = !sbProj.IsSwordProjectile(p.Params);
                bool isHomingFromRing = !isPipe && p.Params.TargetUnitId >= 0;
                bool fromOrbit = !isPipe && sbProj.IsOrbitInterceptor(p.Id);

                float height = ShiroWeaponHeight;
                if (isHomingFromRing && p.Elapsed < 0.08f)
                    height = Mathf.Lerp(1.14f, ShiroWeaponHeight, Mathf.Clamp01(p.Elapsed / 0.08f));

                var pos = WorldScale.ToWorldFlat(simPos) + Vector3.up * (groundY + height);
                var dir = new Vector3(p.Direction.X, 0f, p.Direction.Y);
                var baseRot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir, Vector3.up) : Quaternion.identity;
                var fwd = baseRot * Vector3.forward;
                var drawPos = pos - fwd * (isPipe ? ShiroPipeVisualBackOffset : ShiroSwordVisualBackOffset);
                RecordShiroProjectileTrack(p.Id, pos, drawPos, baseRot, fwd, isHomingFromRing);

                if (shiroSeenProjIds.Add(p.Id))
                {
                    var releasePos = drawPos - fwd * 0.25f;
                    SpawnShiroFxBurst(releasePos, baseRot, isPipe ? 0.56f : 0.68f, ShiroLaunchRingDuration,
                        ShiroWeaponMeshes.FxModeLaunchRing, p.Id * 0.43f, warmTint: isHomingFromRing, horizontal: false);
                }

                if (isPipe)
                {
                    var rot = baseRot * Quaternion.Euler(0f, 0f, shiroVisualTime * 360f);
                    PlaceShiroWeapon(ref used, shiroPipeMesh, shiroPipeMat, drawPos, rot, ShiroPipeScale, 1f);
                    PlaceShiroShaderFx(ref used, shiroSpeedWakeMesh, drawPos, baseRot, 0.56f,
                        ShiroWeaponMeshes.FxModeSpeedWake, 0.48f, p.Id * 0.29f, new Color(0.62f, 0.88f, 0.96f, 0.36f));
                }
                else
                {
                    var mat = isHomingFromRing ? shiroHomingSwordMat : shiroSwordMat;
                    PlaceShiroWeapon(ref used, shiroSwordMesh, mat, drawPos, baseRot, ShiroSwordScale, 1f);
                    PlaceShiroSpeedWake(ref used, drawPos, baseRot, isHomingFromRing ? 0.80f : fromOrbit ? 0.88f : 0.84f, isHomingFromRing,
                        thrustPulse: isHomingFromRing ? 0.95f : fromOrbit ? 0.94f : 0.84f, seed: p.Id * 0.29f);
                }
            }
        }

        void RecordShiroProjectileTrack(int id, Vector3 pos, Vector3 drawPos, Quaternion rot, Vector3 dir, bool isHoming)
        {
            for (int i = 0; i < shiroProjHistory.Count; i++)
            {
                if (shiroProjHistory[i].Id != id) continue;
                var prev = shiroProjHistory[i];
                prev.Position = pos;
                prev.DrawPos = drawPos;
                prev.Rotation = rot;
                prev.Direction = dir;
                prev.LastSeenTime = shiroVisualTime;
                prev.IsHoming = isHoming;
                shiroProjHistory[i] = prev;
                return;
            }
            if (shiroProjHistory.Count >= 24) shiroProjHistory.RemoveAt(0);
            shiroProjHistory.Add(new ShiroProjTrack
            {
                Id = id, Position = pos, DrawPos = drawPos, Rotation = rot, Direction = dir,
                LastSeenTime = shiroVisualTime, IsHoming = isHoming,
            });
        }

        bool TryFindProjectileWorldPose(Simulation ownWorld, float ownT, Simulation remoteWorld, float remoteT,
            Simulation visionWorld, int ownUnitId, int ownTeam, int projectileId, out Vector3 worldPos)
        {
            if (TryReadProjectilePose(ownWorld, ownT, visionWorld, ownUnitId, ownTeam, own: true, projectileId, out worldPos))
                return true;
            return TryReadProjectilePose(remoteWorld, remoteT, visionWorld, ownUnitId, ownTeam, own: false, projectileId, out worldPos);
        }

        bool TryReadProjectilePose(Simulation world, float t, Simulation visionWorld, int ownUnitId, int ownTeam, bool own, int projectileId, out Vector3 worldPos)
        {
            worldPos = default;
            if (world == null) return false;
            var projectiles = world.Projectiles;
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                if (p.Id != projectileId) continue;
                var source = world.GetUnit(p.SourceId);
                if (IsLocalOwned(world, source, ownUnitId) != own) continue;
                var simPos = SampleTrackedProjectileSimPos(p, world, t, own, out _, out _);
                var ownUnit = ownUnitId >= 0 && visionWorld != null ? visionWorld.GetUnit(ownUnitId) : null;
                bool projIsEnemy = ownUnit != null
                    ? (visionWorld != null && visionWorld.IsProjectileHostileTo(p, ownUnit))
                    : (ownTeam >= 0 && p.Team != ownTeam);
                if (projIsEnemy && visionWorld != null
                    && !(FogOfWarView.TrySampleSimPointVisible(simPos, out bool poseVis, ownTeam)
                        ? poseVis
                        : (ownUnit != null ? visionWorld.HasSightFor(ownUnit, simPos) : visionWorld.HasTeamSight(simPos, ownTeam))))
                    return false;
                float visualH = source != null ? (Visual(source, p.AbilityIndex)?.ProjectileHeight ?? 0f) * WorldScale.MetersPerUnit : 0f;
                float h = p.SourceItem != ItemId.None ? 1.60f : (visualH > 0.05f ? visualH : ShiroWeaponHeight);
                worldPos = WorldScale.ToWorldFlat(simPos) + Vector3.up * (SampleGroundY(simPos, p.Direction) + h);
                return true;
            }
            return false;
        }
    }
}
