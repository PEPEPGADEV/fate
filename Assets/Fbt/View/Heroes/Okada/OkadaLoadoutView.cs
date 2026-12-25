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
        float comboBluffCamTwitch;
        int comboLastSeenBluffSeq;
        int comboCameraSideSign = 1;
        bool comboCameraHadSide;
        int lastComboCamPhase = -1;
        bool drawFgoCutNow;
        bool wantFgoSilhouetteNow;
        bool fgoCutSilhouetteActive;
        float fgoCutExecElapsed;
        bool archVictimNow;
        Vector3 impaleVictimPos;
        Vector3 impaleDir;
        float impaleGrind01;
        float impalePulse;
        Entry impaleOkadaEntry;
        Entry impaleVictimEntry;
        readonly List<(Renderer renderer, Material[] original)> savedFgoSilhouettes = new List<(Renderer, Material[])>(16);
        VfxPlayer.Effect standoffMistLoopFx;
        readonly Dictionary<int, VfxPlayer.Effect> skyEyeFxByUnit = new Dictionary<int, VfxPlayer.Effect>(8);
        readonly List<int> staleEyeIds = new List<int>(8);
        readonly List<Vector3> bloodScarDrawPositions = new List<Vector3>(8);
        struct PostureDrawEntry
        {
            public Vector3 Pos;
            public float Posture01;
            public bool Broken;
        }
        readonly List<PostureDrawEntry> postureDrawEntries = new List<PostureDrawEntry>(8);
        struct DecoyRingEntry
        {
            public Vector3 Pos;
            public float Rad;
            public bool Red;
            public bool HasChain;
            public Vector3 ChainTargetPos;
        }
        readonly List<DecoyRingEntry> decoyRings = new List<DecoyRingEntry>(OkadaTalents.PhantomIaidoMaxDecoys);
        bool drawSwapHoverNow;
        Vector3 swapHoverOkadaPos;
        Vector3 swapHoverClonePos;
        float fxClock;
        bool drawParryRingNow;
        Vector3 parryRingPos;
        Quaternion parryRingRot = Quaternion.identity;
        float parryRingFrac;
        int parryStreakForVfx;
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
        long lastSyncLungeCueTick = -1;
        int syncLungeTickCount;
        long lastHeavyCueTick = -1;

        public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
        {
            if (!resetActive) return;
            OkadaImpaleVfx.RestoreSilhouettes(savedFgoSilhouettes);
            fgoCutSilhouetteActive = false;
            drawFgoCutNow = false;
            archVictimNow = false;
            StopLoops();
            clones.HideAll();
            rStrikeAnimCounter = 0;
            rStrikeSoundCounter = 0;
            lastSyncLungeCueTick = -1;
            syncLungeTickCount = 0;
            lastHeavyCueTick = -1;
        }

        public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
        {
            OkadaImpaleVfx.RestoreSilhouettes(savedFgoSilhouettes);
            fgoCutSilhouetteActive = false;
            drawFgoCutNow = false;
            archVictimNow = false;
            StopLoops();
            ClearEyeGlow();
            searchedEyeGlow = false;
            eyeGlowRenderer = null;
            drawParryRingNow = false;
            drawDashConeNow = false;
            drawLeapAuraNow = false;
            decoyRings.Clear();
            drawSwapHoverNow = false;
            drawIaidoRingNow = false;
            drawPincerTelegraphNow = false;
            drawDomainNow = false;
            domainAmbientCutTimer = 0f;
            lastSyncLungeCueTick = -1;
            syncLungeTickCount = 0;
            lastHeavyCueTick = -1;
            bloodScarDrawPositions.Clear();
            postureDrawEntries.Clear();
            clones.Dispose();
        }

        public void OnLateUpdate(UnitViews owner, Entry e, int entryIndex)
        {
            float dt = Time.deltaTime;
            fxClock += dt;

            if (drawParryRingNow)
            {
                OkadaVfxEngine.DrawParryGuardRing(parryRingPos, parryRingRot, fxClock, parryRingFrac);
                if (parryStreakForVfx > 0)
                    OkadaTalentVfx.DrawParryStreakAura(parryRingPos, parryRingRot, parryStreakForVfx, fxClock);
            }
            if (drawDashConeNow)
                OkadaVfxEngine.DrawLiveDashCone(dashConePos, dashConeRot, fxClock, dashConeRed, dashConeScale, dashEmitRapidSlashes);
            if (drawLeapAuraNow)
                OkadaVfxEngine.DrawLiveLeapAura(leapAuraPos, leapAuraRot, leapLandingPos, leapFrac, fxClock, leapRed);
            for (int i = 0; i < decoyRings.Count; i++)
            {
                var dr = decoyRings[i];
                OkadaVfxEngine.DrawDecoyTrapRing(dr.Pos, dr.Rad, fxClock + i * 0.3f, dr.Red);
                if (dr.HasChain)
                    OkadaTalentVfx.DrawCloneChainTether(dr.Pos, dr.ChainTargetPos, fxClock, dr.Red);
            }
            if (drawSwapHoverNow)
                OkadaTalentVfx.DrawCloneSwapHover(swapHoverOkadaPos, swapHoverClonePos, fxClock);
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
            for (int i = 0; i < postureDrawEntries.Count; i++)
            {
                var pe = postureDrawEntries[i];
                OkadaTalentVfx.DrawSekiroPostureSigil(pe.Pos, pe.Posture01, pe.Broken, fxClock + i * 0.25f);
            }

            if (wantFgoSilhouetteNow)
            {
                if (!fgoCutSilhouetteActive) fgoCutSilhouetteActive = true;
                // Apply/enforce AFTER all SyncUnit calls so UnitViews can never race or overwrite materials for 1 frame!
                if (impaleOkadaEntry != null)
                    OkadaImpaleVfx.ApplyPitchBlackSilhouette(impaleOkadaEntry, savedFgoSilhouettes);
                if (impaleVictimEntry != null)
                    OkadaImpaleVfx.ApplyPitchBlackSilhouette(impaleVictimEntry, savedFgoSilhouettes);
            }
            else if (fgoCutSilhouetteActive)
            {
                fgoCutSilhouetteActive = false;
                OkadaImpaleVfx.RestoreSilhouettes(savedFgoSilhouettes);
            }

            if (archVictimNow && impaleVictimEntry != null && impaleVictimEntry.Transform != null)
            {
                // Compute absolute rotation from victim's forward (impaleDir) — NEVER multiply onto Transform.rotation
                // (which accumulates across high-FPS render frames and causes wild flicking/spinning!).
                // Smooth, weighty backward arch (10..18 deg + gentle +4 deg recoil kick on grind beats, zero jitter spasm).
                float archDeg = Mathf.Lerp(10f, 18f, Mathf.SmoothStep(0f, 1f, impaleGrind01)) + impalePulse * 4.5f;
                Vector3 fwd = impaleDir.sqrMagnitude > 1e-4f ? impaleDir : Vector3.forward;
                impaleVictimEntry.Transform.position = impaleVictimPos;
                impaleVictimEntry.Transform.rotation = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(-archDeg, 0f, 0f);
            }
            if (drawFgoCutNow)
                OkadaImpaleVfx.DrawFgoArcadeCut(fgoCutExecElapsed, fxClock);

            int frame = Time.frameCount;
            if (lastSteppedFrame != frame)
            {
                lastSteppedFrame = frame;
                OkadaVfxEngine.StepAndDraw(dt);
                OkadaTalentVfx.StepAndDraw(dt);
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

                var okG = OkadaCombo.Of(unit);
                if (okG != null && okG.IsInStandoff && anim["noble_sit"] != null)
                    return "noble_sit";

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
            unit != null && (unit.Dash != null || OkadaCombo.Of(unit)?.Active == true);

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
            else if (ab is OkadaCombo)
            {
                PlayActionClipAt(e, unit, "idiot_jump1", 0f, cast + 0.06f, 1.45f, -1f, fade: 0.02f);
                PlaySound(e, "Okada/okada_sword_draw", 0.90f);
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
                    PlayActionClipAt(e, unit, "pierce_jump", 0f, 0.36f, 1.45f, -1f, ignoresStun: true, ignoresInterrupt: true, fade: 0.02f);
                    PlaySound(e, "Okada/okada_pierce", 0.92f);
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

                case OkadaCues.QHit:
                    if (!hidden)
                    {
                        OkadaVfxEngine.SpawnImpactSlash(unit.Id, worldPos, facingRot, manslayer, scale: 1.30f);
                        if (manslayer) owner.SpawnTimed(ComboBloodMistVfx, unit, -1, null, 1.4f, worldPos + Vector3.up * 0.5f, Quaternion.identity);
                        PlaySound(e, "Okada/okada_dash_slash_enemy", 0.90f);
                        if (own) FollowCamera.Shake(7.5f, 0.14f);
                    }
                    break;

                case OkadaCues.QBrakeSlash:
                    if (!hidden)
                    {
                        OkadaVfxEngine.SpawnFeintSlash(unit.Id, worldPos, facingRot, manslayer, isCounter: true);
                        PlayActionClipAt(e, unit, "diagonal_slash", 0.08f, 0.40f, 1.55f, -1f, fade: 0.02f);
                        PlaySound(e, "Okada/okada_e_slash", 0.88f);
                        if (own) FollowCamera.Shake(7.0f, 0.14f);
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
                    if (!hidden) PlaySound(e, "Okada/okada_blink", 0.55f);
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

                case OkadaCues.WCloneSyncLunge:
                    if (!hidden)
                    {
                        float charge = OkadaW.Of(unit)?.LastTriggeredCharge ?? 0f;
                        OkadaTalentVfx.SpawnSyncCloneLungeBurst(unit.Id, worldPos, facingRot, manslayer, charge);
                        if (ev.Tick != lastSyncLungeCueTick)
                        {
                            lastSyncLungeCueTick = ev.Tick;
                            syncLungeTickCount = 0;
                        }
                        int cloneOrdinal = syncLungeTickCount++;
                        bool underHeavyFinisher = ev.Tick == lastHeavyCueTick;
                        if (cloneOrdinal == 0)
                        {
                            owner.PlayPositionalSound(
                                underHeavyFinisher ? "Okada/okada_dash_slash_2" : "Okada/okada_dash_slash_1",
                                worldPos, unit.TimeScale, unit.Id,
                                volumeScale: underHeavyFinisher ? 0.28f : 0.44f,
                                pitchScale: underHeavyFinisher ? 1.18f : 1.12f);
                        }
                        else if (cloneOrdinal == 1 && !underHeavyFinisher)
                        {
                            owner.PlayPositionalSound(
                                "Okada/okada_dash_slash_2",
                                worldPos, unit.TimeScale, unit.Id,
                                volumeScale: 0.28f,
                                pitchScale: 1.24f);
                        }
                    }
                    break;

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
                    bool withSyncClones = ev.Tick == lastSyncLungeCueTick;
                    PlaySound(e, "Okada/okada_pierce", withSyncClones ? 0.72f : 0.78f);
                    PlaySound(e, manslayer ? "Okada/okada_e2" : "Okada/okada_e", 0.66f);
                    if (own) FollowCamera.Shake((isCounter ? 9.5f : 7.0f) + 4.0f * charge, 0.16f + 0.06f * charge);
                    break;
                }

                case OkadaCues.EIaidoHit:
                    if (!hidden)
                    {
                        float charge = OkadaE.Of(unit)?.DashChargeFraction ?? 0f;
                        OkadaVfxEngine.SpawnImpactSlash(unit.Id, worldPos, facingRot, manslayer, scale: 1.30f + 0.45f * charge);
                        if (manslayer) owner.SpawnTimed(ComboBloodMistVfx, unit, -1, null, 1.6f, worldPos + Vector3.up * 0.5f, Quaternion.identity);
                        PlaySound(e, "Okada/okada_dash_slash_enemy", 0.84f);
                        PlaySound(e, "Okada/okada_e_slash", 0.70f);
                        if (own) FollowCamera.Shake(8.5f + 4.5f * charge, 0.18f + 0.06f * charge);
                    }
                    break;

                case OkadaCues.EProjectileSlice:
                    if (!hidden)
                    {
                        OkadaVfxEngine.SpawnImpactSlash(unit.Id, worldPos, facingRot, manslayer, scale: 1.05f);
                        PlaySound(e, "Okada/okada_dash_slash_1", 0.82f);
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
                    lastHeavyCueTick = ev.Tick;
                    PlaySound(e, "Okada/okada_ult_last_1", 0.82f);
                    PlaySound(e, "Okada/okada_ult_last_2", 0.78f);
                    PlaySound(e, "Okada/okada_e_slash", 0.68f);
                    if (own) FollowCamera.Shake(15.0f, 0.34f);
                    break;
                }

                case OkadaCues.RBroken:
                    if (!hidden) PlaySound(e, "Okada/okada_death_01", 0.45f);
                    break;

                case OkadaCues.GDashStart:
                    if (!hidden)
                    {
                        OkadaVfxEngine.SpawnIaidoDash(unit.Id, worldPos, facingRot, crimson: true, isCounter: true, chargeFrac: 1.0f);
                        if (own) FollowCamera.Shake(7.5f, 0.14f);
                    }
                    break;

                case OkadaCues.GStandoffStart:
                {
                    bool participant = own || (owner.ActiveOwnUnit != null && OkadaCombo.Of(unit)?.TargetId == owner.ActiveOwnUnit.Id);
                    if (!hidden)
                    {
                        // 100% native FGO Arcade sitting pose (SVT_0087_S01_NOBLE_MOT 0..380: seated on ground, red scabbard across knees, slowly raising gaze!)
                        PlayActionClipAt(e, unit, "noble_sit", 1.50f, 5.20f, 1.35f, -1f, ignoresStun: true, ignoresInterrupt: true, fade: 0.04f);
                        Vector3 okPos = e.Transform != null ? e.Transform.position : worldPos;
                        owner.SpawnTimed(ComboBloodMistVfx, unit, -1, null, 2.8f, okPos + Vector3.up * 0.25f, Quaternion.identity);
                        owner.SpawnTimed(ComboFlashVfx, unit, -1, null, 1.0f, okPos, facingRot);
                        PlaySound(e, "Okada/okada_combo_activate", 0.95f);
                        PlaySound(e, "Okada/okada_sword_draw", 0.80f);
                    }
                    if (participant) FollowCamera.Shake(8.0f, 0.16f);
                    break;
                }

                case OkadaCues.GStandoffBluff:
                {
                    bool participant = own || (owner.ActiveOwnUnit != null && OkadaCombo.Of(unit)?.TargetId == owner.ActiveOwnUnit.Id);
                    if (!hidden)
                    {
                        // Authentic seated fake-draw twitch (starts noble_spring for 0.15 s then StepHeroView snaps back into seated noble_sit!)
                        PlayActionClipAt(e, unit, "noble_spring", 0.0f, 0.15f, 0.85f, -1f, ignoresStun: true, ignoresInterrupt: true, fade: 0.01f);
                        OkadaVfxEngine.SpawnImpactSlash(unit.Id, worldPos + Vector3.up * 0.55f, facingRot, crimson: false, scale: 0.95f);
                        PlaySound(e, "Okada/okada_sword_draw", 0.92f);
                    }
                    if (participant) FollowCamera.Shake(4.8f, 0.09f);
                    break;
                }

                case OkadaCues.GCasterFlinch:
                    if (!hidden)
                    {
                        PlayActionClipAt(e, unit, "noble_spring", 0.0f, 0.12f, 0.65f, -1f, ignoresStun: true, ignoresInterrupt: true, fade: 0.01f);
                        PlaySound(e, "Okada/okada_sword_draw", 0.55f);
                    }
                    break;

                case OkadaCues.GStandoffFlash:
                {
                    bool participant = own || (owner.ActiveOwnUnit != null && OkadaCombo.Of(unit)?.TargetId == owner.ActiveOwnUnit.Id);
                    if (!hidden)
                    {
                        owner.SpawnTimed(ComboFlashVfx, unit, -1, null, 0.9f, worldPos + Vector3.up * 0.65f, facingRot);
                        OkadaVfxEngine.SpawnParryClash(unit.Id, worldPos + Vector3.up * 0.70f, facingRot, crimson: true);
                        PlaySound(e, "Okada/okada_sword_draw", 1.0f);
                        PlaySound(e, "Okada/okada_blink", 0.85f);
                    }
                    if (participant) FollowCamera.Shake(9.5f, 0.15f);
                    break;
                }

                case OkadaCues.GSpringUp:
                {
                    bool participant = own || (owner.ActiveOwnUnit != null && OkadaCombo.Of(unit)?.TargetId == owner.ActiveOwnUnit.Id);
                    if (!hidden)
                    {
                        // 100% native FGO Arcade spring-up out of the sit (whips katana from red scabbard and lunges!)
                        PlayActionClipAt(e, unit, "noble_spring", 0.0f, 0.46f, 1.65f, -1f, ignoresStun: true, ignoresInterrupt: true, fade: 0.02f);
                        OkadaVfxEngine.SpawnIaidoDash(unit.Id, worldPos, facingRot, crimson: true, isCounter: true, chargeFrac: 1.0f);
                        PlaySound(e, "Okada/okada_combo_strike_1", 0.95f);
                        PlaySound(e, "Okada/okada_blink", 0.95f);
                        PlaySound(e, "Okada/okada_pierce", 0.90f);
                    }
                    if (participant) FollowCamera.Shake(11.5f, 0.20f);
                    break;
                }

                case OkadaCues.GSlash1:
                case OkadaCues.GSlash2:
                case OkadaCues.GSlash3:
                {
                    bool participant = own || (owner.ActiveOwnUnit != null && OkadaCombo.Of(unit)?.TargetId == owner.ActiveOwnUnit.Id);
                    if (hidden) break;
                    if (ev.SecondaryId == OkadaCues.GSlash1)
                    {
                        SpawnDashSlashBurst(owner, unit, worldPos + Vector3.up * 0.5f, red: true);
                        SpawnComboBlood(owner, unit, worldPos, facingRot, withMist: true);
                        OkadaVfxEngine.SpawnImpactSlash(unit.Id, worldPos + Vector3.up * 0.8f, facingRot, crimson: true, scale: 1.55f);
                        PlayActionClipAt(e, unit, "diagonal_slash", 0f, 0.28f, 2.8f, -1f, ignoresStun: true, ignoresInterrupt: true, fade: 0.01f);
                        PlaySound(e, "Okada/okada_combo_slash_1", 0.92f);
                        if (participant) FollowCamera.Shake(10.5f, 0.18f);
                    }
                    else if (ev.SecondaryId == OkadaCues.GSlash2)
                    {
                        SpawnDashSlashBurst(owner, unit, worldPos + Vector3.up * 0.5f, red: true);
                        SpawnComboBlood(owner, unit, worldPos, facingRot, withMist: true);
                        OkadaVfxEngine.SpawnImpactSlash(unit.Id, worldPos + Vector3.up * 0.8f, facingRot, crimson: true, scale: 1.50f);
                        PlayActionClipAt(e, unit, "attack_horizontal_3", 0f, 0.26f, 2.9f, -1f, ignoresStun: true, ignoresInterrupt: true, fade: 0.01f);
                        PlaySound(e, "Okada/okada_combo_slash_2", 0.92f);
                        if (participant) FollowCamera.Shake(10.0f, 0.18f);
                    }
                    else
                    {
                        // Launch ONE continuous, unhurried FGO Arcade noble_rip (f=470..860: plunge -> slow upward rip -> tear-out -> laugh!)
                        PlayActionClipAt(e, unit, "noble_rip", 0.0f, 5.05f, 1.30f, -1f, ignoresStun: true, ignoresInterrupt: true, fade: 0.02f);
                        PlaySound(e, "Okada/okada_sword_draw", 0.92f);
                    }
                    break;
                }

                case OkadaCues.GPierce4:
                {
                    bool participant = own || (owner.ActiveOwnUnit != null && OkadaCombo.Of(unit)?.TargetId == owner.ActiveOwnUnit.Id);
                    impalePulse = 1.0f;
                    if (hidden) break;
                    // Authentic FGO Arcade impale beat (Ref Tiles 2-3): crisp blood impact + pierce audio (no Hijikata/orange fire!)
                    Vector3 chestOut = worldPos + Vector3.up * 1.05f + facingRot * Vector3.forward * 0.35f;
                    SpawnComboBlood(owner, unit, chestOut, facingRot, withMist: false);
                    PlaySound(e, "Okada/okada_combo_strike_2", 0.98f);
                    PlaySound(e, "Okada/okada_combo_slash_3", 0.98f);
                    PlaySound(e, "Okada/okada_pierce", 0.98f);
                    PlaySound(e, "Okada/okada_combo_blood", 0.90f);
                    if (participant) FollowCamera.Shake(15.0f, 0.24f);
                    break;
                }

                case OkadaCues.GFinisherWindup:
                {
                    // Slow-mo upward carving beat inside noble_rip (2.45..3.95 s — fires ONLY while blade is visibly sawing upward!):
                    // visceral flesh/blood tearing + low metallic draw scrape (no premature air-slash sounds!).
                    bool participant = own || (owner.ActiveOwnUnit != null && OkadaCombo.Of(unit)?.TargetId == owner.ActiveOwnUnit.Id);
                    impalePulse = 0.90f;
                    if (!hidden)
                    {
                        float woundY = Mathf.Lerp(0.95f, 1.48f, impaleGrind01);
                        Vector3 wound = worldPos + Vector3.up * woundY + facingRot * Vector3.forward * 0.25f;
                        SpawnComboBlood(owner, unit, wound, facingRot, withMist: false);
                        PlaySound(e, "Okada/okada_combo_blood", 0.86f);
                        PlaySound(e, "Okada/okada_sword_draw", 0.46f);
                    }
                    if (participant) FollowCamera.Shake(7.5f, 0.14f);
                    break;
                }

                case OkadaCues.GBloodFinisher:
                {
                    // Authentic FGO Arcade rip-out climax (Ref Tiles 6-7): crimson-silhouette + black ink arc + razor glare cut line (zero Lei Heng embers!)
                    bool participant = own || (owner.ActiveOwnUnit != null && OkadaCombo.Of(unit)?.TargetId == owner.ActiveOwnUnit.Id);
                    impalePulse = 1.0f;
                    if (!hidden)
                    {
                        owner.SpawnTimed(ComboBloodVfx, unit, -1, null, 2.2f, worldPos, facingRot);
                        PlaySound(e, "Okada/okada_combo_strike_3", 0.98f);
                        PlaySound(e, "Okada/okada_combo_slash_4", 0.98f);
                        PlaySound(e, "Okada/okada_combo_blood", 0.98f);
                        PlaySound(e, "Okada/okada_combo_blood_2", 0.92f);
                    }
                    if (participant) FollowCamera.Shake(19.0f, 0.40f);
                    break;
                }

                case OkadaCues.GLaughOutro:
                    if (!hidden)
                    {
                        // Arms-wide maniacal FGO Arcade laugh plays seamlessly inside noble_rip — authentic 44.1 kHz Japanese laugh!
                        PlaySound(e, "Okada/okada_w2", 0.95f);
                    }
                    break;

                case OkadaCues.GClashImpact:
                {
                    bool participant = own || (owner.ActiveOwnUnit != null && OkadaCombo.Of(unit)?.TargetId == owner.ActiveOwnUnit.Id);
                    if (!hidden)
                    {
                        PlayActionClipAt(e, unit, "guard_low_r", 0f, 0.34f, 1.55f, -1f, ignoresStun: true, ignoresInterrupt: true, fade: 0.01f);
                        OkadaVfxEngine.SpawnParryClash(unit.Id, worldPos + Vector3.up * 0.9f, facingRot, crimson: true);
                        OkadaVfxEngine.SpawnParryClash(unit.Id, worldPos + Vector3.up * 0.9f, facingRot * Quaternion.Euler(0f, 40f, 0f), crimson: false);
                        PlaySound(e, "Okada/okada_dash_slash_enemy", 0.95f);
                        PlaySound(e, "Okada/okada_sword_draw", 0.95f);
                    }
                    if (participant) FollowCamera.Shake(13.0f, 0.22f);
                    break;
                }

                case OkadaCues.GVictimDeflect:
                {
                    bool participant = own || (owner.ActiveOwnUnit != null && OkadaCombo.Of(unit)?.TargetId == owner.ActiveOwnUnit.Id);
                    if (!hidden)
                    {
                        PlayActionClipAt(e, unit, "guard_low_l", 0f, 0.45f, 1.35f, -1f, ignoresStun: true, ignoresInterrupt: true, fade: 0.01f);
                        OkadaVfxEngine.SpawnParryClash(unit.Id, worldPos + Vector3.up * 0.9f, facingRot, crimson: false);
                        PlaySound(e, "Okada/okada_dash_slash_enemy", 0.90f);
                        PlaySound(e, "Okada/okada_d", 0.85f);
                    }
                    if (participant) FollowCamera.Shake(11.0f, 0.18f);
                    break;
                }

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

                case OkadaCues.DParryPerfect:
                    if (!hidden)
                    {
                        owner.AddCallout(unit.Id, e.Transform.position + Vector3.up * (e.HeadHeight * 0.90f), CombatCalloutKind.PerfectParry);
                        OkadaVfxEngine.SpawnPerfectParryBurst(unit.Id, worldPos, facingRot);
                        PlaySound(e, "Okada/okada_ult_last_1", 0.78f);
                        if (own) FollowCamera.Shake(10.5f, 0.18f);
                    }
                    break;

                case OkadaCues.DParryPierced:
                    if (!hidden)
                    {
                        PlayActionClipAt(e, unit, "knockdown_standup", 0.05f, 0.75f, 1.25f, -1f, fade: 0.04f);
                        PlaySound(e, "Okada/okada_death_01", 0.55f);
                        if (own) FollowCamera.Shake(10f, 0.22f);
                    }
                    break;

                case OkadaCues.DMikiri:
                    if (!hidden)
                    {
                        OkadaTalentVfx.SpawnMikiriClash(unit.Id, worldPos, facingRot);
                        PlaySound(e, "Okada/okada_ult_last_1", 0.90f);
                        PlaySound(e, "Okada/okada_sword_draw", 0.90f);
                        if (own) FollowCamera.Shake(11.5f, 0.22f);
                    }
                    break;

                case OkadaCues.DParryCounter:
                    if (!hidden)
                    {
                        OkadaVfxEngine.SpawnImpactSlash(unit.Id, worldPos, facingRot, crimson: true, scale: 1.25f);
                        PlaySound(e, "Okada/okada_e_slash", 0.85f);
                    }
                    break;

                case OkadaCues.DPostureBreak:
                    if (!hidden)
                    {
                        OkadaTalentVfx.SpawnPostureBreak(unit.Id, worldPos, facingRot);
                        PlaySound(e, "Okada/okada_ult_last_2", 0.95f);
                        PlaySound(e, "Okada/okada_combo_strike_2", 0.90f);
                        if (own) FollowCamera.Shake(13.0f, 0.26f);
                    }
                    break;

                case OkadaCues.DDeathblow:
                {
                    if (hidden) break;
                    var shim = OkadaShimatsuken.Of(unit);
                    Vector3 fromPos = shim != null && shim.LastBlinkOrigin != System.Numerics.Vector2.Zero
                        ? WorldScale.ToWorld(shim.LastBlinkOrigin)
                        : (e.Transform != null ? e.Transform.position : worldPos);
                    OkadaTalentVfx.SpawnDeathblowExecution(unit.Id, fromPos, worldPos, facingRot);
                    owner.SpawnTimed(ComboFlashVfx, unit, -1, null, 1.2f, worldPos + Vector3.up * 0.95f, facingRot);
                    owner.SpawnTimed(ComboBloodVfx, unit, -1, null, 2.8f, worldPos + Vector3.up * 0.55f, facingRot);
                    SpawnComboBlood(owner, unit, worldPos + Vector3.up * 0.65f, facingRot, withMist: true);
                    PlayActionClipAt(e, unit, "stand_pierce_long_jopa", 0.08f, 0.58f, 1.55f, -1f, fade: 0.02f);
                    PlaySound(e, "Okada/okada_combo_strike_3", 1.0f);
                    PlaySound(e, "Okada/okada_combo_blood", 1.0f);
                    PlaySound(e, "Okada/okada_combo_blood_2", 0.90f);
                    PlaySound(e, "Okada/okada_ult_last_1", 0.95f);
                    PlaySound(e, "Okada/okada_combo_slash_4", 0.90f);
                    if (own) FollowCamera.Shake(22.0f, 0.42f);
                    break;
                }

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

            bool inDashTrail = !hidden && unit.IsAlive && !inLeap && (dashAb is OkadaQ || dashAb is OkadaE || dashAb is OkadaShimatsuken || dashAb is OkadaCombo);
            bool dashRed = dashAb is OkadaCombo || manslayer;
            drawDashConeNow = inDashTrail;
            if (inDashTrail)
            {
                dashConePos = unitPos;
                dashConeRot = unitRot;
                dashConeRed = dashRed;
                dashConeScale = dashAb is OkadaCombo ? 1.32f : (dashAb is OkadaShimatsuken || dashAb is OkadaE ? 1.18f : 1.05f);
                dashEmitRapidSlashes = dashAb is OkadaShimatsuken || dashAb is OkadaQ || dashAb is OkadaE || dashAb is OkadaCombo;
            }
            if (inDashTrail && dashLoopFx != null && dashLoopWasRed != dashRed)
            {
                if (dashLoopFx.IsAlive) dashLoopFx.Stop();
                dashLoopFx = null;
            }
            if (inDashTrail) dashLoopWasRed = dashRed;
            SyncLoopEffect(ref dashLoopFx, inDashTrail, dashRed ? DashRedVfx : DashBlueVfx,
                unit.Id, HitPos(e), unitRot);

            // 4. Combo G: seated noble_sit during standoff + authentic FGO Arcade crimson-silhouette graphic cut shader & victim agony arch!
            var combo = OkadaCombo.Of(unit);
            bool inSeatedStandoff = !hidden && unit.IsAlive && combo != null && combo.IsInStandoff;
            if (inSeatedStandoff && e.ActionRemaining <= 0.02f)
                PlayActionClipAt(e, unit, "noble_sit", 3.10f, 4.00f, 0.90f, -1f, ignoresStun: true, ignoresInterrupt: true, fade: 0.04f);
            SyncLoopEffect(ref standoffMistLoopFx, inSeatedStandoff, ComboBloodMistVfx, unit.Id,
                unitPos + Vector3.up * 0.18f, Quaternion.identity);

            float vfxDt = Time.deltaTime;
            if (impalePulse > 0f)
                impalePulse = Mathf.Max(0f, impalePulse - vfxDt * 2.2f);

            bool inFullFgoExec = !hidden && unit.IsAlive && combo != null
                && combo.Stage == OkadaComboStage.Executing
                && (combo.Outcome == StandoffDuelOutcome.CasterWon || combo.Outcome == StandoffDuelOutcome.VictimFalseStart)
                && combo.TargetId >= 0;
            bool isParticipant = ownUnit != null && combo != null && (ownUnit.Id == unit.Id || ownUnit.Id == combo.TargetId);

            // Suppress yellow/white HitFlash, IsComboProtected golden rim, hover outline, and yellow stun stars
            // on both Okada and the captured victim during the FGO Arcade standoff & execution!
            if ((inSeatedStandoff || inFullFgoExec) && combo != null && combo.TargetId >= 0)
            {
                owner.HideCinematicChromeFor(unit.Id, hideBar: isParticipant, hideOutline: true);
                owner.HideCinematicChromeFor(combo.TargetId, hideBar: isParticipant, hideOutline: true);
            }

            drawFgoCutNow = inFullFgoExec && isParticipant && combo.StageElapsed >= 1.17f;
            fgoCutExecElapsed = inFullFgoExec ? combo.StageElapsed : 0f;
            wantFgoSilhouetteNow = inFullFgoExec && isParticipant
                && ((combo.StageElapsed >= 1.17f && combo.StageElapsed < 1.38f)
                    || (combo.StageElapsed >= 4.35f && combo.StageElapsed < 4.82f));
            impaleOkadaEntry = e;

            // Piecewise-retimed noble_rip playback: shorter silent impale hold (1.17..2.30 s @ 2.39x) and
            // slower, heavier upward cutting/ripping (2.30..4.35 s @ 0.75x slow-mo) locked 1:1 to StageElapsed!
            if (inFullFgoExec && combo.StageElapsed >= 0.72f && e.Animation != null && e.Animation["noble_rip"] is AnimationState ripState)
            {
                EvaluateNobleRipTiming(combo.StageElapsed, out float targetClipTime, out float targetSlope);
                if (!e.Animation.IsPlaying("noble_rip"))
                    e.Animation.Play("noble_rip");
                ripState.time = Mathf.Clamp(targetClipTime, 0f, ripState.length);
                ripState.speed = targetSlope;
                e.ActionBaseRate = targetSlope;
            }

            archVictimNow = false;
            impaleVictimEntry = null;
            if (inFullFgoExec && combo.TargetId >= 0)
            {
                var vicUnit = drawnWorld?.GetUnit(combo.TargetId);
                if (vicUnit != null)
                {
                    for (int vi = 0; vi < owner.entries.Count; vi++)
                    {
                        var ve = owner.entries[vi];
                        if (ve.CurrentUnit == null || ve.CurrentUnit.Id != vicUnit.Id || ve.Transform == null) continue;
                        impaleVictimEntry = ve;
                        break;
                    }

                    if (vicUnit.IsAlive && combo.StageElapsed >= 1.15f && combo.StageElapsed <= 4.60f)
                    {
                        archVictimNow = true;
                        impaleVictimPos = GroundWorld(vicUnit.Position);
                        Vector3 dirToVic = impaleVictimPos - unitPos;
                        dirToVic.y = 0f;
                        impaleDir = dirToVic.sqrMagnitude > 1e-4f
                            ? dirToVic.normalized
                            : (e.Transform != null ? e.Transform.forward : new Vector3(-combo.StandoffAxis.X, 0f, -combo.StandoffAxis.Y));
                        // Arch climbs smoothly as the actual slow-mo upward cutting plays (2.30..4.35 s)
                        impaleGrind01 = Mathf.Clamp01((combo.StageElapsed - 2.30f) / 2.05f);
                        if (impaleVictimEntry != null && impalePulse > 0.45f)
                            impaleVictimEntry.BleedBurstRemaining = Mathf.Max(impaleVictimEntry.BleedBurstRemaining, 0.28f);
                    }
                }
            }

            UpdateComboCamera(owner, drawnWorld, unit, unitPos, combo, ownUnit);

            // 4b. Active D parry stance calligraphy ring + upright blade guard arc
            var okD = OkadaD.Of(unit);
            drawParryRingNow = !hidden && unit.IsAlive && okD != null && okD.IsParryActive && !okD.ParryStoleThisCast;
            if (drawParryRingNow)
            {
                parryRingPos = unitPos;
                parryRingRot = unitRot;
                parryRingFrac = okD.ParryTotalDuration > 1e-4f ? okD.ParryRemaining / okD.ParryTotalDuration : 1f;
                parryStreakForVfx = okD.ParryStreak;
            }
            else
            {
                parryStreakForVfx = 0;
            }

            // 4c. Active W decoy proximity trap rings (up to 3 under Red 12 PhantomIaido) & real E iaido stance ring
            decoyRings.Clear();
            drawSwapHoverNow = false;
            var okW = OkadaW.Of(unit);
            if (!hidden && unit.IsAlive && okW != null && okW.DecoyCount > 0)
            {
                float ringRad = okW.CloneTriggerRadius * WorldScale.MetersPerUnit;
                for (int i = 0; i < okW.DecoyCount; i++)
                {
                    var d = okW.GetDecoy(i);
                    decoyRings.Add(new DecoyRingEntry
                    {
                        Pos = GroundWorld(d.Position),
                        Rad = ringRad,
                        Red = d.Manslayer,
                        HasChain = d.ChainDelayRemaining > 1e-4f,
                        ChainTargetPos = d.ChainDelayRemaining > 1e-4f ? GroundWorld(d.ChainTargetPos) : Vector3.zero,
                    });
                }

                // For the local Okada player with Red 12, highlight whichever clone pressing W right now would swap to!
                if (ownHeroUnit && OkadaTalents.HasPhantomIaido(unit) && TrySampleCursorSimPoint(unitPos.y, out var cursorSim))
                {
                    int swapIdx = okW.ResolvePhantomSwapDecoyIndex(unit, cursorSim, forceSelfCast: false);
                    if (swapIdx >= 0 && swapIdx < okW.DecoyCount)
                    {
                        drawSwapHoverNow = true;
                        swapHoverOkadaPos = unitPos;
                        swapHoverClonePos = GroundWorld(okW.GetDecoy(swapIdx).Position);
                    }
                }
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
                float pincerDelay = okF.EffectiveClonesDelay(unit);
                pincerChargeFrac = pincerDelay > 1e-4f ? Mathf.Clamp01(1f - okF.CloneTimer / pincerDelay) : 1f;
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

            // 5. Yellow 9 (SA2) Sky on that Day overhead reveal eyes, DelayedCut marks, & Red 13 Sekiro Posture/Deathblow sigils
            bloodScarRed = manslayer;
            SyncSkyRevealEyes(drawnWorld, unit, ownUnit);
            SyncDelayedCutMarks(drawnWorld, unit, ownUnit);
            SyncPostureSigils(drawnWorld, unit, ownUnit);

            // 6. Flanking / dash / omnislash clones
            clones.Sync(owner, unit, hidden, manslayer);

            // 7. Fiery glowing eye under the kasa hat (flares crimson during Manslayer, combo, or stolen move)
            bool eyeFlare = manslayer || combo?.Active == true || OkadaShimatsuken.Of(unit)?.HasStolenMove == true;
            SyncEyeGlow(e, !hidden && unit.IsAlive, eyeFlare);
            return false;
        }

        void UpdateComboCamera(UnitViews owner, Simulation world, Unit okada, Vector3 okadaPos, OkadaCombo combo, Unit viewer)
        {
            if (combo == null || !okada.IsAlive
                || (combo.Stage != OkadaComboStage.StandoffWait
                    && combo.Stage != OkadaComboStage.StandoffFlash
                    && combo.Stage != OkadaComboStage.Executing))
            {
                comboCameraHadSide = false;
                lastComboCamPhase = -1;
                comboBluffCamTwitch = 0f;
                return;
            }

            if (viewer == null || (viewer.Id != okada.Id && viewer.Id != combo.TargetId))
                return;

            var victim = world?.GetUnit(combo.TargetId);
            Vector3 flatAxis = new Vector3(combo.StandoffAxis.X, 0f, combo.StandoffAxis.Y);
            if (flatAxis.sqrMagnitude < 1e-4f) flatAxis = Vector3.forward;
            else flatAxis.Normalize();
            Vector3 victimPos = victim != null ? GroundWorld(victim.Position) : okadaPos + flatAxis * 3.6f;

            Vector3 rightSide = new Vector3(flatAxis.z, 0f, -flatAxis.x);
            if (!comboCameraHadSide)
            {
                comboCameraHadSide = true;
                comboLastSeenBluffSeq = combo.BluffSeq;
                comboBluffCamTwitch = 0f;
                var nav = world?.Nav;
                if (nav != null)
                {
                    var midSim = victim != null
                        ? (okada.Position + victim.Position) * 0.5f
                        : okada.Position;
                    float rightClear = UnitViews.MeasureSideCameraNavClearance(nav, midSim, rightSide, 700f);
                    float leftClear = UnitViews.MeasureSideCameraNavClearance(nav, midSim, -rightSide, 700f);
                    comboCameraSideSign = rightClear >= leftClear ? 1 : -1;
                }
                else
                {
                    comboCameraSideSign = 1;
                }
            }

            if (combo.BluffSeq != comboLastSeenBluffSeq)
            {
                comboLastSeenBluffSeq = combo.BluffSeq;
                comboBluffCamTwitch = 1f;
            }
            if (comboBluffCamTwitch > 0f)
                comboBluffCamTwitch = Mathf.Max(0f, comboBluffCamTwitch - Time.unscaledDeltaTime * 5.2f);

            Vector3 sideDir = rightSide * comboCameraSideSign;
            float maxClearMeters = 7.5f;
            if (world?.Nav != null)
            {
                var anchorSim = victim != null ? (okada.Position + victim.Position) * 0.5f : okada.Position;
                float clearUnits = UnitViews.MeasureSideCameraNavClearance(world.Nav, anchorSim, sideDir, 750f);
                maxClearMeters = Mathf.Clamp((clearUnits - 70f) * WorldScale.MetersPerUnit, 2.8f, 7.5f);
            }

            float okadaWeight;
            float sideDist;
            float height;
            float alongOffset;
            float lookHeight;
            float fov;
            float rollDeg;
            float smoothRate;
            bool blackBackdrop = false;
            Color backdropColor = default;
            float farClip = 0f;
            bool snapOnEnter = false;
            int camPhase = 0;

            if (combo.Stage == OkadaComboStage.StandoffWait)
            {
                camPhase = 1;
                // Stage 1 (FGO Arcade PV 0:52): ONLY seated Okada in deep smoky charcoal void (Linear-calibrated!)
                float tension = Mathf.Clamp01(combo.StageElapsed / Mathf.Max(0.5f, combo.FlashMaxDelay));
                okadaWeight = 1.0f;
                sideDist = Mathf.Lerp(0.24f, 0.10f, tension);
                height = Mathf.Lerp(0.76f, 0.66f, tension);
                alongOffset = Mathf.Lerp(2.10f, 1.74f, tension);
                lookHeight = 0.66f;
                fov = Mathf.Lerp(38f, 34f, tension);
                rollDeg = comboCameraSideSign * (-5.5f + 5.0f * comboBluffCamTwitch);
                smoothRate = comboBluffCamTwitch > 0.05f ? 22f : 8.5f;
                blackBackdrop = true;
                backdropColor = new Color(0.005f, 0.0055f, 0.009f, 1f);
                farClip = 4.6f;
                snapOnEnter = true;
            }
            else if (combo.Stage == OkadaComboStage.StandoffFlash)
            {
                camPhase = 2;
                okadaWeight = 1.0f;
                sideDist = 0.08f;
                height = 0.65f;
                alongOffset = 1.68f;
                lookHeight = 0.66f;
                fov = 33f;
                rollDeg = comboCameraSideSign * 8.5f;
                smoothRate = 24f;
                blackBackdrop = true;
                backdropColor = new Color(0.005f, 0.0055f, 0.009f, 1f);
                farClip = 4.6f;
                snapOnEnter = true;
            }
            else if (combo.Outcome == StandoffDuelOutcome.CasterWon || combo.Outcome == StandoffDuelOutcome.VictimFalseStart)
            {
                float t = combo.StageElapsed;
                if (t < 0.42f)
                {
                    camPhase = 3;
                    // Explosive spring-up straight out of the darkened FGO Arcade void (noble_spring)!
                    okadaWeight = 1.0f;
                    sideDist = 0.38f;
                    height = 0.96f;
                    alongOffset = 2.25f;
                    lookHeight = 0.94f;
                    fov = 44f;
                    rollDeg = comboCameraSideSign * 10.5f;
                    smoothRate = 20f;
                    blackBackdrop = true;
                    backdropColor = new Color(0.005f, 0.0055f, 0.009f, 1f);
                    farClip = 4.8f;
                }
                else if (t < 1.17f)
                {
                    camPhase = 4;
                    // Ref Tile 1 (0:56): Camera whips onto the VICTIM in live arena as Okada blitzes behind & plunges blade in!
                    okadaWeight = t < 0.72f ? 0.24f : 0.42f;
                    sideDist = Mathf.Min(t < 0.72f ? 4.4f : 3.15f, maxClearMeters);
                    height = t < 0.72f ? 1.36f : 1.06f;
                    alongOffset = -0.40f;
                    lookHeight = 1.08f;
                    fov = t < 0.72f ? 46f : 39f;
                    rollDeg = comboCameraSideSign * (t < 0.72f ? 8.5f : -9.0f);
                    smoothRate = 18f;
                }
                else if (t < 1.38f)
                {
                    camPhase = 5;
                    // Punchy 0.21 s deep arterial blood-crimson impact frame (Linear-calibrated: zero pink!)
                    okadaWeight = 0.44f;
                    sideDist = Mathf.Min(2.95f, maxClearMeters);
                    height = 1.06f;
                    alongOffset = -0.35f;
                    lookHeight = 1.06f;
                    fov = 36f;
                    rollDeg = comboCameraSideSign * -11.5f;
                    smoothRate = 24f;
                    blackBackdrop = true;
                    backdropColor = new Color(0.42f, 0.008f, 0.025f, 1f);
                    farClip = 12f;
                }
                else if (t < 2.30f)
                {
                    camPhase = 6;
                    // Short, tense silent impaled hold (1.38..2.30 s): blade buried deep through the victim before the slow upward rip begins!
                    float uA = Mathf.Clamp01((t - 1.38f) / 0.92f);
                    okadaWeight = Mathf.Lerp(0.42f, 0.48f, uA);
                    sideDist = Mathf.Min(Mathf.Lerp(2.50f, 2.25f, uA), maxClearMeters);
                    height = Mathf.Lerp(1.06f, 1.12f, uA);
                    alongOffset = Mathf.Lerp(-0.42f, -0.58f, uA);
                    lookHeight = Mathf.Lerp(1.04f, 1.10f, uA);
                    fov = Mathf.Lerp(35f, 33f, uA);
                    rollDeg = comboCameraSideSign * Mathf.Lerp(-9.0f, -10.5f, uA);
                    smoothRate = 6.5f;
                    blackBackdrop = true;
                    backdropColor = new Color(0.0035f, 0.0045f, 0.010f, 1f);
                    farClip = 12f;
                }
                else if (t < 4.35f)
                {
                    camPhase = 6;
                    // Slow-mo 0.75x upward cutting & ripping (2.30..4.35 s — 2 full seconds!): menacing push-in toward Okada's two-handed lift & glowing eye!
                    float uB = Mathf.Clamp01((t - 2.30f) / 2.05f);
                    okadaWeight = Mathf.Lerp(0.48f, 0.74f, uB);
                    sideDist = Mathf.Min(Mathf.Lerp(2.25f, 1.72f, uB), maxClearMeters);
                    height = Mathf.Lerp(1.12f, 1.34f, uB);
                    alongOffset = Mathf.Lerp(-0.58f, -1.32f, uB);
                    lookHeight = Mathf.Lerp(1.10f, 1.30f, uB);
                    fov = Mathf.Lerp(33f, 28f, uB);
                    rollDeg = comboCameraSideSign * Mathf.Lerp(-10.5f, -13.5f, uB);
                    smoothRate = 4.5f;
                    blackBackdrop = true;
                    backdropColor = new Color(0.0035f, 0.0045f, 0.010f, 1f);
                    farClip = 12f;
                }
                else if (t < 4.82f)
                {
                    camPhase = 7;
                    // Ref Tiles 6 & 7 (1:02): Crisp 0.47 s deep blood-crimson silhouette climax (pure blood-red!)
                    okadaWeight = 0.46f;
                    sideDist = Mathf.Min(4.15f, maxClearMeters);
                    height = 1.16f;
                    alongOffset = -0.15f;
                    lookHeight = 1.12f;
                    fov = 43f;
                    rollDeg = comboCameraSideSign * 6.5f;
                    smoothRate = 24f;
                    blackBackdrop = true;
                    backdropColor = new Color(0.44f, 0.008f, 0.028f, 1f);
                    farClip = 12f;
                }
                else
                {
                    camPhase = 8;
                    // Ref Tiles 8 & 9 (1:03..1:04): Snaps cleanly back to live arena — Okada front-3/4 laughing arms wide!
                    okadaWeight = 0.90f;
                    sideDist = Mathf.Min(2.25f, maxClearMeters);
                    height = 1.30f;
                    alongOffset = -2.25f;
                    lookHeight = 1.24f;
                    fov = 40f;
                    rollDeg = comboCameraSideSign * -7.5f;
                    smoothRate = 12f;
                }
            }
            else
            {
                camPhase = 9;
                // Clash or VictimWon deflect shot — return immediately to live arena framing both fighters
                okadaWeight = 0.45f;
                sideDist = Mathf.Min(5.2f, maxClearMeters);
                height = 1.46f;
                alongOffset = 0f;
                lookHeight = 1.10f;
                fov = 46f;
                rollDeg = comboCameraSideSign * 8.5f;
                smoothRate = 16f;
            }

            // Strictly single-frame hard cut ONLY on the exact entry frame of crimson graphic cuts (phase 5 & 7)
            bool snapImmediate = camPhase != lastComboCamPhase && (camPhase == 5 || camPhase == 7);
            lastComboCamPhase = camPhase;

            Vector3 anchor = Vector3.Lerp(victimPos, okadaPos, okadaWeight);
            Vector3 desiredXZ = anchor + sideDir * sideDist + flatAxis * alongOffset;
            float camGround = WorldScale.GroundY(desiredXZ.x, desiredXZ.z);
            float baseY = Mathf.Max(anchor.y, camGround);
            Vector3 camPos = new Vector3(desiredXZ.x, baseY + height, desiredXZ.z);
            Vector3 lookTarget = new Vector3(anchor.x, anchor.y + lookHeight, anchor.z);

            owner.QueueSideComboCamera(new SideComboCamera
            {
                Active = true,
                Position = camPos,
                LookTarget = lookTarget,
                SmoothRate = smoothRate,
                FieldOfView = fov,
                DutchRollDegrees = rollDeg,
                BlackBackdrop = blackBackdrop,
                BackdropColor = backdropColor,
                FarClipPlane = farClip,
                SnapOnEnter = snapOnEnter,
                SnapImmediate = snapImmediate,
                ExitRevealZoom = 1.08f,
                // Hide all standard HUD during the QTE standoff (StandoffDuelOverlay stays visible!) for pure FGO Arcade vibe;
                // restore HUD immediately once execution starts so the victim can comfortably see & press Master D Seal!
                HideHud = combo.IsInStandoff,
            });
        }

        static void EvaluateNobleRipTiming(float execElapsed, out float clipTime, out float slope)
        {
            // Maps execution elapsed (0.72..5.55 s) -> noble_rip clipTime (0.00..6.50 s, src f=470..860)
            // with a shorter silent impaled hold (1.17..2.30 s @ 2.39x) and a 2.05 s slow-mo upward rip (2.30..4.35 s @ 0.75x)!
            if (execElapsed < 1.17f)
            {
                slope = 1.40f;
                clipTime = Mathf.Max(0f, execElapsed - 0.72f) * slope;
            }
            else if (execElapsed < 2.30f)
            {
                slope = 2.39f;
                clipTime = 0.63f + (execElapsed - 1.17f) * slope;
            }
            else if (execElapsed < 4.35f)
            {
                slope = 0.75f;
                clipTime = 3.33f + (execElapsed - 2.30f) * slope;
            }
            else if (execElapsed < 4.82f)
            {
                slope = 1.06f;
                clipTime = 4.87f + (execElapsed - 4.35f) * slope;
            }
            else
            {
                slope = 1.55f;
                clipTime = 5.37f + (execElapsed - 4.82f) * slope;
            }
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

        void SyncPostureSigils(Simulation world, Unit ownerUnit, Unit viewer)
        {
            postureDrawEntries.Clear();
            if (world == null || ownerUnit == null || !ownerUnit.IsAlive) return;
            if (!OkadaTalents.HasSteelRhythm(ownerUnit)) return;

            for (int i = 0; i < world.Units.Count; i++)
            {
                var u = world.Units[i];
                if (!u.IsAlive || u.Team == ownerUnit.Team) continue;
                var mod = OkadaPostureModifier.Of(u, ownerUnit);
                if (mod == null) continue;
                if (viewer != null && !world.IsVisibleToTeam(u, viewer.Team)) continue;
                postureDrawEntries.Add(new PostureDrawEntry
                {
                    Pos = GroundWorld(u.Position),
                    Posture01 = Mathf.Clamp01(mod.Posture / 100f),
                    Broken = mod.IsBroken,
                });
            }
        }

        static bool TrySampleCursorSimPoint(float planeY, out System.Numerics.Vector2 simPoint)
        {
            simPoint = System.Numerics.Vector2.Zero;
            var cam = Camera.main;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (cam == null || mouse == null) return false;
            var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return false;
            float t = (planeY - ray.origin.y) / ray.direction.y;
            if (t <= 0f) return false;
            Vector3 hit = ray.origin + ray.direction * t;
            simPoint = WorldScale.ToSim(hit);
            return true;
        }

        void StopLoops()
        {
            StopFx(ref manslayerLoopFx);
            StopFx(ref dashLoopFx);
            StopFx(ref standoffMistLoopFx);
            comboCameraHadSide = false;
            lastComboCamPhase = -1;
            comboBluffCamTwitch = 0f;
            drawFgoCutNow = false;
            wantFgoSilhouetteNow = false;
            archVictimNow = false;
            fgoCutSilhouetteActive = false;
            OkadaImpaleVfx.RestoreSilhouettes(savedFgoSilhouettes);
            drawParryRingNow = false;
            parryStreakForVfx = 0;
            drawDashConeNow = false;
            drawLeapAuraNow = false;
            decoyRings.Clear();
            drawSwapHoverNow = false;
            drawIaidoRingNow = false;
            drawPincerTelegraphNow = false;
            drawDomainNow = false;
            domainAmbientCutTimer = 0f;
            lastSyncLungeCueTick = -1;
            syncLungeTickCount = 0;
            lastHeavyCueTick = -1;
            bloodScarDrawPositions.Clear();
            postureDrawEntries.Clear();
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
