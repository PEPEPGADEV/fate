using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using static Fbt.View.UnitViews;

namespace Fbt.View
{
    /// <summary>
    /// Presentation controller for Okada Izo: animations, Manslayer/dash/mark/combo loops,
    /// Dota .vpcf skill effects, flanking/omnislash clones (<see cref="OkadaCloneRig"/>), and original audio.
    /// </summary>
    internal sealed class OkadaLoadoutView : IUnitLoadoutView
    {
        const string PierceBlueVfx = "particles/okada/okada_pierce.vpcf";
        const string PierceRedVfx = "particles/hijikata/hijikata_demon_pierce.vpcf";
        const string DashBlueVfx = "particles/okada/okada_dash.vpcf";
        const string DashRedVfx = "particles/_2okada/okada_dash_red.vpcf";
        const string DashSlashesBlueVfx = "particles/okada/okada_dash_slashes.vpcf";
        const string DashSlashesRedVfx = "particles/okada/okada_dash_slashes_red.vpcf";
        const string ManslayerAmbientVfx = "particles/okada/okada_manslayer_ambient.vpcf";
        const string ComboFlashVfx = "particles/okada/okada_combo_flash.vpcf";
        const string ComboBloodVfx = "particles/okada/okada_combo_blood.vpcf";
        const string ComboBloodPhantomVfx = "particles/okada/okada_combo_blood_phantom.vpcf";
        const string ComboBloodMistVfx = "particles/okada/okada_combo_blood_mist.vpcf";
        const string OverheadEyeVfx = "particles/zlodemon/zlodemon_overhead_eye.vpcf";
        const string BasicCircleVfx = "particles/zlodemon/zlodemon_basic_circle.vpcf";

        readonly OkadaCloneRig clones = new OkadaCloneRig();
        VfxPlayer.Effect manslayerLoopFx;
        VfxPlayer.Effect dashLoopFx;
        bool dashLoopWasRed;
        VfxPlayer.Effect comboCircleLoopFx;
        readonly Dictionary<int, VfxPlayer.Effect> skyEyeFxByUnit = new Dictionary<int, VfxPlayer.Effect>(8);
        readonly List<int> staleEyeIds = new List<int>(8);
        readonly List<Vector3> bloodScarDrawPositions = new List<Vector3>(8);
        float fxClock;
        bool drawParryRingNow;
        Vector3 parryRingPos;
        Quaternion parryRingRot = Quaternion.identity;
        float parryRingFrac;
        bool drawDashConeNow;
        Vector3 dashConePos;
        Quaternion dashConeRot = Quaternion.identity;
        bool dashConeRed;
        float dashConeScale = 1f;
        bool dashEmitRapidSlashes;
        bool drawLeapAuraNow;
        Vector3 leapAuraPos;
        Quaternion leapAuraRot = Quaternion.identity;
        Vector3 leapLandingPos;
        float leapFrac;
        bool leapRed;
        bool bloodScarRed;
        bool drawDecoyRingNow;
        Vector3 decoyRingPos;
        float decoyRingRad;
        bool decoyRingRed;
        bool drawIaidoRingNow;
        Vector3 iaidoRingPos;
        float iaidoRingRad;
        bool iaidoRingRed;
        bool drawPincerTelegraphNow;
        Vector3 pincerCenter, pincerP0, pincerP1, pincerP2;
        int pincerCount;
        float pincerRad, pincerChargeFrac;
        bool pincerRed;
        bool drawDomainNow;
        int domainOwnerUnitId;
        Vector3 domainCenterPos;
        float domainRadMeters, domainRemFrac;
        bool domainRed;
        float domainAmbientCutTimer;
        int domainAmbientCutIdx;
        int lastSteppedFrame = -1;

        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        static readonly int EmissionRectId = Shader.PropertyToID("_EmissionUVRect");
        static readonly Vector4 FullUvRect = new Vector4(0f, 0f, 1f, 1f);
        static readonly Vector4 EyeGlowNormal = new Vector4(1.45f, 0.42f, 0.08f, 0f);
        static readonly Vector4 EyeGlowManslayer = new Vector4(2.80f, 0.18f, 0.06f, 0f);
        Renderer eyeGlowRenderer;
        bool searchedEyeGlow;
        bool eyeGlowLit;
        bool eyeGlowWasManslayer;
        MaterialPropertyBlock eyeGlowBlock;

        int rStrikeAnimCounter;
        int rStrikeSoundCounter;

        public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
        {
            if (!resetActive) return;
            StopLoops();
            clones.HideAll();
            rStrikeAnimCounter = 0;
            rStrikeSoundCounter = 0;
        }

        public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
        {
            StopLoops();
            ClearEyeGlow();
            searchedEyeGlow = false;
            eyeGlowRenderer = null;
            drawParryRingNow = false;
            drawDashConeNow = false;
            drawLeapAuraNow = false;
            drawDecoyRingNow = false;
            drawIaidoRingNow = false;
            drawPincerTelegraphNow = false;
            drawDomainNow = false;
            domainAmbientCutTimer = 0f;
            bloodScarDrawPositions.Clear();
            clones.Dispose();
        }

        public void OnLateUpdate(UnitViews owner, Entry e, int entryIndex)
        {
            float dt = Time.deltaTime;
            fxClock += dt;

            if (drawParryRingNow)
                OkadaVfxEngine.DrawParryGuardRing(parryRingPos, parryRingRot, fxClock, parryRingFrac);
            if (drawDashConeNow)
                OkadaVfxEngine.DrawLiveDashCone(dashConePos, dashConeRot, fxClock, dashConeRed, dashConeScale, dashEmitRapidSlashes);
            if (drawLeapAuraNow)
                OkadaVfxEngine.DrawLiveLeapAura(leapAuraPos, leapAuraRot, leapLandingPos, leapFrac, fxClock, leapRed);
            if (drawDecoyRingNow)
                OkadaVfxEngine.DrawDecoyTrapRing(decoyRingPos, decoyRingRad, fxClock, decoyRingRed);
            if (drawIaidoRingNow)
                OkadaVfxEngine.DrawDecoyTrapRing(iaidoRingPos, iaidoRingRad, fxClock, iaidoRingRed);
            if (drawPincerTelegraphNow)
                OkadaVfxEngine.DrawPincerTelegraph(pincerCenter, pincerP0, pincerP1, pincerP2, pincerCount, pincerRad, pincerChargeFrac, fxClock, pincerRed);
            if (drawDomainNow)
            {
                OkadaVfxEngine.DrawSilenceDomain(domainCenterPos, domainRadMeters, domainRemFrac, fxClock, domainRed);
                domainAmbientCutTimer -= dt;
                if (domainAmbientCutTimer <= 0f)
                {
                    domainAmbientCutTimer = domainRed ? 0.068f : 0.088f;
                    OkadaVfxEngine.SpawnDomainAmbientCut(domainOwnerUnitId, domainCenterPos, domainRadMeters, domainAmbientCutIdx++, domainRed);
                }
            }
            for (int i = 0; i < bloodScarDrawPositions.Count; i++)
                OkadaVfxEngine.DrawBloodScarSigil(bloodScarDrawPositions[i], fxClock + i * 0.4f, bloodScarRed);

            int frame = Time.frameCount;
            if (lastSteppedFrame != frame)
            {
                lastSteppedFrame = frame;
                OkadaVfxEngine.StepAndDraw(dt);
            }
        }

