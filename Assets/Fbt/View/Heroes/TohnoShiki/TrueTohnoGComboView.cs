using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Exact 1-to-1 presentation controller for True Tohno Shiki's G ultimate (<c>true_tohno_combo</c>,
    /// WC3 <c>A04R</c> / <c>Trig_YY_GYC</c>, <c>4.20 s</c> on <c>toono_shiki2.fbx</c>).
    /// Zero speedup, zero invented extras: deterministic clip sampling (<c>sequence_39</c> → <c>spell_two_alternate</c>
    /// with exact <c>0.42</c>/<c>0.58</c>/<c>1.04 s</c> freeze holds), glasses-off geoset enforcement, cloned victim
    /// with recoil freeze + <c>1.84 s</c> knockdown + execute-only <c>3.20..3.45 s</c> shatter dissolve over the live Fuyuki map (no black backdrop),
    /// WC3 MDX VFX (<c>orgia mode6</c>, <c>slash_ref2_e</c>, <c>slash_ref4_e</c>, <c>re1</c>,
    /// <c>starcyclenoneshockwave</c>, <c>DeathAnimVE</c>, <c>kuriyamaq</c>),
    /// and WC3 SFX/voice lines (<c>YY-F1</c>, <c>YY-FYY</c>, <c>YY-FYY2</c>, <c>YY-F3</c>, <c>YY-F4</c>).
    /// </summary>
    internal sealed class TrueTohnoGComboView
    {
        const float Wc3ToMeters = TrueTohnoCombo.Wc3ToSim * WorldScale.MetersPerUnit; // 0.0065 m/WC3u
        const float VictimDissolveStartSec = 3.20f;
        const float VictimDissolveDuration = 0.25f;

        const string MdxOrgia = AbilityVisual.TrueTohnoOrgiaMdx;
        const string MdxSlash1 = AbilityVisual.TrueTohnoSlash1Mdx;
        const string MdxSlash2 = AbilityVisual.TrueTohnoSlash2Mdx;
        const string MdxDeathLine = "war3mapimported/re1.mdx";
        const string MdxDeathLineRed = AbilityVisual.TohnoSajuDeathLineRedMdx;
        const string MdxStarGlint = AbilityVisual.TrueTohnoStarGlintMdx;
        const string MdxDeathShatter = "war3mapimported/deathanimve.mdx";
        const string MdxBloodMist = "war3mapimported/kuriyamaq.mdx";

        const float SajuCrimsonHueShift = 0.41f; // Rotates WC3 sapphire-blue slash_ref2_e / slash_ref4_e to E048 crimson

        const string SfxSlash = "TohnoShiki/YY-F1";
        const string SfxVoiceThisIs = "TohnoShiki/YY-FYY";
        const string SfxVoiceKills = "TohnoShiki/YY-FYY2";
        const string SfxShatter = "TohnoShiki/YY-F3";
        const string SfxPlungeFlash = "TohnoShiki/YY-F4";

        const string ClipOpener = "sequence_39";
        const string ClipExecute = "spell_two_alternate";
        const string SajuClipOpener = "spell_zhaiyanzhao";
        const string SajuClipSlash1 = "attack_2";
        const string SajuClipSlash2 = "spell_slam_three";
        const string SajuClipRaise = "1111_37";
        const string SajuClipPlunge = "2222_38";

        // Measured world-space alignment for Satsujinki's 2222_38@0.28s reverse-grip plunge (Geoset_3 center at
        // dFwd=-0.041 m, dLeft=-0.355 m, dY=+0.225 m) onto the downed victim's chest center (dFwd=+0.434 m,
        // dLeft=+0.414 m, dY=+0.215 m), applied cleanly on the 2.30 s Cut 3 white-flash hard cut so zero sliding
        // occurs and the vertical blade drives dead-center into the victim's chest & shatter burst.
        internal const float SajuExecuteFwdMeters = 0.475f;
        internal const float SajuExecuteLeftMeters = 0.769f;
        const float SajuPlungeImpactFwdMeters = 0.434f;
        const float SajuPlungeImpactLeftMeters = 0.414f;

        static readonly Color FlashRed90 = new Color(1.00f, 0.00f, 0.00f, 0.90f);
        static readonly Color FlashRedClear = new Color(1.00f, 0.00f, 0.00f, 0.00f);
        static readonly Color FlashWhite100 = new Color(1.00f, 1.00f, 1.00f, 1.00f);
        static readonly Color FlashWhite90 = new Color(1.00f, 1.00f, 1.00f, 0.90f);
        static readonly Color FlashWhiteClear = new Color(1.00f, 1.00f, 1.00f, 0.00f);

        readonly TrueTohnoGComboCam camDirector = new TrueTohnoGComboCam();

        TohnoComboCloneRig casterRig;
        TohnoComboCloneRig victimRig;
        string victimIdleClip;
        string victimHitClip;
        int clonedVictimId = -1;
        bool clonedIsSaju;

        bool active;
        bool hidesOwnHud;
        bool ownsScreenFlash;
        bool isPaused;

        bool cueOpenerFired;
        bool cueSlash1Fired;
        bool cueSlash2Fired;
        bool cueCloseupFired;
        bool cueGlintFired;
        bool cueVoiceKillsFired;
        bool cuePlungeFired;

        public bool HidesCasterMesh => active;
        public bool HidesOwnHud => active && hidesOwnHud;

        public void Reset(bool destroyImmediate)
        {
            if (ownsScreenFlash)
            {
                ownsScreenFlash = false;
                GameHud.ClearScreenFlash();
            }
            DestroyClones();
            active = false;
            hidesOwnHud = false;
            cueOpenerFired = false;
            cueSlash1Fired = false;
            cueSlash2Fired = false;
            cueCloseupFired = false;
            cueGlintFired = false;
            cueVoiceKillsFired = false;
            cuePlungeFired = false;
            camDirector.Reset();
        }

        public void OnPauseChanged(bool paused)
        {
            isPaused = paused;
            camDirector.SetPaused(paused);
        }

        public void OnModelSwapped(UnitViews owner, UnitViews.Entry prev, UnitViews.Entry next)
        {
            // Clones own their own toono_shiki2 instance; no dependency on the real unit's swapped model.
        }

        public void OnLateUpdate(UnitViews owner, UnitViews.Entry e, int entryIndex)
        {
            // All clone transforms and sampled poses are driven cleanly during Step().
        }

        public bool Step(
            UnitViews owner,
            UnitViews.Entry e,
            int entryIndex,
            Simulation drawnWorld,
            Unit unit,
            bool hidden,
            bool ownHeroUnit)
        {
            var combo = unit != null ? TrueTohnoCombo.Of(unit) : null;
            if (combo == null || !combo.Active || !unit.IsAlive)
            {
                if (active)
                    Reset(destroyImmediate: false);
                return false;
            }

            if (!active)
            {
                // Fresh start (or repeat cast): clear any leftover flags cleanly.
                Reset(destroyImmediate: false);
                active = true;
            }

            float total = combo.TotalElapsed;
            var stage = combo.Stage;

            Vector3 groundAnchor = WorldScale.ToWorld(combo.CasterAnchorPos);
            Vector3 fwd = ResolveFacing(combo);
            Vector3 left = new Vector3(-fwd.z, 0f, fwd.x);
            Vector3 groundVictim = groundAnchor + fwd * (TrueTohnoCombo.SeparationWc3 * Wc3ToMeters);
            groundVictim.y = WorldScale.GroundY(groundVictim.x, groundVictim.z);

            float rushT = stage == TrueTohnoComboStage.Opener
                ? 0f
                : (stage == TrueTohnoComboStage.RushAndSlash1 ? Mathf.Clamp01(combo.StageElapsed / TrueTohnoCombo.RushDuration) : 1f);
            float rushU = 1f - (1f - rushT) * (1f - rushT);
            Vector3 casterNow = groundAnchor + fwd * (TrueTohnoCombo.RushDistWc3 * rushU * Wc3ToMeters);
            casterNow.y = WorldScale.GroundY(casterNow.x, casterNow.z);
            Vector3 casterRushed = groundAnchor + fwd * (TrueTohnoCombo.RushDistWc3 * Wc3ToMeters);
            casterRushed.y = WorldScale.GroundY(casterRushed.x, casterRushed.z);

            int viewerId = owner.ActiveOwnUnit != null ? owner.ActiveOwnUnit.Id : -1;
            bool isParticipant = ownHeroUnit || (viewerId >= 0 && viewerId == combo.VictimId);
            bool sceneVisible = isParticipant || !hidden;
            hidesOwnHud = ownHeroUnit && combo.IsMasterExecution;

            // Hide real caster chrome + real victim mesh & chrome (auto-restored on next frame when combo ends).
            if (isParticipant)
                owner.HideCinematicChromeFor(unit.Id, hideBar: true, hideOutline: true);
            if (combo.VictimId >= 0)
            {
                owner.HideCinematicMeshFor(combo.VictimId);
                if (isParticipant)
                    owner.HideCinematicChromeFor(combo.VictimId, hideBar: true, hideOutline: true);
            }

            // Spawn & pose caster clone (toono_shiki2.fbx glasses OFF, or tohno_saju.fbx blindfold unseal) and victim clone.
            bool isSaju = TohnoShikiD.IsSatsujinki(unit);
            bool dissolveOnPlunge = (combo.PhaseFlags & TrueTohnoCombo.FlagPlungeExecute) != 0;
            EnsureClones(owner, combo.VictimId, isSaju);
            UpdateCasterClone(casterNow, casterRushed, fwd, left, total, sceneVisible, isSaju);
            UpdateVictimClone(groundVictim, casterRushed, fwd, left, total, stage, combo.StageElapsed, sceneVisible, dissolveOnPlunge);

            // Deterministic timeline cues matching war3map.j:60296-60949.
            TriggerTimelineCues(owner, unit, combo, groundAnchor, groundVictim, casterRushed, fwd, left, total, sceneVisible, isParticipant, isSaju);

            // Queue exact 5-cut WC3 camera for participants (mirroring Cuts 3-4 to Satsujinki's left-hand reverse-grip side so face & plunge face lens).
            camDirector.QueueCamera(owner, combo, groundAnchor, fwd, isParticipant, isSaju);
            return true;
        }

        public void OnAbilityCue(UnitViews owner, UnitViews.Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (ev.SecondaryId == TrueTohnoCombo.CueEnd && active)
                Reset(destroyImmediate: false);
        }

        void EnsureClones(UnitViews owner, int victimId, bool isSaju)
        {
            if (casterRig != null && clonedIsSaju != isSaju)
            {
                casterRig.DestroyRig();
                casterRig = null;
            }
            if (casterRig == null)
            {
                clonedIsSaju = isSaju;
                var prefab = owner.ResolveTohnoShikiModel(isSaju ? 2 : 0);
                casterRig = TohnoComboCloneRig.Spawn(prefab, "TrueTohnoG_CasterClone", isTohnoCaster: !isSaju);
            }

            if (victimId >= 0 && (victimRig == null || clonedVictimId != victimId))
            {
                victimRig?.DestroyRig();
                victimRig = null;
                clonedVictimId = victimId;
                var vPrefab = owner.GetUnitModelPrefab(victimId) ?? owner.ResolveTohnoShikiModel(0);
                victimRig = TohnoComboCloneRig.Spawn(vPrefab, "TrueTohnoG_VictimClone", isTohnoCaster: false);
                victimIdleClip = null;
                victimHitClip = null;
                if (victimRig?.Anim != null)
                {
                    victimIdleClip = TohnoComboCloneRig.PickClip(victimRig.Anim, "stand", "stand_ready", "lancer2_idle", "lancer2_idle_true", "idle", "iliya_idle", "rin_idle");
                    victimHitClip = TohnoComboCloneRig.PickClip(victimRig.Anim, "stand_hit", "stand_hit_1", "stand_hit_2", "death", victimIdleClip);
                }
            }
        }

        void UpdateCasterClone(Vector3 pos, Vector3 casterRushed, Vector3 fwd, Vector3 left, float total, bool visible, bool isSaju)
        {
            if (casterRig == null || casterRig.Root == null) return;
            if (casterRig.Root.activeSelf != visible) casterRig.Root.SetActive(visible);
            if (!visible) return;

            Vector3 worldPos = pos;
            if (isSaju && total >= 2.30f - 1e-4f)
            {
                worldPos = casterRushed + fwd * SajuExecuteFwdMeters + left * SajuExecuteLeftMeters;
                worldPos.y = WorldScale.GroundY(worldPos.x, worldPos.z);
            }

            casterRig.Root.transform.position = worldPos;
            casterRig.Root.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);

            if (!isSaju)
            {
                if (total < TrueTohnoCombo.OpenerDuration)
                    casterRig.Sample(ClipOpener, 0f, forceGlassesOff: true);
                else
                    casterRig.Sample(ClipExecute, SampleSpellTwoAlternateTime(total), forceGlassesOff: true);
                return;
            }

            if (total < TrueTohnoCombo.OpenerDuration)
            {
                // 0.00..1.00 s (war3map.j:60875-60878): exact 1.00x spell_zhaiyanzhao ("Remove Blindfold").
                // Fingers claw the blindfold off his left eye at clipT = 0.43 s, whipping out into the wide unseal hold
                // (0.45..1.00 s) without ever reaching the clip's 1.55+ s return-to-idle tail or proccing stand_ready.
                casterRig.Sample(SajuClipOpener, total, forceGlassesOff: total >= 0.43f);
            }
            else if (total < 1.74f - 1e-4f)
            {
                // Cut 1 (1.00..1.74 s): Kinetic low floor-skimming leg-cut slash (attack_2 0.16..0.50 s) + 0.32 s Freeze #1.
                float t1 = total <= 1.42f ? Mathf.Lerp(0.16f, 0.50f, (total - 1.00f) / 0.42f) : 0.50f;
                casterRig.Sample(SajuClipSlash1, t1, forceGlassesOff: true);
            }
            else if (total < 2.30f - 1e-4f)
            {
                // Cut 2 (1.74..2.30 s): Explosive reverse cross-slash knockdown (spell_slam_three 0.14..0.45 s) + 0.24 s Freeze #2.
                float t2 = total <= 1.90f
                    ? Mathf.Lerp(0.14f, 0.45f, (total - 1.74f) / 0.16f)
                    : (total <= 2.14f ? 0.45f : Mathf.Lerp(0.45f, 0.62f, (total - 2.14f) / 0.16f));
                casterRig.Sample(SajuClipSlash2, t2, forceGlassesOff: true);
            }
            else if (total < 3.00f - 1e-4f)
            {
                // Cut 3 (2.30..3.00 s): Unobstructed Mystic Eyes close-up & overhead reverse-grip knife raise (1111_37 1.46..1.90 s) + 0.40 s Freeze #3.
                float t3 = total <= 2.60f ? Mathf.Lerp(1.46f, 1.90f, (total - 2.30f) / 0.30f) : 1.90f;
                casterRig.Sample(SajuClipRaise, t3, forceGlassesOff: true);
            }
            else
            {
                // Cut 4 (3.00..4.20 s): Seamless continuation from 1111_37@1.90s into 2222_38 vertical reverse-grip plunge into the victim's chest.
                casterRig.Sample(SajuClipPlunge, SampleSaju2222Time(total), forceGlassesOff: true);
            }
        }

        /// <summary>
        /// Seamless continuation from <c>1111_37@1.90s</c> into <c>2222_38</c> (<c>0.00..1.333 s</c>) across <c>3.00..4.20 s</c>:
        /// downward Point-of-Death plunge (<c>3.00..3.20 s</c>) into deep chest-stab execution kneel (<c>3.20..4.20 s</c>).
        /// </summary>
        internal static float SampleSaju2222Time(float totalElapsed)
        {
            if (totalElapsed <= 3.00f) return 0f;
            if (totalElapsed <= 3.20f) return Mathf.Lerp(0.00f, 0.28f, (totalElapsed - 3.00f) / 0.20f);
            return Mathf.Min(1.30f, 0.28f + (totalElapsed - 3.20f) * 1.00f);
        }

        /// <summary>
        /// Exact deterministic piecewise playback of <c>spell_two_alternate</c> across <c>1.00..4.20 s</c>
        /// matching <c>war3map.j:60309-60635</c> freeze intervals (<c>1.42..1.74</c>, <c>1.90..2.14</c>, <c>2.60..3.00 s</c>).
        /// </summary>
        internal static float SampleSpellTwoAlternateTime(float totalElapsed)
        {
            if (totalElapsed <= 1.00f) return 0f;
            if (totalElapsed <= 1.42f) return totalElapsed - 1.00f;               // 0.00 -> 0.42
            if (totalElapsed <= 1.74f) return 0.42f;                              // Freeze #1 (0.32 s)
            if (totalElapsed <= 1.90f) return 0.42f + (totalElapsed - 1.74f);     // 0.42 -> 0.58
            if (totalElapsed <= 2.14f) return 0.58f;                              // Freeze #2 (0.24 s)
            if (totalElapsed <= 2.60f) return 0.58f + (totalElapsed - 2.14f);     // 0.58 -> 1.04
            if (totalElapsed <= 3.00f) return 1.04f;                              // Freeze #3 (0.40 s, raised knife)
            return 1.04f + (totalElapsed - 3.00f);                                // 1.04 -> 1.867+ (plunge & crouch)
        }

        void UpdateVictimClone(
            Vector3 groundVictim,
            Vector3 casterRushed,
            Vector3 fwd,
            Vector3 left,
            float total,
            TrueTohnoComboStage stage,
            float stageElapsed,
            bool visible,
            bool dissolveOnPlunge)
        {
            if (victimRig == null || victimRig.Root == null) return;

            float alpha = 1f;
            if (!visible)
            {
                alpha = 0f;
            }
            else if (dissolveOnPlunge && (stage == TrueTohnoComboStage.PlungeAndKill || total >= VictimDissolveStartSec))
            {
                float dissolveElapsed = stage == TrueTohnoComboStage.PlungeAndKill
                    ? stageElapsed
                    : Mathf.Max(0f, total - VictimDissolveStartSec);
                alpha = Mathf.Clamp01(1f - dissolveElapsed / VictimDissolveDuration);
            }

            if (alpha <= 0.01f)
            {
                victimRig.SetAlpha(0f);
                return;
            }

            if (!victimRig.Root.activeSelf) victimRig.Root.SetActive(true);

            if (total < 1.84f)
            {
                victimRig.Root.transform.position = groundVictim;
                victimRig.Root.transform.rotation = Quaternion.LookRotation(-fwd, Vector3.up);
                if (total < 1.20f)
                    victimRig.Sample(victimIdleClip, total % 1.0f, forceGlassesOff: false);
                else
                    victimRig.Sample(victimHitClip, Mathf.Min(0.10f, total - 1.20f), forceGlassesOff: false);
            }
            else
            {
                // Knocked flat onto ground (WC3 e006 pitch -280° at caster + 65*(facing+90°) + 85*(facing+180°), L60468-60487).
                // Sample live terrain height along feet + torso so the downed victim never sinks beneath slopes/curbs.
                Vector3 liePos = casterRushed + left * (65f * Wc3ToMeters) - fwd * (85f * Wc3ToMeters);
                float feetY = WorldScale.GroundY(liePos.x, liePos.z);
                Vector3 torsoXZ = liePos + fwd * 0.90f;
                float torsoY = WorldScale.GroundY(torsoXZ.x, torsoXZ.z);
                liePos.y = Mathf.Max(feetY, torsoY) + 0.16f;
                victimRig.Root.transform.position = liePos;
                victimRig.Root.transform.rotation = Quaternion.LookRotation(-fwd, Vector3.up) * Quaternion.Euler(-84f, 0f, 0f);
                victimRig.Sample(victimIdleClip, 0f, forceGlassesOff: false);
            }

            victimRig.SetAlpha(alpha, depthPrepass: false);
        }

        void TriggerTimelineCues(
            UnitViews owner,
            Unit unit,
            TrueTohnoCombo combo,
            Vector3 groundAnchor,
            Vector3 groundVictim,
            Vector3 casterRushed,
            Vector3 fwd,
            Vector3 left,
            float total,
            bool sceneVisible,
            bool isParticipant,
            bool isSaju)
        {
            Quaternion fwdRot = Quaternion.LookRotation(fwd, Vector3.up);
            Quaternion leftRot = Quaternion.LookRotation(left, Vector3.up);
            string deathLineMdx = isSaju ? MdxDeathLineRed : MdxDeathLine;

            // 0.00 s: Opener orgia mode6.mdx at caster origin (0.50 s -> Death, caster modelScale 0.95, L60810).
            if (!cueOpenerFired)
            {
                cueOpenerFired = true;
                if (sceneVisible)
                {
                    var fx = owner.SpawnTimed(MdxOrgia, unit, -1, null, 0.50f, groundAnchor, fwdRot, destroyImmediate: false);
                    if (fx != null) fx.Scale = 0.95f;
                }
            }

            // 1.20 s: Slash #1 — leg cut (slash_ref2_e[_red] at BASE_ANG+90° + re1/re2 at BASE_ANG, Z=135, red flash 0.10 s, YY-F1, L60345-60384).
            // In WC3 e01F decays for 3s so DestroyEffect(AddSpecialEffectTarget) plays out slash_ref2_e (0.50s taper) and re1's re5 burst (0.50s); clear at Cut 2 (1.74s).
            if (!cueSlash1Fired && (total >= 1.20f - 1e-4f || (combo.PhaseFlags & TrueTohnoCombo.FlagSlash1) != 0))
            {
                cueSlash1Fired = true;
                if (sceneVisible)
                {
                    Vector3 hitPos = groundVictim + Vector3.up * (135f * Wc3ToMeters);
                    var slash = owner.SpawnTimed(MdxSlash1, unit, -1, null, 0.54f, hitPos, leftRot, destroyImmediate: true);
                    if (slash != null)
                    {
                        slash.Scale = 1.05f;
                        if (isSaju) slash.SetHueShift(SajuCrimsonHueShift);
                    }
                    var line = owner.SpawnTimed(deathLineMdx, unit, -1, null, 0.54f, hitPos, fwdRot, destroyImmediate: true);
                    if (line != null) line.Scale = 1.25f;
                    Play2DOrPositional(owner, unit, SfxSlash, hitPos, isParticipant, 0.95f);
                }
                if (isParticipant)
                {
                    ownsScreenFlash = true;
                    GameHud.TriggerScreenFlash(FlashRed90, FlashRedClear, 0.10f);
                }
            }

            // 1.84 s: Slash #2 + knockdown (slash_ref4_e[_red] at BASE_ANG+90° + re1/re2 at BASE_ANG, Z=135, white flash 0.25 s, YY-F1, L60424-60467).
            // Clear cleanly at Cut 3 (2.30 s, 0.46 s life) so slash_ref4_e tapers smoothly and re1 finishes its re5 slash flash.
            if (!cueSlash2Fired && (total >= 1.84f - 1e-4f || combo.Stage >= TrueTohnoComboStage.Slash2AndKnockdown))
            {
                cueSlash2Fired = true;
                if (sceneVisible)
                {
                    Vector3 hitPos = groundVictim + Vector3.up * (135f * Wc3ToMeters);
                    var slash = owner.SpawnTimed(MdxSlash2, unit, -1, null, 0.46f, hitPos, leftRot, destroyImmediate: true);
                    if (slash != null)
                    {
                        slash.Scale = 1.05f;
                        if (isSaju) slash.SetHueShift(SajuCrimsonHueShift);
                    }
                    var line = owner.SpawnTimed(deathLineMdx, unit, -1, null, 0.46f, hitPos, fwdRot, destroyImmediate: true);
                    if (line != null) line.Scale = 1.25f;
                    Play2DOrPositional(owner, unit, SfxSlash, hitPos, isParticipant, 0.95f);
                }
                if (isParticipant)
                {
                    ownsScreenFlash = true;
                    GameHud.TriggerScreenFlash(FlashWhite100, FlashWhiteClear, 0.25f);
                }
            }

            // 2.30 s: Close-up ("This is--", white flash 0.15 s, YY-FYY, L60500-60510).
            if (!cueCloseupFired && (total >= 2.30f - 1e-4f || combo.Stage >= TrueTohnoComboStage.CloseupRaise))
            {
                cueCloseupFired = true;
                if (sceneVisible)
                    Play2DOrPositional(owner, unit, isSaju ? TohnoShikiAudio.SajuTohnoKill1 : SfxVoiceThisIs, casterRushed, isParticipant, 1.00f);
                if (isParticipant)
                {
                    ownsScreenFlash = true;
                    GameHud.TriggerScreenFlash(FlashWhite90, FlashWhiteClear, 0.15f);
                }
            }

            // 2.60 s: Raised-knife star glint (starcyclenoneshockwave.mdx scale 0.35, clear cleanly at 3.02 s before Cut 4, L60544-60556).
            // BaseTohno raises his right-hand knife in spell_two_alternate; Satsujinki raises his left-hand reverse-grip knife (Geoset_3) in 1111_37.
            if (!cueGlintFired && (total >= 2.60f - 1e-4f || (combo.PhaseFlags & TrueTohnoCombo.FlagKnifeGlint) != 0))
            {
                cueGlintFired = true;
                if (sceneVisible)
                {
                    Transform knifeHand = isSaju ? (casterRig?.LeftHandBone ?? casterRig?.RightHandBone) : casterRig?.RightHandBone;
                    Vector3 glintPos = knifeHand != null
                        ? knifeHand.position + (isSaju ? new Vector3(0f, -0.08f, 0f) - left * 0.08f : Vector3.up * 0.22f)
                        : casterRushed + left * (30f * Wc3ToMeters) + fwd * (10f * Wc3ToMeters) + Vector3.up * (287f * Wc3ToMeters);
                    var star = owner.SpawnTimed(MdxStarGlint, unit, -1, null, 0.42f, glintPos, fwdRot, destroyImmediate: true);
                    if (star != null) star.Scale = 0.35f;
                }
            }

            // 3.00 s: Resume plunge voice ("This is--exactly what 'kills'...!", YY-FYY2, L60558-60565).
            if (!cueVoiceKillsFired && (total >= 3.00f - 1e-4f || (combo.PhaseFlags & TrueTohnoCombo.FlagVoiceKills) != 0))
            {
                cueVoiceKillsFired = true;
                if (sceneVisible)
                    Play2DOrPositional(owner, unit, isSaju ? TohnoShikiAudio.SajuTohnoKill2 : SfxVoiceKills, casterRushed, isParticipant, 1.00f);
            }

            // 3.20 s: Plunge shatter (DeathAnimVE SetUnitScale 2.75 immediate Death + kuriyamaq SetUnitScale 1.75 at caster + 85*left Z=35, life 1.50 s, YY-F3 + YY-F4, L60567-60635).
            // Use fx.Scale (Mdx.Scale, NOT SetUniformScale) to match WC3 SetUnitScale 1-to-1 so kuriyamaq's PRE2 HEAD quads stay crisp instead of inflating 3x in area.
            if (!cuePlungeFired && (total >= 3.20f - 1e-4f || combo.Stage >= TrueTohnoComboStage.PlungeAndKill))
            {
                cuePlungeFired = true;
                if (sceneVisible)
                {
                    Vector3 plungeXZ = isSaju
                        ? casterRushed + fwd * SajuPlungeImpactFwdMeters + left * SajuPlungeImpactLeftMeters
                        : casterRushed + left * (85f * Wc3ToMeters);
                    Vector3 plungePos = new Vector3(plungeXZ.x, WorldScale.GroundY(plungeXZ.x, plungeXZ.z) + 35f * Wc3ToMeters, plungeXZ.z);
                    var shatter = owner.SpawnTimed(MdxDeathShatter, unit, -1, null, 1.50f, plungePos, fwdRot, destroyImmediate: true);
                    if (shatter != null)
                    {
                        shatter.Scale = 2.75f;
                        shatter.Stop(); // Exact WC3 YDWETimerDestroyEffect(0.00): enter SEQ[1] Death shatter immediately.
                    }
                    var mist = owner.SpawnTimed(MdxBloodMist, unit, -1, null, 1.50f, plungePos, fwdRot, destroyImmediate: true);
                    if (mist != null) mist.Scale = 1.75f;
                    Play2DOrPositional(owner, unit, SfxShatter, plungePos, isParticipant, 1.00f);
                    Play2DOrPositional(owner, unit, SfxPlungeFlash, plungePos, isParticipant, 0.90f);
                }
                if (isParticipant && combo.IsMasterExecution)
                {
                    ownsScreenFlash = true;
                    GameHud.TriggerScreenFlash(FlashRed90, FlashRedClear, 0.22f);
                }
            }
        }

        void DestroyClones()
        {
            casterRig?.DestroyRig();
            casterRig = null;
            clonedIsSaju = false;
            victimRig?.DestroyRig();
            victimRig = null;
            victimIdleClip = null;
            victimHitClip = null;
            clonedVictimId = -1;
        }

        static Vector3 ResolveFacing(TrueTohnoCombo combo)
        {
            var f = combo.FacingDir;
            var v = new Vector3(f.X, 0f, f.Y);
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
        }

        static void Play2DOrPositional(UnitViews owner, Unit unit, string clipPath, Vector3 worldPos, bool isParticipant, float volume)
        {
            owner.PlayPositionalSound(clipPath, worldPos, unit != null ? unit.TimeScale : 1f, unit != null ? unit.Id : -1,
                volumeScale: volume, spatial: !isParticipant, bypassEnvironmentMuffle: isParticipant);
        }
    }
}