        public string ResolveIdleClip(Simulation world, Unit unit, Animation anim)
        {
            if (unit != null && anim != null)
            {
                var okD = OkadaD.Of(unit);
                if (okD != null && okD.IsParryActive && !okD.ParryStoleThisCast && anim["guard_up_r"] != null)
                    return "guard_up_r";

                var okE = OkadaE.Of(unit);
                if (okE != null && okE.StanceActive && anim["idiot_jump1"] != null)
                    return "idiot_jump1";

                if (world != null && anim["snt_s03"] != null)
                {
                    bool inStance = OkadaCommon.HasManslayer(unit)
                        || unit.Casting != null
                        || unit.Dash != null;
                    long lastCombat = System.Math.Max(
                        System.Math.Max(unit.LastDamagedTick, unit.LastAttackTick),
                        System.Math.Max(unit.LastCastTick, unit.LastExecuteTick));
                    bool relaxed = !inStance && (lastCombat < 0 || world.Tick - lastCombat > Simulation.TickRate * 4);
                    if (relaxed) return "snt_s03";
                }
            }
            return "idle";
        }

        public string ResolveWalkClip(Simulation world, Unit unit, Animation anim, out float speedMult)
        {
            float speed = unit != null ? unit.CurrentMoveSpeed : 365f;
            bool dashSprint = anim != null && anim["dash_run"] != null
                && (speed >= 440f || OkadaCommon.HasManslayer(unit));
            speedMult = Mathf.Clamp(speed / (dashSprint ? 460f : 365f), 0.55f, 1.85f);
            return dashSprint ? "dash_run" : "move";
        }

        public bool SnapsTurn(Unit unit) =>
            unit != null && (unit.Dash != null || OkadaCombo.Of(unit)?.Stage == OkadaComboStage.Executing);

        public bool TryResolveBasicAttackAnim(Unit unit, Animation anim, bool toggle, out string clip, out float rate, out float duration)
        {
            clip = toggle ? "attack_horizontal" : "attack_horizontal_2";
            rate = 1.0f;
            duration = toggle ? 0.46f : 0.80f;
            return true;
        }

        public void OnCastStart(UnitViews owner, Entry e, Unit unit, int abilityIndex, bool hidden)
        {
            if (hidden || abilityIndex < 0 || abilityIndex >= unit.Abilities.Count) return;
            var ab = unit.Abilities[abilityIndex];
            bool manslayer = OkadaCommon.HasManslayer(unit);
            float cast = Mathf.Max(0.08f, ab.CastTimeFor(unit));

            if (ab is OkadaQ)
            {
                PlayActionClipAt(e, unit, "stand_pierce_long", 0f, cast + 0.10f, 1.0f, -1f, fade: 0.04f);
            }
            else if (ab is OkadaW)
            {
                PlayActionClipAt(e, unit, "sheath_garbage", 0f, cast + 0.05f, 1.0f, -1f, fade: 0.02f);
            }
            else if (ab is OkadaE)
            {
                PlayActionClipAt(e, unit, "sheath_garbage", 0f, cast + 0.05f, 1.1f, -1f, fade: 0.02f);
            }
            else if (ab is OkadaF)
            {
                PlayActionClipAt(e, unit, "attack_up", 0f, Mathf.Max(0.45f, cast + 0.10f), 1.0f, -1f, fade: 0.04f);
            }
            else if (ab is OkadaR)
            {
                PlayActionClipAt(e, unit, "laughter_kill", 0f, cast + 0.10f, 1.0f, -1f, fade: 0.05f);
                PlaySound(e, manslayer ? "Okada/okada_ult_cast_2" : "Okada/okada_ult_cast", 0.85f);
            }
            else if (ab is OkadaShimatsuken shim)
            {
                if (shim.CanDetonateDelayedCut)
                {
                    // Adjusts kasa calmly as blood scars erupt (laughter_kill: 0.77 s).
                    PlayActionClipAt(e, unit, "laughter_kill", 0.04f, 0.64f, 1.15f, -1f, fade: 0.04f);
                }
                else if (shim.HasStolenMove)
                {
                    switch (shim.StolenForm)
                    {
                        case OkadaShimatsukenForm.DashSlash:
                            PlayActionClipAt(e, unit, "sheath_garbage", 0f, cast + 0.04f, 1.15f, -1f, fade: 0.02f);
                            break;
                        case OkadaShimatsukenForm.WindBlade:
                            // Full iaido draw-and-slash (sword_sheath: 1.27 s, release apex ~0.40 s).
                            PlayActionClipAt(e, unit, "sword_sheath", 0.15f, 0.78f, 1.35f, -1f, fade: 0.03f);
                            break;
                        case OkadaShimatsukenForm.ShadowAmbush:
                            // Instant blink-assassinate windup -> deep thrust behind victim (stand_pierce_long_jopa).
                            PlayActionClipAt(e, unit, "stand_pierce_long_jopa", 0.10f, 0.64f, 1.35f, -1f, fade: 0.02f);
                            break;
                        case OkadaShimatsukenForm.CrossCleaver:
                            // Airborne leap windup -> high two-handed X-cleave slam (attack_jump: 1.40 s).
                            PlayActionClipAt(e, unit, "attack_jump", 0.08f, 0.95f, 1.15f, -1f, fade: 0.03f);
                            break;
                        case OkadaShimatsukenForm.FlurryCounter:
                            // Instant spinning 360° Blade Tempest (attack_double fast combo).
                            PlayActionClipAt(e, unit, "attack_double", 0.04f, 0.72f, 1.65f, -1f, fade: 0.02f);
                            break;
                        case OkadaShimatsukenForm.DelayedCut:
                            // Crisp low sweeping mark slash (attack_horizontal_4: 0.90 s).
                            PlayActionClipAt(e, unit, "attack_horizontal_4", 0.05f, 0.62f, 1.30f, -1f, fade: 0.03f);
                            break;
                    }
                }
            }
        }

        public void OnCastExecute(UnitViews owner, Entry e, Unit unit, int abilityIndex, bool hidden)
        {
            if (abilityIndex < 0 || abilityIndex >= unit.Abilities.Count) return;
            var ab = unit.Abilities[abilityIndex];
            bool manslayer = OkadaCommon.HasManslayer(unit);

            if (ab is OkadaQ q)
            {
                if (!hidden)
                {
                    float dashDur = (q.BlinkOvershoot + 260f) / Mathf.Max(1f, q.DashSpeed) + 0.08f;
                    PlayActionClipAt(e, unit, "pierce_jump", 0f, dashDur, 1.15f, -1f, fade: 0.02f);
                    PlaySound(e, manslayer ? "Okada/okada_q2" : "Okada/okada_q", 0.85f);
                }
            }
            else if (ab is OkadaW)
            {
                if (!hidden)
                {
                    PlayActionClipAt(e, unit, "attack_horizontal_4", 0.04f, 0.50f, 1.45f, -1f, fade: 0.02f);
                    PlaySound(e, "Okada/okada_sword_draw", 0.80f);
                    PlaySound(e, manslayer ? "Okada/okada_w2" : "Okada/okada_w", 0.85f);
                }
            }
            else if (ab is OkadaE)
            {
                // Stance entry & draw audio handled cleanly by EIaidoStance / EIaidoDash cues
            }
            else if (ab is OkadaF)
            {
                if (!hidden)
                {
                    PlayActionClipAt(e, unit, "sword_sheath", 0.14f, 0.65f, 1.35f, -1f, fade: 0.02f);
                    PlaySound(e, manslayer ? "Okada/okada_e2" : "Okada/okada_e", 0.85f);
                }
            }
            else if (ab is OkadaD)
            {
                if (!hidden) PlaySound(e, "Okada/okada_d", 0.85f);
            }
            else if (ab is OkadaR)
            {
                rStrikeAnimCounter = 0;
                rStrikeSoundCounter = 0;
                if (!hidden) PlaySound(e, manslayer ? "Okada/okada_r2" : "Okada/okada_r", 0.90f);
            }
            else if (ab is OkadaCombo)
            {
                if (!hidden)
                {
                    PlayActionClipAt(e, unit, "idiot_jump1", 0f, 3.20f, 1.0f, -1f, ignoresStun: true, ignoresInterrupt: true, fade: 0.05f);
                    PlaySound(e, "Okada/okada_combo_activate", 0.90f);
                }
            }
        }

        static Vector3 GroundWorld(System.Numerics.Vector2 simPos)
        {
            var wp = WorldScale.ToWorld(simPos);
            var mw = MapWorld.Current;
            if (mw != null && mw.TrySampleVisualGroundY(wp.x, wp.z, wp.y, out float visY) && visY > wp.y)
                wp.y = visY;
            return wp;
        }

        public void OnAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            bool manslayer = OkadaCommon.HasManslayer(unit);
            Vector3 worldPos = GroundWorld(ev.Position);
            Quaternion facingRot = WorldScale.ToRotation(unit.Facing, e.Transform != null ? e.Transform.rotation : Quaternion.identity);

            switch (ev.SecondaryId)
            {
                case OkadaCues.QBlink:
                {
                    if (hidden) break;
                    var q = OkadaQ.Of(unit);
                    Vector3 startPos = q != null ? WorldScale.ToWorld(q.BlinkStartOrigin) : worldPos;
                    Quaternion sRot = q != null ? WorldScale.ToRotation(q.DashDirection, facingRot) : facingRot;
                    OkadaVfxEngine.SpawnQReverseBlink(unit.Id, startPos, worldPos, sRot, q?.DashManslayer == true || manslayer);
                    PlaySound(e, "Okada/okada_blink", 0.85f);
                    break;
                }

                case OkadaCues.QPierce:
                    if (!hidden) PlaySound(e, "Okada/okada_pierce", 0.85f);
                    break;

                case OkadaCues.QClonePierceLeft:
                case OkadaCues.QClonePierceRight:
                {
                    if (hidden) break;
                    var q = OkadaQ.Of(unit);
                    System.Numerics.Vector2 dir = unit.Facing;
                    bool red = manslayer;
                    if (q != null)
                    {
                        dir = ev.SecondaryId == OkadaCues.QClonePierceLeft
                            ? OkadaCommon.SafeDir(q.CloneLeftEnd - q.CloneLeftStart, unit.Facing)
                            : OkadaCommon.SafeDir(q.CloneRightEnd - q.CloneRightStart, unit.Facing);
                        red = q.ClonesManslayer || manslayer;
                    }
                    Quaternion rot = WorldScale.ToRotation(dir, facingRot);
                    OkadaVfxEngine.SpawnDashBurst(unit.Id, worldPos, rot, red, isFinish: false);
                    break;
                }

                case OkadaCues.QHit:
                    if (!hidden)
                    {
                        OkadaVfxEngine.SpawnImpactSlash(unit.Id, worldPos, facingRot, manslayer, scale: 1.30f);
                        if (manslayer) owner.SpawnTimed(ComboBloodMistVfx, unit, -1, null, 1.4f, worldPos + Vector3.up * 0.5f, Quaternion.identity);
                        PlaySound(e, "Okada/okada_dash_slash_enemy", 0.90f);
                        if (own) FollowCamera.Shake(7.5f, 0.14f);
                    }
                    break;

                case OkadaCues.WSlash:
                    if (!hidden)
                    {
                        OkadaVfxEngine.SpawnFeintSlash(unit.Id, worldPos, facingRot, manslayer, isCounter: false);
                        PlaySound(e, "Okada/okada_e_slash", 0.85f);
                        if (own) FollowCamera.Shake(6.0f, 0.12f);
                    }
                    break;

                case OkadaCues.WCloneStart:
                    if (!hidden) PlaySound(e, "Okada/okada_blink", 0.75f);
                    break;

                case OkadaCues.WCloneSlash:
                    if (!hidden)
                    {
                        float charge = OkadaW.Of(unit)?.LastTriggeredCharge ?? 0f;
                        OkadaVfxEngine.SpawnFeintSlash(unit.Id, worldPos, facingRot, manslayer, isCounter: true);
                        if (charge >= 0.45f)
                            OkadaVfxEngine.SpawnImpactSlash(unit.Id, worldPos, facingRot, manslayer, scale: 1.15f + 0.40f * charge);
                        PlaySound(e, "Okada/okada_dash_slash_1", 0.90f);
                        PlaySound(e, "Okada/okada_dash_slash_enemy", 0.85f);
                        if (own) FollowCamera.Shake(8.0f + 3.5f * charge, 0.16f + 0.05f * charge);
                    }
                    break;

                case OkadaCues.WSwap:
                {
                    if (hidden) break;
                    var w = OkadaW.Of(unit);
                    float charge = w?.LastTriggeredCharge ?? 0f;
                    Vector3 oldPos = w != null ? WorldScale.ToWorld(w.LastSwapOrigin) : worldPos;
                    OkadaVfxEngine.SpawnFeintSwap(unit.Id, oldPos, worldPos, facingRot, manslayer);
                    if (charge >= 0.45f)
                        OkadaVfxEngine.SpawnImpactSlash(unit.Id, worldPos, facingRot, manslayer, scale: 1.20f + 0.40f * charge);
                    PlayActionClipAt(e, unit, "diagonal_slash", 0.08f, 0.45f, 1.55f, -1f, fade: 0.02f);
                    PlaySound(e, "Okada/okada_blink", 0.90f);
                    PlaySound(e, "Okada/okada_e_slash", 0.90f);
                    if (own) FollowCamera.Shake(8.5f + 3.5f * charge, 0.16f + 0.05f * charge);
                    break;
                }

                case OkadaCues.EIaidoStance:
                    if (!hidden) PlaySound(e, "Okada/okada_sword_draw", 0.82f);
                    break;

                case OkadaCues.EIaidoDash:
                {
                    if (hidden) break;
                    var okE = OkadaE.Of(unit);
                    bool red = okE?.DashManslayer == true || manslayer;
                    bool isCounter = okE?.DashWasCounter == true;
                    float charge = okE?.DashChargeFraction ?? 0f;
                    float dashDur = unit.Dash != null ? Mathf.Clamp(unit.Dash.Params.Duration, 0.16f, 0.55f) : 0.28f;
                    PlayActionClipAt(e, unit, "pierce_jump", 0f, dashDur + 0.08f, 1.35f, -1f, fade: 0.02f);
                    OkadaVfxEngine.SpawnIaidoDash(unit.Id, worldPos, facingRot, red, isCounter, charge);
                    PlaySound(e, "Okada/okada_pierce", 0.90f);
                    PlaySound(e, manslayer ? "Okada/okada_e2" : "Okada/okada_e", 0.85f);
                    if (own) FollowCamera.Shake((isCounter ? 9.5f : 7.0f) + 4.0f * charge, 0.16f + 0.06f * charge);
                    break;
                }

                case OkadaCues.EIaidoHit:
                    if (!hidden)
                    {
                        float charge = OkadaE.Of(unit)?.DashChargeFraction ?? 0f;
                        OkadaVfxEngine.SpawnImpactSlash(unit.Id, worldPos, facingRot, manslayer, scale: 1.30f + 0.45f * charge);
                        if (manslayer) owner.SpawnTimed(ComboBloodMistVfx, unit, -1, null, 1.6f, worldPos + Vector3.up * 0.5f, Quaternion.identity);
                        PlaySound(e, "Okada/okada_dash_slash_enemy", 0.92f);
                        PlaySound(e, "Okada/okada_e_slash", 0.85f);
                        if (own) FollowCamera.Shake(8.5f + 4.5f * charge, 0.18f + 0.06f * charge);
                    }
                    break;

                case OkadaCues.FCloneSpawn:
                    if (!hidden) PlaySound(e, "Okada/okada_sword_draw", 0.85f);
                    break;

                case OkadaCues.FCloneDash:
                    if (!hidden)
                    {
                        PlaySound(e, "Okada/okada_blink", 0.85f);
                        PlaySound(e, "Okada/okada_dash_slash_1", 0.85f);
                    }
                    break;

                case OkadaCues.FCloneHit:
                {
                    var okF = OkadaF.Of(unit);
                    Vector3 p0 = okF != null ? WorldScale.ToWorld(okF.Phantom0Start) : worldPos + Vector3.left * 3f;
                    Vector3 p1 = okF != null ? WorldScale.ToWorld(okF.Phantom1Start) : worldPos + Vector3.right * 3f;
                    Vector3 p2 = okF != null ? WorldScale.ToWorld(okF.Phantom2Start) : worldPos;
                    int cnt = okF != null && okF.PhantomCount > 0 ? okF.PhantomCount : 2;
                    bool red = okF?.CloneManslayer == true || manslayer;
                    OkadaVfxEngine.SpawnPincerSnap(unit.Id, worldPos, p0, p1, p2, cnt, red);
                    if (red) owner.SpawnTimed(ComboBloodMistVfx, unit, -1, null, 1.8f, worldPos + Vector3.up * 0.4f, Quaternion.identity);
                    PlaySound(e, "Okada/okada_ult_last_1", 0.90f);
                    PlaySound(e, "Okada/okada_dash_slash_enemy", 0.85f);
                    if (own) FollowCamera.Shake(10.5f, 0.22f);
                    break;
                }

                case OkadaCues.RStart:
                {
                    bool red = OkadaR.Of(unit)?.Berserkered == true || manslayer;
                    OkadaVfxEngine.SpawnCrossLeapTakeoff(unit.Id, worldPos, facingRot, red);
                    PlaySound(e, "Okada/okada_sword_draw", 0.90f);
                    PlaySound(e, "Okada/okada_blink", 0.85f);
                    if (own) FollowCamera.Shake(8.0f, 0.18f);
                    break;
                }

                case OkadaCues.RStrike:
                {
                    bool red = OkadaR.Of(unit)?.Berserkered == true || manslayer;
                    int idx = rStrikeAnimCounter++;
                    OkadaVfxEngine.SpawnDomainSlash(unit.Id, worldPos, idx, red);
                    rStrikeSoundCounter = (rStrikeSoundCounter % 3) + 1;
                    PlaySound(e, $"Okada/okada_ult_{rStrikeSoundCounter}", 0.72f);
                    break;
                }

                case OkadaCues.RLastStrikeHit:
                {
                    bool red = OkadaR.Of(unit)?.Berserkered == true || manslayer;
                    Vector3 okPos = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
                    OkadaVfxEngine.SpawnDomainEmergeFinisher(unit.Id, worldPos, okPos, red);
                    if (red) owner.SpawnTimed(ComboBloodMistVfx, unit, -1, null, 2.2f, okPos + Vector3.up * 0.5f, Quaternion.identity);
                    if (!hidden) PlayActionClipAt(e, unit, "attack_jump", 0.48f, 0.65f, 1.45f, -1f, fade: 0.02f);
                    PlaySound(e, "Okada/okada_ult_last_1", 0.95f);
                    PlaySound(e, "Okada/okada_ult_last_2", 0.95f);
                    PlaySound(e, "Okada/okada_e_slash", 0.90f);
                    if (own) FollowCamera.Shake(15.0f, 0.34f);
                    break;
                }

                case OkadaCues.RBroken:
                    if (!hidden) PlaySound(e, "Okada/okada_death_01", 0.45f);
                    break;

                case OkadaCues.GStalkReady:
                    if (!hidden)
                        owner.SpawnTimed(ComboFlashVfx, unit, -1, null, 1.2f, worldPos, facingRot);
                    break;

                case OkadaCues.GSlash1:
                case OkadaCues.GSlash2:
                case OkadaCues.GSlash3:
                {
                    if (hidden) break;
                    SpawnDashSlashBurst(owner, unit, worldPos + Vector3.up * 0.5f, manslayer);
                    SpawnComboBlood(owner, unit, worldPos, facingRot, withMist: true);
                    if (ev.SecondaryId == OkadaCues.GSlash1)
                    {
                        PlayActionClipAt(e, unit, "diagonal_slash", 0f, 0.30f, 3.0f, -1f, ignoresStun: true, ignoresInterrupt: true, fade: 0.01f);
                        PlaySound(e, "Okada/okada_combo_strike_1", 0.90f);
                        PlaySound(e, "Okada/okada_combo_slash_1", 0.85f);
                    }
                    else if (ev.SecondaryId == OkadaCues.GSlash2)
                    {
                        PlayActionClipAt(e, unit, "attack_horizontal_3", 0f, 0.30f, 3.0f, -1f, ignoresStun: true, ignoresInterrupt: true, fade: 0.01f);
                        PlaySound(e, "Okada/okada_combo_slash_2", 0.85f);
                    }
                    else
                    {
                        PlayActionClipAt(e, unit, "stand_pierce_long_jopa", 0f, 0.65f, 1.5f, -1f, ignoresStun: true, ignoresInterrupt: true, fade: 0.01f);
                        PlaySound(e, "Okada/okada_combo_strike_2", 0.90f);
                        PlaySound(e, "Okada/okada_combo_slash_3", 0.85f);
                    }
                    if (own) FollowCamera.Shake(9f, 0.18f);
                    break;
                }

                case OkadaCues.GPierce4:
                {
                    if (hidden) break;
                    Vector3 p = worldPos + Vector3.up * 1.3f;
                    var fx = owner.SpawnTimed(manslayer ? PierceRedVfx : PierceBlueVfx, unit, -1, null, 1.6f, p, facingRot);
                    fx?.SetControlPoint(1, p, facingRot);
                    SpawnComboBlood(owner, unit, worldPos + facingRot * Vector3.forward * 2.0f, facingRot, withMist: false);
                    PlaySound(e, "Okada/okada_combo_slash_3", 0.85f);
                    break;
                }

                case OkadaCues.GFinisherWindup:
                    if (!hidden)
                        PlayActionClipAt(e, unit, "attack_up_jopa", 0f, 0.80f, 1.4f, -1f, ignoresStun: true, ignoresInterrupt: true, fade: 0.02f);
                    break;

                case OkadaCues.GBloodFinisher:
                    if (!hidden)
                    {
                        owner.SpawnTimed(ComboBloodVfx, unit, -1, null, 2.8f, worldPos, facingRot);
                        PlaySound(e, "Okada/okada_combo_strike_3", 0.95f);
                        PlaySound(e, "Okada/okada_combo_slash_4", 0.90f);
                        PlaySound(e, "Okada/okada_combo_blood", 0.90f);
                        PlaySound(e, "Okada/okada_combo_blood_2", 0.85f);
                        if (own) FollowCamera.Shake(17f, 0.40f);
                    }
                    break;

                // D — Blade Deflect Parry cues (unmistakable upright katana block on guard_up_r -> sharp counter deflect)
                case OkadaCues.DParryStart:
                    if (!hidden)
                    {
                        float stanceDur = OkadaD.Of(unit)?.ParryTotalDuration ?? 0.60f;
                        // Wide crouched stance raising katana straight up in front of face (guard_up_r: 0.93 s).
                        PlayActionClipAt(e, unit, "guard_up_r", 0.04f, stanceDur + 0.08f, 0.85f, -1f, fade: 0.02f);
                        PlaySound(e, "Okada/okada_sword_draw", 0.80f);
                    }
                    break;

                case OkadaCues.DParryHigh:
                case OkadaCues.DParryEvade:
                case OkadaCues.DParryLow:
                {
                    if (hidden) break;
                    // Sharp deflect snap out of the high guard: side-evade sweep or low power parry.
                    string deflectClip = ev.SecondaryId == OkadaCues.DParryLow ? "guard_low_r" : "guard_low_l";
                    PlayActionClipAt(e, unit, deflectClip, 0.05f, 0.45f, 1.45f, -1f, fade: 0.02f);
                    OkadaVfxEngine.SpawnParryClash(unit.Id, worldPos, facingRot, manslayer);
                    PlaySound(e, "Okada/okada_dash_slash_enemy", 0.90f);
                    PlaySound(e, ev.SecondaryId == OkadaCues.DParryEvade ? "Okada/okada_blink" : "Okada/okada_sword_draw", 0.80f);
                    if (own) FollowCamera.Shake(8.0f, 0.16f);
                    break;
                }

                case OkadaCues.DParryPierced:
                    if (!hidden)
                    {
                        PlayActionClipAt(e, unit, "knockdown_standup", 0.05f, 0.75f, 1.25f, -1f, fade: 0.04f);
                        PlaySound(e, "Okada/okada_death_01", 0.55f);
                        if (own) FollowCamera.Shake(10f, 0.22f);
                    }
                    break;

                // R — Hybrid Shimatsuken cues (bespoke Sumi-E Hitokiri procedural VFX + seamless mocap)
                case OkadaCues.ShimatsukenSteal:
                    if (!hidden)
                    {
                        OkadaVfxEngine.SpawnStealAbsorption(unit.Id, worldPos);
                        PlaySound(e, "Okada/okada_r2", 0.80f);
                    }
                    break;

                case OkadaCues.ShimatsukenDashStart:
                    if (!hidden)
                    {
                        float dashDur = unit.Dash != null ? Mathf.Clamp(unit.Dash.Params.Duration, 0.18f, 0.75f) : 0.38f;
                        PlayActionClipAt(e, unit, "dash_run", 0f, dashDur, 1.35f, -1f, fade: 0.02f);
                        OkadaVfxEngine.SpawnDashBurst(unit.Id, worldPos, facingRot, manslayer, isFinish: false);
                        PlaySound(e, "Okada/okada_sword_draw", 0.85f);
                        PlaySound(e, "Okada/okada_dash_test", 0.80f);
                        PlaySound(e, manslayer ? "Okada/okada_w2" : "Okada/okada_w", 0.85f);
                        if (own) FollowCamera.Shake(6.5f, 0.14f);
                    }
                    break;

                case OkadaCues.ShimatsukenDashSlash:
                    if (!hidden)
                    {
                        OkadaVfxEngine.SpawnImpactSlash(unit.Id, worldPos, facingRot, crimson: manslayer, scale: 1.25f);
                        SpawnDashSlashBurst(owner, unit, worldPos + Vector3.up * 0.55f, red: manslayer);
                        PlaySound(e, "Okada/okada_dash_slash_1", 0.90f);
                        if (own) FollowCamera.Shake(7.5f, 0.14f);
                    }
                    break;

                case OkadaCues.ShimatsukenDashEnd:
                    if (!hidden)
                    {
                        PlayActionClipAt(e, unit, "dash_end", 0.05f, 0.46f, 1.35f, -1f, fade: 0.03f);
                        OkadaVfxEngine.SpawnDashBurst(unit.Id, worldPos, facingRot, manslayer, isFinish: true);
                        PlaySound(e, "Okada/okada_e_slash", 0.75f);
                    }
                    break;

                case OkadaCues.ShimatsukenWindCast:
                {
                    if (hidden) break;
                    OkadaVfxEngine.SpawnWindCastArc(unit.Id, worldPos, facingRot, manslayer);
                    PlaySound(e, "Okada/okada_pierce", 0.90f);
                    PlaySound(e, "Okada/okada_e_slash", 0.95f);
                    PlaySound(e, "Okada/okada_ult_last_1", 0.70f);
                    if (own) FollowCamera.Shake(9.0f, 0.18f);
                    break;
                }

                case OkadaCues.ShimatsukenWindHit:
                    if (!hidden)
                    {
                        OkadaVfxEngine.SpawnImpactSlash(unit.Id, worldPos, facingRot, manslayer, scale: 1.35f);
                        if (manslayer) owner.SpawnTimed(ComboBloodMistVfx, unit, -1, null, 1.5f, worldPos + Vector3.up * 0.5f, Quaternion.identity);
                        PlaySound(e, "Okada/okada_dash_slash_enemy", 0.92f);
                        PlaySound(e, "Okada/okada_combo_slash_1", 0.75f);
                        if (own) FollowCamera.Shake(8.0f, 0.16f);
                    }
                    break;

                case OkadaCues.ShimatsukenAmbushBlink:
                    if (!hidden)
                    {
                        PlaySound(e, "Okada/okada_blink", 0.90f);
                        if (manslayer) owner.SpawnTimed(ComboFlashVfx, unit, -1, null, 0.9f, worldPos, facingRot);
                    }
                    break;

                case OkadaCues.ShimatsukenAmbushStrike:
                {
                    if (hidden) break;
                    var shim = OkadaShimatsuken.Of(unit);
                    Vector3 startPos = shim != null ? WorldScale.ToWorld(shim.LastBlinkOrigin) : worldPos;
                    OkadaVfxEngine.SpawnBlinkAmbush(unit.Id, startPos, worldPos, facingRot, manslayer);
                    if (manslayer) owner.SpawnTimed(ComboBloodMistVfx, unit, -1, null, 1.8f, worldPos + Vector3.up * 0.6f, Quaternion.identity);
                    PlayActionClipAt(e, unit, "attack_up", 0.36f, 0.56f, 1.35f, -1f, fade: 0.02f);
                    PlaySound(e, manslayer ? "Okada/okada_q2" : "Okada/okada_q", 0.90f);
                    PlaySound(e, "Okada/okada_e_slash", 0.90f);
                    if (own) FollowCamera.Shake(10.5f, 0.22f);
                    break;
                }

                case OkadaCues.ShimatsukenCrossLeap:
                    if (!hidden)
                    {
                        OkadaVfxEngine.SpawnCrossLeapTakeoff(unit.Id, worldPos, facingRot, manslayer);
                        PlayActionClipAt(e, unit, "attack_jump", 0.16f, 0.72f, 1.05f, -1f, fade: 0.02f);
                        PlaySound(e, "Okada/okada_blink", 0.85f);
                        PlaySound(e, "Okada/okada_sword_draw", 0.85f);
                    }
                    break;

                case OkadaCues.ShimatsukenCrossCleaver:
                {
                    if (hidden) break;
                    OkadaVfxEngine.SpawnCrossCleaverX(unit.Id, worldPos, facingRot, manslayer, scale: 1.0f);
                    if (manslayer) owner.SpawnTimed(ComboBloodMistVfx, unit, -1, null, 2.0f, worldPos + Vector3.up * 0.3f, Quaternion.identity);
                    PlayActionClipAt(e, unit, "attack_jump", 0.50f, 0.65f, 1.45f, -1f, fade: 0.02f);
                    PlaySound(e, "Okada/okada_ult_last_1", 0.95f);
                    PlaySound(e, "Okada/okada_e_slash", 0.90f);
                    if (own) FollowCamera.Shake(14.0f, 0.28f);
                    break;
                }

                case OkadaCues.ShimatsukenCrossClone:
                    if (!hidden)
                    {
                        OkadaVfxEngine.SpawnCrossCleaverX(unit.Id, worldPos, facingRot, crimson: manslayer, scale: 0.82f);
                        PlaySound(e, "Okada/okada_dash_slash_2", 0.85f);
                    }
                    break;

                case OkadaCues.ShimatsukenFlurry1:
                {
                    if (hidden) break;
                    int pulseIdx = rStrikeAnimCounter++;
                    OkadaVfxEngine.SpawnTempestPulse(unit.Id, worldPos, pulseIdx, isFinal: false, crimson: manslayer);
                    SpawnDashSlashBurst(owner, unit, worldPos + Vector3.up * 0.6f, red: manslayer);
                    PlayActionClipAt(e, unit, OkadaCloneRig.FastSlashClip(pulseIdx), 0f, 0.18f, 6.5f, -1f, fade: 0.01f);
                    PlaySound(e, pulseIdx % 2 == 0 ? "Okada/okada_combo_slash_1" : "Okada/okada_combo_slash_2", 0.85f);
                    if (own) FollowCamera.Shake(6.5f, 0.12f);
                    break;
                }

                case OkadaCues.ShimatsukenFlurry2:
                {
                    if (hidden) break;
                    OkadaVfxEngine.SpawnTempestPulse(unit.Id, worldPos, rStrikeAnimCounter++, isFinal: true, crimson: manslayer);
                    if (manslayer) owner.SpawnTimed(ComboBloodMistVfx, unit, -1, null, 2.0f, worldPos + Vector3.up * 0.5f, Quaternion.identity);
                    PlayActionClipAt(e, unit, "diagonal_slash", 0.12f, 0.55f, 1.55f, -1f, fade: 0.02f);
                    PlaySound(e, "Okada/okada_combo_slash_4", 0.95f);
                    PlaySound(e, "Okada/okada_ult_last_2", 0.90f);
                    if (own) FollowCamera.Shake(13.5f, 0.28f);
                    break;
                }

                case OkadaCues.ShimatsukenDelayedMark:
                {
                    if (hidden) break;
                    OkadaVfxEngine.SpawnDelayedMarkSlash(unit.Id, worldPos, facingRot, manslayer);
                    PlaySound(e, "Okada/okada_e_slash", 0.85f);
                    PlaySound(e, "Okada/okada_dash_slash_1", 0.80f);
                    break;
                }

                case OkadaCues.ShimatsukenDelayedDetonate:
                    if (!hidden)
                    {
                        PlaySound(e, "Okada/okada_sword_draw", 0.85f);
                        PlaySound(e, "Okada/okada_combo_strike_3", 0.90f);
                    }
                    break;

                case OkadaCues.ShimatsukenDelayedBoom:
                    if (!hidden)
                    {
                        OkadaVfxEngine.SpawnBloodDetonation(unit.Id, worldPos, facingRot, manslayer);
                        if (manslayer) owner.SpawnTimed(ComboBloodMistVfx, unit, -1, null, 2.2f, worldPos + Vector3.up * 0.4f, Quaternion.identity);
                        PlaySound(e, "Okada/okada_combo_blood", 0.95f);
                        PlaySound(e, "Okada/okada_combo_slash_4", 0.90f);
                        if (own) FollowCamera.Shake(14.0f, 0.30f);
                    }
                    break;
            }
        }

        static void SpawnDashSlashBurst(UnitViews owner, Unit unit, Vector3 pos, bool red)
        {
            var fx = owner.SpawnTimed(red ? DashSlashesRedVfx : DashSlashesBlueVfx, unit, -1, null, 0.9f, pos, Quaternion.identity);
            if (fx != null)
            {
                fx.SetControlPoint(1, pos, Quaternion.identity);
                fx.SetControlPoint(2, pos, Quaternion.identity);
                fx.SetControlPoint(7, pos, Quaternion.identity);
            }
        }

        static void SpawnComboBlood(UnitViews owner, Unit unit, Vector3 pos, Quaternion rot, bool withMist)
        {
            var b1 = owner.SpawnTimed(ComboBloodPhantomVfx, unit, -1, null, 2.2f, pos, rot);
            b1?.SetControlPoint(1, pos, rot);
            if (withMist)
                owner.SpawnTimed(ComboBloodMistVfx, unit, -1, null, 2.4f, pos, Quaternion.identity);
        }

        public bool StepHeroView(UnitViews owner, Entry e, int entryIndex, Simulation drawnWorld, Unit unit,
            bool hidden, bool ownHeroUnit, Unit ownUnit, float unitSpeed)
        {
            if (unit == null) return false;
            Vector3 unitPos = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
            Quaternion unitRot = e.Transform != null ? e.Transform.rotation : WorldScale.ToRotation(unit.Facing, Quaternion.identity);
            bool manslayer = OkadaCommon.HasManslayer(unit);

            // 1. Manslayer ambient aura (uses C_INIT_CreateOnModel on CP0)
            SyncLoopEffect(ref manslayerLoopFx, !hidden && unit.IsAlive && manslayer,
                ManslayerAmbientVfx, unit.Id, unitPos, unitRot,
                onSpawn: fx => BindParticleModel(fx, e));

            // 2. Active Q, W, or Shimatsuken dash trail vs CrossCleaver airborne leap aura (NEVER show dash cone/vpcf while leaping!)
            var dashAb = unit.Dash != null && (uint)unit.Dash.AbilityIndex < (uint)unit.Abilities.Count
                ? unit.Abilities[unit.Dash.AbilityIndex] : null;
            bool inLeap = !hidden && unit.IsAlive && dashAb is OkadaShimatsuken shimLeap && shimLeap.LeapActive;
            drawLeapAuraNow = inLeap;
            if (inLeap && dashAb is OkadaShimatsuken lp)
            {
                leapAuraPos = unitPos;
                leapAuraRot = unitRot;
                leapLandingPos = WorldScale.ToWorld(lp.LeapTargetPos);
                float dur = unit.Dash != null && unit.Dash.Params.Duration > 1e-4f ? unit.Dash.Params.Duration : 0.35f;
                leapFrac = unit.Dash != null ? Mathf.Clamp01(unit.Dash.Elapsed / dur) : 0.5f;
                leapRed = manslayer;
            }

            bool inDashTrail = !hidden && unit.IsAlive && !inLeap && (dashAb is OkadaQ || dashAb is OkadaE || dashAb is OkadaShimatsuken);
            drawDashConeNow = inDashTrail;
            if (inDashTrail)
            {
                dashConePos = unitPos;
                dashConeRot = unitRot;
                dashConeRed = manslayer;
                dashConeScale = dashAb is OkadaShimatsuken || dashAb is OkadaE ? 1.18f : 1.05f;
                dashEmitRapidSlashes = dashAb is OkadaShimatsuken || dashAb is OkadaQ || dashAb is OkadaE;
            }
            if (inDashTrail && dashLoopFx != null && dashLoopWasRed != manslayer)
            {
                if (dashLoopFx.IsAlive) dashLoopFx.Stop();
                dashLoopFx = null;
            }
            if (inDashTrail) dashLoopWasRed = manslayer;
            SyncLoopEffect(ref dashLoopFx, inDashTrail, manslayer ? DashRedVfx : DashBlueVfx,
                unit.Id, HitPos(e), unitRot);

            // 4. Combo G ally-only activation radius circle during Arming / Stalking
            var combo = OkadaCombo.Of(unit);
            bool allyViewer = ownUnit == null || ownUnit.Team == unit.Team;
            bool showComboCircle = !hidden && unit.IsAlive && allyViewer && combo != null
                && (combo.Stage == OkadaComboStage.Arming || combo.Stage == OkadaComboStage.Stalking);
            SyncLoopEffect(ref comboCircleLoopFx, showComboCircle, BasicCircleVfx, unit.Id,
                unitPos + Vector3.up * 0.05f, Quaternion.identity,
                onSpawn: fx =>
                {
                    VfxPlayer.SetControlPointValue(fx, 1, new Vector3(0.7f, 0.1f, 0.2f));
                    VfxPlayer.SetControlPointValue(fx, 2, new Vector3(combo.ActivationRadius - 100f, combo.MaxInvisDuration, 0f));
                });

            // 4b. Active D parry stance calligraphy ring + upright blade guard arc
            var okD = OkadaD.Of(unit);
            drawParryRingNow = !hidden && unit.IsAlive && okD != null && okD.IsParryActive && !okD.ParryStoleThisCast;
            if (drawParryRingNow)
            {
                parryRingPos = unitPos;
                parryRingRot = unitRot;
                parryRingFrac = okD.ParryTotalDuration > 1e-4f ? okD.ParryRemaining / okD.ParryTotalDuration : 1f;
            }

            // 4c. Active W decoy proximity trap ring & real E iaido stance ring (identical 1:1 visual for mindgames!)
            var okW = OkadaW.Of(unit);
            drawDecoyRingNow = !hidden && unit.IsAlive && okW != null && okW.DecoyActive;
            if (drawDecoyRingNow)
            {
                decoyRingPos = GroundWorld(okW.DecoyPos);
                decoyRingRad = okW.CloneTriggerRadius * WorldScale.MetersPerUnit;
                decoyRingRed = okW.DecoyManslayer;
            }

            var okE = OkadaE.Of(unit);
            drawIaidoRingNow = !hidden && unit.IsAlive && okE != null && okE.StanceActive;
            if (drawIaidoRingNow)
            {
                iaidoRingPos = unitPos;
                iaidoRingRad = okE.TriggerRadius * WorldScale.MetersPerUnit;
                iaidoRingRed = okE.StanceManslayer;
            }

            // 4d. Active F Hitokiri Pincers charging telegraph & tension lines (visible to enemies too!)
            var okF = OkadaF.Of(unit);
            drawPincerTelegraphNow = unit.IsAlive && okF != null && okF.CloneStage == OkadaFCloneStage.Charging && okF.PhantomCount > 0;
            if (drawPincerTelegraphNow)
            {
                pincerCenter = GroundWorld(okF.Center);
                pincerP0 = GroundWorld(okF.Phantom0Start);
                pincerP1 = GroundWorld(okF.Phantom1Start);
                pincerP2 = GroundWorld(okF.Phantom2Start);
                pincerCount = okF.PhantomCount;
                pincerRad = okF.EffectiveRadius(unit) * WorldScale.MetersPerUnit;
                pincerChargeFrac = okF.ClonesDelay > 1e-4f ? Mathf.Clamp01(1f - okF.CloneTimer / okF.ClonesDelay) : 1f;
                pincerRed = okF.CloneManslayer;
            }

            // 4e. Active T Domain of Silence boundary dome (visible to ALL teams even while Okada is invisible inside!)
            var okR = OkadaR.Of(unit);
            drawDomainNow = unit.IsAlive && okR != null && okR.IsActive;
            if (drawDomainNow)
            {
                domainOwnerUnitId = unit.Id;
                domainCenterPos = GroundWorld(okR.DomainCenter);
                domainRadMeters = okR.EffectiveDomainRadius(unit) * WorldScale.MetersPerUnit;
                domainRemFrac = okR.DomainTotalDuration > 1e-4f ? Mathf.Clamp01(okR.DomainRemaining / okR.DomainTotalDuration) : 1f;
                domainRed = okR.Berserkered;
            }

            // 5. Yellow 9 (SA2) Sky on that Day overhead reveal eyes & DelayedCut blood-scar markers
            bloodScarRed = manslayer;
            SyncSkyRevealEyes(drawnWorld, unit, ownUnit);
            SyncDelayedCutMarks(drawnWorld, unit, ownUnit);

            // 6. Flanking / dash / omnislash clones
            clones.Sync(owner, unit, hidden, manslayer);

            // 7. Fiery glowing eye under the kasa hat (flares crimson during Manslayer or while holding a stolen move)
            bool eyeFlare = manslayer || OkadaShimatsuken.Of(unit)?.HasStolenMove == true;
            SyncEyeGlow(e, !hidden && unit.IsAlive, eyeFlare);
            return false;
        }

        void SyncEyeGlow(Entry e, bool visible, bool manslayer)
        {
            if (!visible || e.UsingTranslucentMaterials || e.RenderedAlpha < 0.999f || e.RenderedTint != Color.white)
            {
                ClearEyeGlow();
                return;
            }
            if (!searchedEyeGlow && e.Renderers != null)
            {
                searchedEyeGlow = true;
                for (int i = 0; i < e.Renderers.Length; i++)
                {
                    var r = e.Renderers[i];
                    if (r != null && r.name == "Okada_EyeGlow")
                    {
                        eyeGlowRenderer = r;
                        break;
                    }
                }
            }
            if (eyeGlowRenderer == null) return;
            if (eyeGlowLit && eyeGlowWasManslayer == manslayer) return;

            eyeGlowBlock ??= new MaterialPropertyBlock();
            eyeGlowBlock.Clear();
            eyeGlowBlock.SetVector(EmissionRectId, FullUvRect);
            eyeGlowBlock.SetVector(EmissionColorId, manslayer ? EyeGlowManslayer : EyeGlowNormal);
            eyeGlowRenderer.SetPropertyBlock(eyeGlowBlock, 0);
            eyeGlowLit = true;
            eyeGlowWasManslayer = manslayer;
        }

        void ClearEyeGlow()
        {
            if (eyeGlowLit && eyeGlowRenderer != null)
                eyeGlowRenderer.SetPropertyBlock(null, 0);
            eyeGlowLit = false;
        }

        void SyncSkyRevealEyes(Simulation world, Unit ownerUnit, Unit viewer)
        {
            if (world == null || ownerUnit == null) return;
            bool allied = viewer == null || viewer.Team == ownerUnit.Team;

            staleEyeIds.Clear();
            foreach (var kv in skyEyeFxByUnit) staleEyeIds.Add(kv.Key);

            if (allied && ownerUnit.IsAlive)
            {
                for (int i = 0; i < world.Units.Count; i++)
                {
                    var u = world.Units[i];
                    if (!u.IsAlive || u.Team == ownerUnit.Team) continue;
                    var mod = u.FindModifier<OkadaSkyVisionModifier>();
                    if (mod == null || mod.Caster == null || mod.Caster.Id != ownerUnit.Id) continue;

                    staleEyeIds.Remove(u.Id);
                    skyEyeFxByUnit.TryGetValue(u.Id, out var fx);
                    // Matches Dota PATTACH_OVERHEAD_FOLLOW (~2.0 m + vpcf +1.00 m offset).
                    Vector3 over = WorldScale.ToWorld(u.Position) + Vector3.up * 2.0f;
                    SyncLoopEffect(ref fx, true, OverheadEyeVfx, u.Id, over, Quaternion.identity,
                        onSpawn: spawned =>
                        {
                            VfxPlayer.SetControlPointValue(spawned, 1, new Vector3(1f, 0.1f, 0.1f));
                            VfxPlayer.SetControlPointValue(spawned, 2, new Vector3(OkadaTalents.SkyVisionDuration, 0f, 0f));
                        });
                    skyEyeFxByUnit[u.Id] = fx;
                }
            }

            for (int i = 0; i < staleEyeIds.Count; i++)
            {
                int id = staleEyeIds[i];
                if (skyEyeFxByUnit.TryGetValue(id, out var fx))
                {
                    if (fx != null && fx.IsAlive) fx.Stop();
                    skyEyeFxByUnit.Remove(id);
                }
            }
        }

        void SyncDelayedCutMarks(Simulation world, Unit ownerUnit, Unit viewer)
        {
            bloodScarDrawPositions.Clear();
            if (world == null || ownerUnit == null || !ownerUnit.IsAlive) return;

            for (int i = 0; i < world.Units.Count; i++)
            {
                var u = world.Units[i];
                if (!u.IsAlive || u.Team == ownerUnit.Team) continue;
                var mod = u.FindModifier<OkadaDelayedCutModifier>();
                if (mod == null || mod.Caster == null || mod.Caster.Id != ownerUnit.Id) continue;
                if (viewer != null && !world.IsVisibleToTeam(u, viewer.Team)) continue;
                bloodScarDrawPositions.Add(WorldScale.ToWorld(u.Position));
            }
        }

        void StopLoops()
        {
            StopFx(ref manslayerLoopFx);
            StopFx(ref dashLoopFx);
            StopFx(ref comboCircleLoopFx);
            drawParryRingNow = false;
            drawDashConeNow = false;
            drawLeapAuraNow = false;
            drawDecoyRingNow = false;
            drawIaidoRingNow = false;
            drawPincerTelegraphNow = false;
            drawDomainNow = false;
            domainAmbientCutTimer = 0f;
            bloodScarDrawPositions.Clear();
            foreach (var kv in skyEyeFxByUnit)
                if (kv.Value != null && kv.Value.IsAlive) kv.Value.Stop();
            skyEyeFxByUnit.Clear();
            staleEyeIds.Clear();
        }

        static void StopFx(ref VfxPlayer.Effect fx)
        {
            if (fx != null)
            {
                if (fx.IsAlive) fx.Stop();
                fx = null;
            }
        }
    }
}
