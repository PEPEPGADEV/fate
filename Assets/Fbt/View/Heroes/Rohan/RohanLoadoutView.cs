using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Kishibe Rohan standalone loadout presentation: drives slow dramatic 3D page-rip VFX (<see cref="RohanPageVfx"/>),
    /// BIG 3D Safety Lock padlock (<see cref="RohanSafetyLockVfx"/>), bespoke rapid-sketch Inspiration VFX
    /// (<see cref="RohanInspirationVfx"/>), crunchy E/R hit impacts, and dispel/fog-aware live status effects.
    /// </summary>
    internal sealed class RohanLoadoutView : UnitViews.IUnitLoadoutView
    {
        const string SfxStandAppear = "Rohan/Sfx/S_std_appear";
        const string SfxStandDisappear = "Rohan/Sfx/S_std_disappear";
        const string SfxStandHit = "Rohan/Sfx/S_hit_std_M";
        const string SfxStandSlam = "Rohan/Sfx/S_hit_std_L";
        const string SfxStandRush = "Rohan/Sfx/S_std_rush";
        const string SfxRipSlash = "Rohan/Sfx/S_hit_slash_L";
        const string SfxPageRip = "Rohan/Sfx/S_page_rip";
        const string SfxPageHit = "Rohan/Sfx/S_page_hit";
        static readonly string[] PenHits = { "Rohan/Sfx/S_pen_hit1", "Rohan/Sfx/S_pen_hit2", "Rohan/Sfx/S_pen_hit3" };
        const string SfxDoubleHit = "Rohan/Sfx/S_doubleHit";
        const string SfxDraw1 = "Rohan/Sfx/S_4rhn_draw1";
        const string SfxDraw2 = "Rohan/Sfx/S_4rhn_draw2";
        const string SfxDraw3 = "Rohan/Sfx/S_4rhn_draw3";
        const string SfxFlash = "Rohan/Sfx/S_flash1";
        const string SfxSpark1 = "Rohan/Sfx/S_spark1";
        const string SfxSpark = "Rohan/Sfx/S_spark2";
        const string SfxSkillWind = "Rohan/Sfx/S_skill_wind";

        const string VoiceRipPage1 = "Rohan/Voice/Combat/S_PL_hha_04";    // «Kimi no kioku o morau!» (I'll take your memories!)
        const string VoiceRipPage2 = "Rohan/Voice/Combat/S_PL_skill_01";  // «Hon ni kaeru!» (I'll turn you into a book!)
        const string VoiceSafetyLock = "Rohan/Voice/Combat/S_PL_skill_02"; // «Safety Lock!»
        const string VoiceInspiration1 = "Rohan/Voice/Combat/S_PL_skill_10"; // «Boku wa ima kessaku o kaite iru!»
        const string VoiceInspiration2 = "Rohan/Voice/Combat/S_PL_skill_09"; // «Dondon kakitai!»
        const string VoiceBeautifulArt1 = "Rohan/Voice/Combat/S_PL_original_01"; // «Behold my beautiful art!»
        const string VoiceBeautifulArt2 = "Rohan/Voice/Combat/S_PL_original_02";
        const string VoiceThrow1 = "Rohan/Voice/Combat/S_PL_throwA_01";
        const string VoiceThrow2 = "Rohan/Voice/Combat/S_PL_throwB_01";
        const string VoiceThrow3 = "Rohan/Voice/Combat/S_PL_throwC_01";
        const string VoiceBookWrite1 = "Rohan/Voice/Combat/S_PL_skill_03";
        const string VoiceBookWrite2 = "Rohan/Voice/Combat/S_PL_skill_04";
        const string VoiceDagaKotowaru = "Rohan/Voice/Combat/daga_kotowaru";
        const string VoiceDagaKotowaruFollowup = "Rohan/Voice/Combat/daga_kotowaru_followup";
        const string MusicDagaKotowaru = "Rohan/rohan_theme_asbr";

        const float VoiceVolume = 1.48f;
        const float ComboVoiceVolume = 1.15f;
        const float ComboMusicStartDelay = 1.24f;
        const float ComboFollowupVoiceDelay = 1.62f;

        static readonly Color RipImpactPrimary = new Color(0.42f, 2.35f, 1.28f, 1f);
        static readonly Color RipImpactSecondary = new Color(2.35f, 1.85f, 0.42f, 1f);
        static readonly Color SlamImpactPrimary = new Color(0.35f, 2.45f, 1.45f, 1f);
        static readonly Color SlamImpactSecondary = new Color(2.55f, 2.05f, 0.45f, 1f);
        static readonly Color ReviveGoldPrimary = new Color(3.60f, 2.85f, 0.28f, 1f);
        static readonly Color ReviveGoldSecondary = new Color(3.50f, 3.25f, 1.25f, 1f);

        static bool texturesLoaded;
        static Texture2D cachedPage1;
        static Texture2D cachedPage2;
        static Texture2D cachedHdrSketch;
        static Texture2D cachedAura;
        static Texture2D cachedTrail;
        static Texture2D cachedParticle;
        static Texture2D cachedCutInSheet;
        static Texture2D cachedJojoSymbols;

        const float RipAnimInsertTime = 37f / 30f;
        const float RipAnimSlowEndTime = 50f / 30f;
        const float RipAnimYankEndTime = 56f / 30f;
        const float RipYankSplit01 = 0.76f;
        const float RipSweepRoll = 152f;
        const float RipSweepScale = 1.36f;

        GameObject vfxRoot;
        RohanPageVfx pageVfx;
        RohanSafetyLockVfx safetyLockVfx;
        RohanInspirationVfx inspirationVfx;
        RohanArtVfx artVfx;
        RohanStoryVfx storyVfx;
        RohanReviveVfx reviveVfx;
        int storyDrawSfxCycle;
        readonly Dictionary<int, int> activeArtFaceBooks = new Dictionary<int, int>(4);
        readonly Dictionary<int, int> activeArtOverheadPages = new Dictionary<int, int>(4);
        readonly HashSet<int> seenArtFaceBooks = new HashSet<int>();
        readonly List<int> dropArtFaceBooks = new List<int>(4);
        int attackCycle;
        readonly RohanInkStrokes inkStrokes = new RohanInkStrokes();
        readonly RohanInkStrokes standStrokes = new RohanInkStrokes();
        readonly RohanEmpoweredQView empoweredQ = new RohanEmpoweredQView();
        int voiceCycle;
        int activeRipVfxId;
        int activeRipFaceBookId;
        bool wasRipping;
        float ripBodyOffset;
        bool wasFlexing;
        bool wasShowingArt;
        bool wasReviving;
        AudioSource comboVoice2D;
        bool comboMusicPlaying;
        bool comboVoicePaused;
        float pendingComboMusicDelay = -1f;
        float pendingComboFollowupDelay = -1f;
        float reviveVfxPulseTimer;
        int cutInOwnerUnitId = -1;

        public bool IsComboMusicActive => comboMusicPlaying;

        public bool TryGetComboProtectedStyle(Unit unit, out Color fill, out Color rim, out float rimPower)
        {
            var rohanCombo = RohanCombo.Of(unit);
            if (rohanCombo != null && rohanCombo.IsReviving)
            {
                float pulse = 0.88f + 0.12f * Mathf.Sin(Time.time * 10.5f);
                fill = new Color(1.00f, 0.88f, 0.22f, 0.08f * pulse);
                rim = new Color(1.00f, 0.95f, 0.38f, 0.96f * pulse);
                rimPower = 2.0f;
                return true;
            }
            fill = rim = default;
            rimPower = 0f;
            return false;
        }

        public bool TryGetActiveStatusStyle(Unit unit, out Color fill, out Color rim, out float rimPower)
        {
            var rohanCombo = RohanCombo.Of(unit);
            if (rohanCombo != null && rohanCombo.IsReviving)
            {
                float pulse = 0.88f + 0.12f * Mathf.Sin(Time.time * 10.5f);
                fill = new Color(1.00f, 0.88f, 0.22f, 0.08f * pulse);
                rim = new Color(1.00f, 0.95f, 0.38f, 0.96f * pulse);
                rimPower = 2.0f;
                return true;
            }
            var rohanT = RohanT.Of(unit);
            if (rohanT != null && (rohanT.IsShowingArt || unit.Casting == rohanT))
            {
                float pulse = 0.88f + 0.12f * Mathf.Sin(Time.time * 4.5f);
                fill = new Color(0.45f, 1.00f, 0.72f, 0.035f * pulse);
                rim = new Color(0.88f, 1.00f, 0.62f, 0.80f * pulse);
                rimPower = 2.5f;
                return true;
            }
            if (unit?.Dash != null && (uint)unit.Dash.AbilityIndex < (uint)unit.Abilities.Count
                && unit.Abilities[unit.Dash.AbilityIndex] is RohanFZealDash)
            {
                fill = new Color(0.32f, 0.98f, 0.68f, 0.06f);
                rim = new Color(1.00f, 0.86f, 0.36f, 0.85f);
                rimPower = 2.3f;
                return true;
            }
            if (unit != null && RohanStoryAbility.Of(unit)?.IsPointInEraser(unit.Position) == true)
            {
                float pulse = 0.84f + 0.16f * Mathf.Sin(Time.time * 6.0f);
                fill = new Color(0.98f, 0.95f, 0.84f, 0.07f * pulse);
                rim = new Color(0.34f, 1.00f, 0.72f, 0.75f * pulse);
                rimPower = 2.5f;
                return true;
            }
            if (RohanCombo.IsAwakened(unit))
            {
                float pulse = 0.88f + 0.12f * Mathf.Sin(Time.time * 4.2f);
                fill = new Color(1.00f, 0.88f, 0.20f, 0.04f * pulse);
                rim = new Color(1.00f, 0.91f, 0.26f, 0.84f * pulse);
                rimPower = 2.4f;
                return true;
            }
            fill = rim = default;
            rimPower = 0f;
            return false;
        }

        public void MarkSeen(Simulation drawnWorld, Unit unit, UnitViews.Entry e, bool resetActive)
        {
            if (unit != null) cutInOwnerUnitId = unit.Id;
            if (resetActive)
            {
                ClearAllVfx();
                StopComboAudio(e);
                int ownerId = unit != null ? unit.Id : cutInOwnerUnitId;
                if (ownerId >= 0) CutInOverlay.Clear(ownerId);
                attackCycle = 0;
                activeRipVfxId = 0;
                activeRipFaceBookId = 0;
                wasRipping = false;
                inkStrokes.Clear();
                standStrokes.Clear();
                empoweredQ.Clear();
                ripBodyOffset = 0f;
                wasFlexing = false;
                wasShowingArt = false;
                wasReviving = false;
                reviveVfxPulseTimer = 0f;
            }
        }

        public void Cleanup(UnitViews owner, UnitViews.Entry e, int entryIndex, bool dropTimed)
        {
            DisposeAllVfx();
            StopComboAudio(e);
            int ownerId = e?.CurrentUnit?.Id ?? (cutInOwnerUnitId >= 0 ? cutInOwnerUnitId : entryIndex);
            if (ownerId >= 0) CutInOverlay.Clear(ownerId);
            cutInOwnerUnitId = -1;
            if (comboVoice2D != null)
            {
                Object.Destroy(comboVoice2D);
                comboVoice2D = null;
            }
            attackCycle = 0;
            activeRipVfxId = 0;
            activeRipFaceBookId = 0;
            wasRipping = false;
            inkStrokes.Clear();
            standStrokes.Clear();
            empoweredQ.Clear();
            ripBodyOffset = 0f;
            wasFlexing = false;
            wasShowingArt = false;
            wasReviving = false;
            reviveVfxPulseTimer = 0f;
        }

        public void OnLateUpdate(UnitViews owner, UnitViews.Entry e, int entryIndex)
        {
            if (e == null || e.Transform == null || e.CurrentUnit == null || !e.CurrentUnit.IsAlive) return;
            if (!e.HiddenByFog) empoweredQ.DrawSequence(owner, e.CurrentUnit);
            if (!e.HiddenByFog && e.CurrentUnit.Dash is DashState dash
                && RohanQ.Of(e.CurrentUnit)?.Melee is RohanMeleeQ melee && melee.IsJumping)
            {
                float t = Mathf.Clamp01(dash.Elapsed / melee.JumpDuration);
                var heading = Quaternion.LookRotation(ResolveForward(e.CurrentUnit, e.Transform));
                var tangent = heading * Quaternion.Euler(Mathf.Lerp(-54f, 54f, t), 0f, 0f);
                RohanInkStrokes.DrawTrail(e.Transform.position + Vector3.up, tangent, 1.45f * Mathf.Sin(Mathf.PI * t), gold: true);
            }
            if (Mathf.Abs(ripBodyOffset) > 1e-4f)
            {
                var fwd = ResolveForward(e.CurrentUnit, e.Transform);
                e.Transform.position += fwd * ripBodyOffset;
            }
        }

        public bool TryResolveBasicAttackAnim(Unit unit, Animation anim, bool toggle, out string clip, out float rate, out float duration)
        {
            int step = attackCycle % 3;
            attackCycle = (attackCycle + 1) % 3;
            string want = step == 0 ? "attack_1" : (step == 1 ? "attack_2" : "attack_3");
            float impactAt = (step == 0 ? 9f : step == 1 ? 7f : 15f) / 30f;
            clip = ResolveAnimClip(anim, want) ?? ResolveAnimClip(anim, "attack_1");
            if (clip == null)
            {
                rate = 1f;
                duration = 0.60f;
                return false;
            }
            float clipLen = anim[clip] != null ? anim[clip].length : 0.70f;
            rate = impactAt / Simulation.HeroAttackPoint;
            duration = Mathf.Clamp(clipLen / rate, 0.42f, 1.15f);
            return true;
        }

        public void OnCastStart(UnitViews owner, UnitViews.Entry e, Unit unit, int abilityIndex, bool hidden)
        {
            if (hidden || e == null || unit == null || (uint)abilityIndex >= (uint)unit.Abilities.Count) return;
            var ability = unit.Abilities[abilityIndex];
            if (ability is RohanQ)
            {
                // Leave room for a close paper impact while the drawing sound is still playing.
                UnitViews.PlaySound(e, SfxDraw1, 0.40f);
            }
            else if (ability is RohanStandController)
            {
                UnitViews.PlaySound(e, SfxDraw2, 0.56f);
                UnitViews.PlaySound(e, SfxSpark1, 0.44f);
                PlayRohanVoice(e, (voiceCycle++ & 1) == 0 ? VoiceBookWrite1 : VoiceBookWrite2, VoiceVolume);
            }
            else if (ability is RohanR)
            {
                UnitViews.PlaySound(e, SfxStandRush, 0.62f);
            }
            else if (ability is RohanW)
            {
                UnitViews.PlaySound(e, SfxStandRush, 0.58f);
                UnitViews.PlaySound(e, SfxDraw1, 0.48f);
            }
            else if (ability is RohanE)
            {
                PlayRohanVoice(e, (voiceCycle++ & 1) == 0 ? VoiceRipPage1 : VoiceRipPage2, VoiceVolume);
            }
            else if (ability is RohanPaperStack)
            {
                UnitViews.PlaySound(e, SfxDraw1, 0.48f);
            }
            else if (ability is RohanF)
            {
                UnitViews.PlaySound(e, SfxDraw1, 0.52f);
                PlayRohanVoice(e, (voiceCycle++ & 1) == 0 ? VoiceInspiration1 : VoiceInspiration2, VoiceVolume);
            }
            else if (ability is RohanT)
            {
                UnitViews.PlaySound(e, SfxDraw1, 0.50f);
                UnitViews.PlaySound(e, SfxSpark1, 0.48f);
                PlayRohanVoice(e, (voiceCycle++ & 1) == 0 ? VoiceBeautifulArt1 : VoiceBeautifulArt2, VoiceVolume);
            }
        }

        public void OnCastExecute(UnitViews owner, UnitViews.Entry e, Unit unit, int abilityIndex, bool hidden)
        {
            if (!hidden && unit.IsAlive && (uint)abilityIndex < (uint)unit.Abilities.Count
                && unit.Abilities[abilityIndex] is RohanQ)
                RohanQMotion.ReleasePaper(e, unit);
        }

        public void OnAbilityCue(UnitViews owner, UnitViews.Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (owner == null || e == null || unit == null) return;
            if ((uint)ev.AbilityIndex >= (uint)unit.Abilities.Count) return;

            var ability = unit.Abilities[ev.AbilityIndex];
            switch (ability)
            {
                case RohanQ _ when ev.SecondaryId == RohanQ.CuePaperHit:
                    ShowPaperImpact(owner, unit, ev.Position, own, punch: false, sheet: true);
                    break;
                case RohanMeleeQ melee:
                    ShowMeleeCue(owner, e, unit, melee, in ev, own, hidden);
                    break;
                case RohanStandController _:
                    HandleStandCue(owner, e, unit, ev.Position, ev.SecondaryId, own, hidden);
                    break;
                case RohanW _:
                    HandleScruffThrowCue(owner, e, unit, ev.Position, ev.SecondaryId, own, hidden);
                    break;
                case RohanE _:
                    HandleRipPageCue(owner, e, unit, ev.SecondaryId, own, hidden);
                    break;
                case RohanPaperStack _:
                    HandlePaperStackCue(owner, e, unit, ev.Position, ev.SecondaryId, own);
                    break;
                case RohanR _:
                    HandleSafetyLockCue(owner, e, unit, ev.SecondaryId, own, hidden);
                    break;
                case RohanF _:
                    HandleInspirationCue(owner, e, unit, ev.SecondaryId, hidden);
                    break;
                case RohanT _:
                    HandleBeautifulArtCue(owner, e, unit, ev.SecondaryId, own, hidden);
                    break;
                case RohanStoryAbility _:
                    HandleStoryDrawCue(owner, e, unit, ev.Position, ev.SecondaryId);
                    break;
                case RohanCombo combo:
                    HandleComboCue(owner, e, unit, combo, ev.SecondaryId, own, hidden);
                    break;
            }
        }

        void ShowMeleeCue(UnitViews owner, UnitViews.Entry e, Unit unit, RohanMeleeQ melee,
            in SimEvent ev, bool own, bool hidden)
        {
            if (ev.SecondaryId == RohanMeleeQ.CueJump)
            {
                if (!hidden)
                {
                    UnitViews.PlaySound(e, SfxSkillWind, 0.68f);
                    var lift = WorldScale.ToWorld(unit.Position) + Vector3.up * 0.25f;
                    EnsurePageVfx().SpawnPaperBurst(lift, Vector3.up - ResolveForward(unit, e.Transform),
                        count: 8, speedScale: 1.24f, includeInk: true);
                }
                return;
            }
            bool punch = ev.SecondaryId == RohanMeleeQ.CuePunch;
            if (!punch && (ev.SecondaryId & 0xFF) != RohanMeleeQ.CueSlash) return;
            int stroke = (ev.SecondaryId >> 8) & 0xFF;
            if (punch && melee.EmpoweredVictimId >= 0)
            {
                var target = owner.Drawn(melee.EmpoweredVictimId, out bool fogged);
                if (target != null && !fogged)
                    owner.TriggerHitFlash(melee.EmpoweredVictimId, 0.14f);
            }
            if (!hidden && unit.IsAlive && !melee.IsActive && unit.Casting == null && !Simulation.IsEffectivelyStunned(unit))
                RohanQMotion.FinishStrike(e, unit, stroke, punch);
            ShowPaperImpact(owner, unit, ev.Position, own, punch, sheet: false, stroke);
        }

        void ShowPaperImpact(UnitViews owner, Unit unit, System.Numerics.Vector2 point, bool own, bool punch, bool sheet, int stroke = 0)
        {
            if (!owner.IsPointVisible(point)) return;
            Vector3 at = WorldScale.ToWorld(point) + Vector3.up * 1.2f;
            Vector3 drift = Vector3.up * 0.36f;
            if (!sheet)
            {
                var forward = ResolveForward(unit, null);
                inkStrokes.Strike(at, forward, stroke, punch);
                var side = Vector3.Cross(Vector3.up, forward);
                drift += side * ((stroke & 1) == 0 ? -0.65f : 0.65f);
            }
            var pages = EnsurePageVfx();
            pages.SpawnSketchBurst(at, drift, 0.20f, punch ? 2.15f : 0.84f, punch ? 0.32f : 0.16f,
                1f, punch ? SlamImpactSecondary : RipImpactPrimary, punch ? SlamImpactPrimary : RipImpactSecondary);
            pages.SpawnPaperBurst(at, drift, count: punch ? 12 : sheet ? 10 : 4, speedScale: punch ? 1.4f : 0.8f, includeInk: true);
            int penIndex = stroke % PenHits.Length;
            string sound = punch ? "Rohan/Sfx/S_hit_L" : sheet ? SfxPageHit : PenHits[penIndex];
            float gain = punch ? 0.75f : sheet ? 0.94f : penIndex == 2 ? 0.84f : 0.72f;
            owner.PlayPositionalSound(sound, at, unit.TimeScale, unit.Id, gain);
            if (own && punch) FollowCamera.Shake(5.5f, 0.12f);
        }

        /// <summary>
        /// Drives Rohan's active E page-rip animation across the full 0.50 s stun and R JoJo flex pose while
        /// Heaven's Door inscribes Safety Lock, steps 3D VFX (respecting world pause and unit time scale),
        /// and synchronizes live padlocks &amp; Inspiration auras with dispel/death/fog.
        /// </summary>
        internal bool UpdateUnit(UnitViews owner, UnitViews.Entry e, Simulation drawnWorld, Unit unit, bool hidden)
        {
            if (owner == null || drawnWorld == null || unit == null) return false;

            bool paused = drawnWorld.Paused;
            float baseDt = paused ? 0f : Mathf.Min(Time.deltaTime, 0.1f);
            float rohanDt = baseDt * Mathf.Max(0f, unit.TimeScale);
            var cam = Camera.main;

            if (pageVfx != null && rohanDt > 0f)
                pageVfx.Step(rohanDt, cam);
            if (inspirationVfx != null && rohanDt > 0f)
                inspirationVfx.StepTransients(rohanDt, cam);

            SyncTrackedStatuses(owner, drawnWorld, unit, baseDt, cam);
            DrawActivePaperStacks(owner, unit);
            var story = RohanStoryAbility.Of(unit);
            if (story != null)
            {
                bool isLocalOwner = owner.LocalOwnUnitId == unit.Id;
                var viewer = drawnWorld != null && owner.LocalOwnUnitId >= 0 ? drawnWorld.GetUnit(owner.LocalOwnUnitId) : null;
                bool isFriendly = viewer != null ? viewer.IsAlly(unit) : (owner.LocalOwnTeam < 0 || owner.LocalOwnTeam == unit.Team);
                if (story.Segments.Count > 0 || (isLocalOwner && RohanTalents.HasWriteStory(unit)))
                {
                    storyVfx ??= new RohanStoryVfx();
                    storyVfx.Render(owner, unit, story, isFriendly, isLocalOwner);
                }
            }
            if (!hidden && e?.Transform != null && unit.Dash != null
                && (uint)unit.Dash.AbilityIndex < (uint)unit.Abilities.Count
                && unit.Abilities[unit.Dash.AbilityIndex] is RohanFZealDash)
            {
                Vector3 fwd = ResolveForward(unit, e.Transform);
                var rot = Quaternion.LookRotation(fwd.sqrMagnitude > 1e-4f ? fwd : Vector3.forward, Vector3.up);
                RohanInkStrokes.DrawTrail(e.Transform.position + Vector3.up * 1.15f, rot, 1.65f, gold: true);
            }
            inkStrokes.Step(rohanDt);
            standStrokes.Step(rohanDt);
            empoweredQ.StepFinish(rohanDt);

            var rohanCombo = RohanCombo.Of(unit);
            bool comboReviving = UpdateComboPresentation(owner, e, drawnWorld, unit, rohanCombo, hidden, baseDt, rohanDt, paused, cam);
            if (comboReviving)
            {
                artVfx?.Clear();
                wasRipping = false;
                wasFlexing = false;
                wasShowingArt = false;
                ripBodyOffset = 0f;
                return true;
            }

            bool alive = unit.IsAlive && !Simulation.IsEffectivelyStunned(unit);
            var rohanT = RohanT.Of(unit);
            bool castingArt = alive && rohanT != null && unit.Casting == rohanT;
            bool showingArt = alive && rohanT != null && rohanT.IsShowingArt;
            if (castingArt || showingArt || artVfx != null)
            {
                Vector3 rohanFwd = ResolveForward(unit, e?.Transform);
                var avfx = EnsureArtVfx();
                avfx.SyncRohanArt(
                    e?.Transform,
                    rohanFwd,
                    castingArt,
                    showingArt,
                    hidden,
                    rohanDt,
                    cam);

                if (showingArt && !hidden && e?.Transform != null && rohanT != null)
                {
                    float yawDeg = Mathf.Atan2(rohanFwd.x, rohanFwd.z) * Mathf.Rad2Deg;
                    var groundCenter = new Vector3(
                        e.Transform.position.x,
                        WorldScale.GroundY(e.Transform.position.x, e.Transform.position.z),
                        e.Transform.position.z);
                    bool immortalArt = RohanTalents.HasImmortalArt(unit);
                    if (rohanT.EffectiveConeAngle(unit) >= 359f)
                    {
                        owner.PushAoeZoneDecal(
                            groundCenter,
                            rohanT.EffectiveConeRange(unit),
                            new Color(0.20f, 0.86f, 0.46f, 0.48f),
                            new Color(0.95f, 1.48f, 0.72f, 0.58f),
                            yawDeg: rohanT.ActiveRemaining * 32f,
                            dashed: false);
                    }
                    else
                    {
                        owner.PushGroundConeDecal(
                            groundCenter,
                            rohanT.EffectiveConeRange(unit),
                            rohanT.ConeAngle,
                            yawDeg,
                            new Color(0.20f, 0.86f, 0.46f, 0.48f),
                            new Color(0.42f, 1.48f, 0.78f, 0.50f));
                    }
                    if (immortalArt)
                    {
                        owner.PushAoeZoneDecal(
                            groundCenter,
                            RohanTalents.ImmortalArtPushRadius,
                            new Color(0.95f, 0.78f, 0.28f, 0.34f),
                            new Color(1.55f, 1.28f, 0.45f, 0.42f),
                            yawDeg: rohanT.ActiveRemaining * 48f,
                            dashed: true);
                    }
                }

                avfx.BeginGazeSync();
                if (showingArt && rohanT != null)
                {
                    var units = drawnWorld.Units;
                    for (int i = 0; i < units.Count; i++)
                    {
                        var u = units[i];
                        if (u == null || !u.IsAlive) continue;
                        if (!rohanT.TryGetGazeProgress(u.Id, out float prog, out bool looking, out bool triggered)) continue;
                        if (triggered || prog <= 0.01f) continue;
                        var targetTr = owner.Drawn(u.Id, out bool targetHidden);
                        float headH = Loadouts.HeadHeight(u.Loadout) * WorldScale.MetersPerUnit;
                        avfx.SyncGazeTarget(u.Id, targetTr, headH, prog, looking, targetHidden, cam);
                    }
                }
                avfx.EndGazeSync();
            }

            var rohanE = RohanE.Of(unit);
            bool isRipping = alive && rohanE != null && rohanE.IsRipping;

            if (isRipping)
            {
                float dur = Mathf.Max(0.10f, rohanE.RipDuration);
                wasRipping = true;
                wasFlexing = false;

                float u = Mathf.Clamp01(1f - rohanE.RipRemaining / dur);
                float targetTime;
                if (u < RipYankSplit01)
                {
                    // Phase A (0..76% stun): hand inserted deep into enemy's face, slowly & tensely pulling the page out!
                    float k = u / RipYankSplit01;
                    targetTime = Mathf.Lerp(RipAnimInsertTime, RipAnimSlowEndTime, k);
                    ripBodyOffset = Mathf.Lerp(0.12f, 0.02f, k);
                }
                else
                {
                    // Phase B (76..100% stun): SUDDEN VIOLENT SNAP-YANK right into the knockback!
                    float yank = (u - RipYankSplit01) / (1f - RipYankSplit01);
                    targetTime = Mathf.Lerp(RipAnimSlowEndTime, RipAnimYankEndTime, yank);
                    ripBodyOffset = Mathf.Lerp(0.02f, -0.14f, yank);
                    // Draw up to the middle of the stroke. Only CueFinish carries it past contact.
                    if (!hidden && !rohanE.RipFromMelee)
                    {
                        var victim = owner.Drawn(rohanE.RipVictimId, out bool fogged);
                        if (victim != null && !fogged)
                        {
                            var heading = Quaternion.LookRotation(ResolveForward(unit, e?.Transform));
                            RohanInkStrokes.DrawCut(victim.position + Vector3.up * 1.38f,
                                heading * Quaternion.Euler(0f, 0f, RipSweepRoll),
                                1.1f * RipSweepScale, 0.53f * yank, yank, true);
                        }
                    }
                }

                if (!hidden && e != null && e.Animation != null)
                {
                    string ripClip = ResolveAnimClip(e.Animation, "hha_hit") ?? ResolveAnimClip(e.Animation, "grab");
                    if (ripClip != null)
                    {
                        var st = e.Animation[ripClip];
                        if (e.Clip != ripClip)
                            UnitViews.PlayFromStart(e, ripClip, 0f, unit.TimeScale, fadeOverride: 0.04f);
                        if (st != null)
                        {
                            st.wrapMode = WrapMode.ClampForever;
                            st.speed = 0f;
                            st.time = targetTime;
                            if (e.Bodygroups != null) e.Bodygroups.ApplyAt(st.clip, st.time);
                        }
                        e.ActionBaseRate = 0f;
                        e.ActionRemaining = float.PositiveInfinity;
                        e.PlayOutRate = -1f;
                    }
                }
                return true;
            }
            if (rohanDt > 0f && Mathf.Abs(ripBodyOffset) > 1e-4f)
                ripBodyOffset = Mathf.MoveTowards(ripBodyOffset, 0f, rohanDt * 0.65f);

            if (wasRipping)
            {
                wasRipping = false;
                if (e != null)
                {
                    if (alive && e.Clip == "hha_hit" && e.Animation != null && e.Animation["hha_hit"] != null && unit.Casting == null)
                    {
                        // Hold torn page high briefly & flick wrist to release it (cancellable immediately on move/cast).
                        var st = e.Animation["hha_hit"];
                        st.time = Mathf.Max(st.time, RipAnimYankEndTime);
                        st.speed = 0.62f * unit.TimeScale;
                        e.ActionBaseRate = 0.62f;
                        e.ActionRemaining = 0.68f;
                        e.PlayOutRate = 0.62f;
                    }
                    else
                    {
                        e.ActionRemaining = 0f;
                        e.PlayOutRate = -1f;
                    }
                }
            }

            if (alive && !hidden && RohanQMotion.Sample(e, unit, RohanQ.Of(unit)))
                return true;

            var rohanR = RohanR.Of(unit);
            bool isFlexing = alive && rohanR != null && rohanR.IsFlexing;
            if (isFlexing)
            {
                wasFlexing = true;
                if (!hidden && e != null && e.Animation != null)
                {
                    string poseClip = ResolveAnimClip(e.Animation, "jojo_pose_1") ?? ResolveAnimClip(e.Animation, "jojo_pose_2");
                    if (poseClip != null)
                    {
                        var st = e.Animation[poseClip];
                        if (e.Clip != poseClip)
                            UnitViews.PlayFromStart(e, poseClip, unit.TimeScale, unit.TimeScale, fadeOverride: 0.08f);
                        if (st != null)
                            st.wrapMode = WrapMode.Loop;
                        e.ActionBaseRate = 1.0f;
                        e.ActionRemaining = float.PositiveInfinity;
                        e.PlayOutRate = -1f;
                    }
                }
                return true;
            }
            if (wasFlexing)
            {
                wasFlexing = false;
                if (e != null)
                {
                    e.ActionRemaining = 0f;
                    e.PlayOutRate = -1f;
                }
            }

            if (showingArt)
            {
                wasShowingArt = true;
                if (!hidden && e != null && e.Animation != null)
                {
                    string holdClip = ResolveAnimClip(e.Animation, "special_01_lp") ?? ResolveAnimClip(e.Animation, "jojo_pose_1");
                    if (holdClip != null)
                    {
                        var st = e.Animation[holdClip];
                        if (e.Clip != holdClip)
                            UnitViews.PlayFromStart(e, holdClip, unit.TimeScale, unit.TimeScale, fadeOverride: 0.08f);
                        if (st != null)
                            st.wrapMode = WrapMode.Loop;
                        e.ActionBaseRate = 1.0f;
                        e.ActionRemaining = float.PositiveInfinity;
                        e.PlayOutRate = -1f;
                    }
                }
                return true;
            }
            if (wasShowingArt)
            {
                wasShowingArt = false;
                if (e != null)
                {
                    string endClip = alive && !hidden && e.Animation != null && unit.Casting == null
                        ? ResolveAnimClip(e.Animation, "special_01_ed")
                        : null;
                    if (endClip != null)
                    {
                        UnitViews.PlayFromStart(e, endClip, 1.35f * unit.TimeScale, unit.TimeScale, fadeOverride: 0.06f);
                        e.ActionBaseRate = 1.35f;
                        e.ActionRemaining = 0.45f;
                        e.PlayOutRate = 1.35f;
                    }
                    else
                    {
                        e.ActionRemaining = 0f;
                        e.PlayOutRate = -1f;
                    }
                }
            }

            // Clamp gha_cut (Inspiration) strictly before 1.12 s so Rohan never plays the tail backward-jump frames (1.19..1.53 s).
            if (e != null && e.Clip == "gha_cut" && e.Animation != null && e.Animation["gha_cut"] is AnimationState ghaSt && ghaSt.time >= 1.12f)
            {
                e.ActionRemaining = 0f;
                e.PlayOutRate = -1f;
            }

            return false;
        }

        void HandleComboCue(UnitViews owner, UnitViews.Entry e, Unit rohan, RohanCombo combo, int cueKind, bool own, bool hidden)
        {
            bool suppressGlobal = owner.ShouldSuppressGlobalComboCue(rohan, hidden);
            if (cueKind == RohanCombo.CueReviveStart)
            {
                if (!suppressGlobal)
                {
                    EnsureTexturesLoaded();
                    cutInOwnerUnitId = rohan.Id;
                    CutInOverlay.Show(
                        cachedCutInSheet,
                        cols: 4,
                        rows: 3,
                        duration: Mathf.Max(1.12f, combo.TimeStopDuration + 0.12f),
                        symbolAtlas: cachedJojoSymbols,
                        accentColor: new Color(1.00f, 0.88f, 0.22f, 1f),
                        subtitleMain: "「だが断る」",
                        subtitleSub: "НО Я ОТКАЗЫВАЮСЬ!",
                        ownerUnitId: rohan.Id);
                    GameHud.TriggerScreenFlash(
                        new Color(1.00f, 0.91f, 0.24f, 0.44f),
                        new Color(1.00f, 0.88f, 0.20f, 0f),
                        0.32f);

                    PlayComboVoice2D(e, VoiceDagaKotowaru, ComboVoiceVolume);
                    pendingComboMusicDelay = ComboMusicStartDelay;
                    pendingComboFollowupDelay = ComboFollowupVoiceDelay;
                }
                reviveVfxPulseTimer = 0f;

                if (!hidden && e?.Transform != null)
                {
                    UnitViews.PlaySound(e, SfxStandAppear, 0.90f);
                    UnitViews.PlaySound(e, SfxFlash, 0.88f);
                    UnitViews.PlaySound(e, SfxSpark, 0.80f);
                    EnsureReviveVfx().TriggerReviveStart(e.Transform.position);
                    Vector3 burstPos = e.Transform.position + Vector3.up * 1.15f;
                    var vfx = EnsurePageVfx();
                    vfx.SpawnSketchBurst(burstPos, Vector3.up * 0.30f,
                        startScale: 0.55f, endScale: 4.10f, duration: 0.58f, peakAlpha: 1.35f,
                        ReviveGoldPrimary, ReviveGoldSecondary);
                    vfx.SpawnPaperBurst(burstPos, Vector3.up * 1.65f, count: 24, speedScale: 1.75f, includeInk: true);
                }
                if (!suppressGlobal)
                    FollowCamera.Shake(own ? 9.5f : 5.5f, 0.32f);
            }
            else if (cueKind == RohanCombo.CueTimeResume)
            {
                if (!suppressGlobal)
                {
                    GameHud.TriggerScreenFlash(
                        new Color(1.00f, 0.95f, 0.38f, 0.38f),
                        new Color(1.00f, 0.88f, 0.22f, 0f),
                        0.26f);
                }
                if (!hidden && e?.Transform != null)
                {
                    UnitViews.PlaySound(e, SfxStandSlam, 0.92f);
                    UnitViews.PlaySound(e, SfxFlash, 0.92f);
                    EnsureReviveVfx().TriggerTimeResumeBlast(e.Transform.position, combo.PushRadius * WorldScale.MetersPerUnit);
                    Vector3 burstPos = e.Transform.position + Vector3.up * 1.20f;
                    var vfx = EnsurePageVfx();
                    vfx.SpawnSketchBurst(burstPos, Vector3.up * 0.35f,
                        startScale: 0.65f, endScale: 4.90f, duration: 0.52f, peakAlpha: 1.35f,
                        ReviveGoldSecondary, ReviveGoldPrimary);
                    vfx.SpawnPaperBurst(burstPos, Vector3.up * 1.95f, count: 26, speedScale: 2.05f, includeInk: true);
                }
                if (!suppressGlobal)
                    FollowCamera.Shake(own ? 10.5f : 6.0f, 0.30f);
            }
            else if (cueKind == RohanCombo.CueAwakened)
            {
                if (!hidden && e?.Transform != null)
                {
                    UnitViews.PlaySound(e, SfxStandSlam, 0.82f);
                    UnitViews.PlaySound(e, SfxFlash, 0.88f);
                    UnitViews.PlaySound(e, SfxDraw3, 0.72f);
                    Vector3 burstPos = e.Transform.position + Vector3.up * 1.25f;
                    var vfx = EnsurePageVfx();
                    vfx.SpawnSketchBurst(burstPos, Vector3.up * 0.35f,
                        startScale: 0.60f, endScale: 4.20f, duration: 0.52f, peakAlpha: 1.25f,
                        ReviveGoldPrimary, ReviveGoldSecondary);
                    vfx.SpawnPaperBurst(burstPos, Vector3.up * 1.80f, count: 28, speedScale: 1.90f, includeInk: true);
                }
                if (!suppressGlobal)
                    FollowCamera.Shake(own ? 7.0f : 3.5f, 0.22f);
            }
        }

        bool UpdateComboPresentation(UnitViews owner, UnitViews.Entry e, Simulation drawnWorld, Unit unit,
            RohanCombo combo, bool hidden, float baseDt, float rohanDt, bool paused, Camera cam)
        {
            if (comboVoice2D != null && paused != comboVoicePaused)
            {
                comboVoicePaused = paused;
                if (paused) comboVoice2D.Pause();
                else comboVoice2D.UnPause();
            }

            if (comboMusicPlaying && e?.ComboMusic != null)
                e.ComboMusic.volume = GameSettings.Current.MusicVolume;

            bool keepComboAudio = combo != null && unit.IsAlive && (combo.IsReviving || combo.IsAwakenedStage)
                && !owner.ShouldSuppressGlobalComboCue(unit, hidden);
            if (!keepComboAudio)
            {
                if (comboMusicPlaying || pendingComboMusicDelay >= 0f || pendingComboFollowupDelay >= 0f)
                    StopComboAudio(e);
            }
            else if (!paused && baseDt > 0f)
            {
                if (pendingComboMusicDelay >= 0f)
                {
                    pendingComboMusicDelay -= baseDt;
                    if (pendingComboMusicDelay <= 0f)
                    {
                        pendingComboMusicDelay = -1f;
                        StartComboMusic(e, paused);
                    }
                }
                if (pendingComboFollowupDelay >= 0f)
                {
                    pendingComboFollowupDelay -= baseDt;
                    if (pendingComboFollowupDelay <= 0f)
                    {
                        pendingComboFollowupDelay = -1f;
                        PlayComboVoice2D(e, VoiceDagaKotowaruFollowup, ComboVoiceVolume);
                    }
                }
            }

            bool isReviving = combo != null && unit.IsAlive && combo.IsReviving;
            bool isAwakened = unit.IsAlive && RohanCombo.IsAwakened(unit);
            if (isReviving || isAwakened || reviveVfx != null)
            {
                var rfx = (isReviving || isAwakened) ? EnsureReviveVfx() : reviveVfx;
                rfx?.Sync(e?.Transform, isReviving, isAwakened, hidden, paused ? 0f : baseDt, cam);
            }

            if (isReviving)
            {
                wasReviving = true;
                float p = combo.ReviveProgress01;

                if (!hidden && e?.Transform != null)
                {
                    var groundCenter = new Vector3(
                        e.Transform.position.x,
                        WorldScale.GroundY(e.Transform.position.x, e.Transform.position.z),
                        e.Transform.position.z);
                    owner.PushAoeZoneDecal(
                        groundCenter,
                        combo.PushRadius,
                        new Color(1.00f, 0.85f, 0.14f, 0.44f),
                        new Color(1.00f, 0.96f, 0.40f, 0.88f),
                        yawDeg: p * 170f,
                        dashed: false);

                    float waveFrac = (p * 2.6f) % 1f;
                    float waveRadius = Mathf.Lerp(80f, combo.PushRadius, waveFrac);
                    float waveAlpha = (1f - waveFrac) * 0.72f;
                    owner.PushAoeZoneDecal(
                        groundCenter,
                        waveRadius,
                        new Color(1.00f, 0.90f, 0.22f, waveAlpha * 0.55f),
                        new Color(1.00f, 0.98f, 0.52f, waveAlpha),
                        yawDeg: -p * 110f,
                        dashed: true);

                    reviveVfxPulseTimer -= rohanDt;
                    if (reviveVfxPulseTimer <= 0f)
                    {
                        reviveVfxPulseTimer = 0.22f;
                        Vector3 pos = e.Transform.position + Vector3.up * 0.95f;
                        var vfx = EnsurePageVfx();
                        vfx.SpawnSketchBurst(pos, Vector3.up * 0.40f,
                            startScale: 0.42f, endScale: 2.35f, duration: 0.40f, peakAlpha: 1.15f,
                            ReviveGoldPrimary, ReviveGoldSecondary);
                        vfx.SpawnPaperBurst(pos, Vector3.up * 1.45f, count: 7, speedScale: 1.15f, includeInk: true);
                    }
                }

                if (!hidden && e != null && e.Animation != null)
                {
                    const float standUpSplit = 0.58f;
                    if (p < standUpSplit)
                    {
                        string recClip = ResolveAnimClip(e.Animation, "recovery") ?? ResolveAnimClip(e.Animation, "jojo_pose_2");
                        if (recClip != null)
                        {
                            var st = e.Animation[recClip];
                            if (e.Clip != recClip)
                                UnitViews.PlayFromStart(e, recClip, 0f, unit.TimeScale, fadeOverride: 0.04f);
                            if (st != null)
                            {
                                st.wrapMode = WrapMode.ClampForever;
                                st.speed = 0f;
                                st.time = Mathf.Lerp(0f, st.length, p / standUpSplit);
                                if (e.Bodygroups != null) e.Bodygroups.ApplyAt(st.clip, st.time);
                            }
                            e.ActionBaseRate = 0f;
                            e.ActionRemaining = float.PositiveInfinity;
                            e.PlayOutRate = -1f;
                        }
                    }
                    else
                    {
                        string poseClip = ResolveAnimClip(e.Animation, "jojo_pose_2") ?? ResolveAnimClip(e.Animation, "jojo_pose_1");
                        if (poseClip != null)
                        {
                            var st = e.Animation[poseClip];
                            if (e.Clip != poseClip)
                                UnitViews.PlayFromStart(e, poseClip, unit.TimeScale, unit.TimeScale, fadeOverride: 0.10f);
                            if (st != null) st.wrapMode = WrapMode.Loop;
                            e.ActionBaseRate = 1.0f;
                            e.ActionRemaining = float.PositiveInfinity;
                            e.PlayOutRate = -1f;
                        }
                    }
                }
                return true;
            }

            if (wasReviving)
            {
                wasReviving = false;
                reviveVfxPulseTimer = 0f;
                if (e != null)
                {
                    e.ActionRemaining = 0f;
                    e.PlayOutRate = -1f;
                }
            }

            return false;
        }

        void PlayComboVoice2D(UnitViews.Entry e, string clipPath, float volumeScale)
        {
            if (e?.Transform == null || string.IsNullOrEmpty(clipPath)) return;
            var clip = UnitViews.LoadClip(clipPath);
            if (clip == null) return;
            if (comboVoice2D == null)
                comboVoice2D = UnitViews.AddAudioSource(e.Transform.gameObject, spatial: false, priority: 28);
            comboVoice2D.Stop();
            comboVoice2D.clip = clip;
            comboVoice2D.loop = false;
            comboVoice2D.volume = GameSettings.Current.SfxVolume * volumeScale;
            comboVoice2D.Play();
            comboVoicePaused = false;
        }

        void StartComboMusic(UnitViews.Entry e, bool paused)
        {
            if (e?.Transform == null) return;
            var ostClip = UnitViews.LoadClip(MusicDagaKotowaru);
            if (ostClip == null) return;
            if (e.ComboMusic == null)
                e.ComboMusic = UnitViews.AddAudioSource(e.Transform.gameObject, spatial: false, priority: 32);
            else
                UnitViews.ConfigureAudioSource(e.ComboMusic, spatial: false, priority: 32);
            e.ComboMusic.Stop();
            e.ComboMusic.clip = ostClip;
            e.ComboMusic.loop = true;
            e.ComboMusic.time = 0f;
            e.ComboMusic.volume = GameSettings.Current.MusicVolume;
            e.ComboMusic.Play();
            if (paused) e.ComboMusic.Pause();
            comboMusicPlaying = true;
        }

        void StopComboAudio(UnitViews.Entry e)
        {
            pendingComboMusicDelay = -1f;
            pendingComboFollowupDelay = -1f;
            comboMusicPlaying = false;
            comboVoicePaused = false;
            if (comboVoice2D != null && comboVoice2D.isPlaying)
                comboVoice2D.Stop();
            if (e?.ComboMusic != null)
            {
                e.ComboMusic.Stop();
                e.ComboMusic.loop = false;
            }
        }

        void HandleScruffThrowCue(UnitViews owner, UnitViews.Entry e, Unit rohan, System.Numerics.Vector2 simPos, int secondaryId, bool own, bool rohanHidden)
        {
            RohanW.DecodeCue(secondaryId, out int targetId, out int cueKind);
            var targetTr = owner.Drawn(targetId, out bool targetHidden);
            var targetUnit = owner.ResolveDrawnUnit(targetId);
            bool isEnemyTarget = targetUnit != null && rohan.IsHostile(targetUnit);

            if (cueKind == RohanW.CueAbort)
                return;

            Vector3 worldPos = (!targetHidden && targetTr != null)
                ? targetTr.position
                : WorldScale.ToWorld(simPos);

            if (cueKind == RohanW.CueGrab)
            {
                if (!rohanHidden)
                {
                    string voice = (voiceCycle++ % 3) switch
                    {
                        0 => VoiceThrow1,
                        1 => VoiceThrow2,
                        _ => VoiceThrow3,
                    };
                    PlayRohanVoice(e, voice, VoiceVolume);
                }

                if (!targetHidden && targetTr != null)
                {
                    owner.PlayPositionalSound(SfxStandHit, worldPos, rohan.TimeScale, rohan.Id, 0.56f);
                    owner.PlayPositionalSound(SfxDraw2, worldPos, rohan.TimeScale, rohan.Id, 0.52f);
                    if (isEnemyTarget) owner.TriggerHitFlash(targetId, 0.12f);
                    if (own) FollowCamera.Shake(2.2f, 0.07f);

                    Vector3 collarPos = worldPos + Vector3.up * 1.46f;
                    var vfx = EnsurePageVfx();
                    vfx.SpawnSketchBurst(collarPos, Vector3.up * 0.25f,
                        startScale: 0.22f, endScale: 0.92f, duration: 0.22f, peakAlpha: 0.92f,
                        RipImpactPrimary, RipImpactSecondary);
                    vfx.SpawnPaperBurst(collarPos, Vector3.up * 0.85f, count: 6, speedScale: 0.95f, includeInk: true);
                }
                else if (!rohanHidden)
                {
                    UnitViews.PlaySound(e, SfxStandHit, 0.56f);
                }
                return;
            }

            if (cueKind == RohanW.CueLaunch)
            {
                if (!targetHidden && targetTr != null)
                {
                    owner.PlayPositionalSound(SfxSkillWind, worldPos, rohan.TimeScale, rohan.Id, 0.66f);
                    owner.PlayPositionalSound(SfxDraw3, worldPos, rohan.TimeScale, rohan.Id, 0.54f);
                    if (own) FollowCamera.Shake(3.0f, 0.09f);

                    Vector3 launchFwd = ResolveForward(targetUnit, targetTr);
                    Vector3 burstPos = worldPos + Vector3.up * 1.25f;
                    var vfx = EnsurePageVfx();
                    vfx.SpawnSketchBurst(burstPos, launchFwd * 0.65f + Vector3.up * 0.25f,
                        startScale: 0.28f, endScale: 1.22f, duration: 0.26f, peakAlpha: 0.96f,
                        SlamImpactPrimary, SlamImpactSecondary);
                    vfx.SpawnPaperBurst(burstPos, launchFwd * 1.85f + Vector3.up * 0.65f, count: 10, speedScale: 1.38f, includeInk: true);
                }
                else if (!rohanHidden)
                {
                    UnitViews.PlaySound(e, SfxSkillWind, 0.66f);
                }
                return;
            }

            // CueImpact: landing shockwave AoE!
            bool impactVisible = !targetHidden || owner.IsPointVisible(simPos);
            if (!impactVisible) return;

            Vector3 impactWorld = WorldScale.ToWorld(simPos);
            owner.PlayPositionalSound(SfxStandSlam, impactWorld, rohan.TimeScale, rohan.Id, 0.72f);
            owner.PlayPositionalSound(SfxDoubleHit, impactWorld, rohan.TimeScale, rohan.Id, 0.60f);
            owner.PlayPositionalSound(SfxFlash, impactWorld, rohan.TimeScale, rohan.Id, 0.52f);
            owner.PlayPositionalSound(SfxDraw3, impactWorld, rohan.TimeScale, rohan.Id, 0.56f);

            if (own) FollowCamera.Shake(6.4f, 0.16f);
            if (isEnemyTarget && !targetHidden) owner.TriggerHitFlash(targetId, 0.18f);

            float impactRadiusM = (RohanW.Of(rohan)?.ImpactRadius ?? 260f) * WorldScale.MetersPerUnit;
            Vector3 slamPos = impactWorld + Vector3.up * 0.42f;
            var impactVfx = EnsurePageVfx();
            impactVfx.SpawnSketchBurst(slamPos, Vector3.up * 0.18f,
                startScale: impactRadiusM * 0.35f, endScale: impactRadiusM * 1.05f, duration: 0.40f, peakAlpha: 1.12f,
                SlamImpactPrimary, SlamImpactSecondary);
            impactVfx.SpawnSketchBurst(slamPos + Vector3.up * 0.22f, Vector3.up * 0.32f,
                startScale: 0.32f, endScale: impactRadiusM * 0.72f, duration: 0.32f, peakAlpha: 1.02f,
                SlamImpactSecondary, SlamImpactPrimary);
            impactVfx.SpawnPaperBurst(slamPos + Vector3.up * 0.35f, Vector3.up * 1.55f, count: 22, speedScale: 1.72f, includeInk: true);
        }

        void HandleStandCue(UnitViews owner, UnitViews.Entry e, Unit rohan, System.Numerics.Vector2 simPos, int secondaryId, bool own, bool hidden)
        {
            RohanStandController.DecodeCue(secondaryId, out int cueKind, out int targetId, out _);
            if (cueKind == RohanStandController.CueRuleInscribed)
            {
                var targetTr = owner.Drawn(targetId, out bool targetHidden);
                if (!hidden)
                    UnitViews.PlaySound(e, SfxDraw3, 0.54f);
                if (!targetHidden && targetTr != null)
                {
                    owner.PlayPositionalSound(SfxSpark1, targetTr.position, rohan.TimeScale, rohan.Id, 0.52f);
                    Vector3 pos = targetTr.position + Vector3.up * 1.42f;
                    var vfx = EnsurePageVfx();
                    vfx.SpawnSketchBurst(pos, Vector3.up * 0.25f,
                        startScale: 0.28f, endScale: 1.15f, duration: 0.34f, peakAlpha: 0.94f,
                        RipImpactPrimary, RipImpactSecondary);
                    vfx.SpawnPaperBurst(pos, Vector3.up * 1.15f, count: 10, speedScale: 1.15f, includeInk: true);
                    if (own) FollowCamera.Shake(2.2f, 0.08f);
                }
                return;
            }
            if (cueKind == RohanStandController.CueRuleTriggered)
            {
                var targetTr = owner.Drawn(targetId, out bool targetHidden);
                Vector3 pos = (!targetHidden && targetTr != null) ? targetTr.position : WorldScale.ToWorld(simPos);
                if (!targetHidden)
                {
                    owner.PlayPositionalSound(SfxFlash, pos, rohan.TimeScale, rohan.Id, 0.68f);
                    owner.PlayPositionalSound(SfxRipSlash, pos, rohan.TimeScale, rohan.Id, 0.62f);
                    owner.PlayPositionalSound(SfxDraw3, pos, rohan.TimeScale, rohan.Id, 0.58f);
                }
                if (!targetHidden && targetTr != null)
                {
                    var targetUnit = owner.ResolveDrawnUnit(targetId);
                    Vector3 targetFwd = ResolveForward(targetUnit, targetTr);
                    var vfx = EnsurePageVfx();
                    vfx.SpawnFaceBookOpen(targetTr, targetFwd, duration: 1.05f);
                    Vector3 hitPos = targetTr.position + Vector3.up * 1.38f;
                    // Rip locally even when the author is far away or hidden in fog.
                    vfx.SpawnPageRip(targetTr, targetFwd, null, hitPos + targetFwd * 1.15f + Vector3.up * 0.85f,
                        duration: 1.24f, tearDuration: 0.22f, holdDuration: 0.10f);
                    owner.PlayPositionalSound(SfxPageRip, hitPos, targetUnit?.TimeScale ?? 1f, targetId, 0.9f);
                    vfx.SpawnSketchBurst(hitPos, Vector3.up * 0.22f,
                        startScale: 0.42f, endScale: 1.75f, duration: 0.46f, peakAlpha: 1.15f,
                        SlamImpactPrimary, SlamImpactSecondary);
                    vfx.SpawnPaperBurst(hitPos, Vector3.up * 1.55f, count: 20, speedScale: 1.58f, includeInk: true);
                    owner.TriggerHitFlash(targetId, 0.22f);
                    if (own) FollowCamera.Shake(5.5f, 0.14f);
                }
                return;
            }
            if (hidden) return;
            switch (cueKind)
            {
                case RohanStandController.CueSummon:
                    UnitViews.PlaySound(e, SfxStandAppear, 0.62f);
                    break;
                case RohanStandController.CueDismiss:
                    UnitViews.PlaySound(e, SfxStandDisappear, 0.58f);
                    break;
                case RohanStandController.CueAttackHit:
                    UnitViews.PlaySound(e, SfxStandHit, 0.65f);
                    break;
                case RohanStandController.CueTeleportSync:
                case RohanStandController.CueRecallAfterStun:
                    UnitViews.PlaySound(e, SfxFlash, 0.58f);
                    break;
            }
        }

        static void PlayRohanVoice(UnitViews.Entry e, string clipPath, float volumeScale = VoiceVolume)
        {
            if (e == null || string.IsNullOrEmpty(clipPath)) return;
            if (PhantomSounds.ShouldSuppressRealSound()) return;
            var src = e.VoiceAudio != null ? e.VoiceAudio : e.Audio;
            if (src == null || !src.isActiveAndEnabled) return;
            var clip = UnitViews.LoadClip(clipPath, defaultIkkiFolder: false);
            if (clip == null) return;
            if (src == e.VoiceAudio && src.isPlaying) src.Stop();
            src.PlayOneShot(clip, GameSettings.Current.SfxVolume * volumeScale);
        }

        void DrawActivePaperStacks(UnitViews owner, Unit rohan)
        {
            var stackAb = RohanPaperStack.Of(rohan);
            if (stackAb == null) return;
            var stacks = stackAb.ActiveStacks;
            if (stacks.Count == 0) return;

            bool hasDetonation = RohanTalents.HasManuscriptDetonation(rohan);
            for (int i = 0; i < stacks.Count; i++)
            {
                var st = stacks[i];
                if (st.Remaining <= 0f || !owner.IsPointVisible(st.Position)) continue;

                float elapsed = Mathf.Max(0f, st.Duration - st.Remaining);
                Vector3 groundPos = WorldScale.ToWorld(st.Position);
                RohanPageVfx.DrawPaperStack(groundPos, st.FacingAngle, elapsed, st.Remaining, st.Duration);

                float fade = st.Remaining < 0.75f ? Mathf.Clamp01(st.Remaining / 0.75f) : 1f;
                float pulse = 0.85f + 0.15f * Mathf.Sin(elapsed * 4.0f + st.Id);
                bool chainArmed = hasDetonation && st.ChainRemaining > 0f;
                owner.PushAoeZoneDecal(
                    groundPos,
                    stackAb.TriggerRadius,
                    chainArmed
                        ? new Color(1.00f, 0.78f, 0.18f, 0.52f * fade)
                        : hasDetonation
                            ? new Color(0.58f, 0.90f, 0.34f, 0.36f * fade)
                            : new Color(0.24f, 0.88f, 0.50f, 0.34f * fade),
                    chainArmed
                        ? new Color(2.40f, 1.95f, 0.42f, 0.78f * fade)
                        : hasDetonation
                            ? new Color(1.45f, 1.24f, 0.38f, 0.46f * pulse * fade)
                            : new Color(0.88f, 1.32f, 0.48f, 0.42f * pulse * fade),
                    yawDeg: elapsed * (chainArmed ? 95f : 14f),
                    dashed: !chainArmed);

                if (chainArmed)
                {
                    float frac = 1f - Mathf.Clamp01(st.ChainRemaining / Mathf.Max(0.01f, RohanTalents.ManuscriptChainDelay));
                    float ringRadius = Mathf.Lerp(stackAb.TriggerRadius * 1.15f, RohanTalents.ManuscriptExplosionRadius, frac);
                    owner.PushAoeZoneDecal(
                        groundPos,
                        ringRadius,
                        new Color(1.00f, 0.82f, 0.24f, (0.20f + 0.32f * frac) * fade),
                        new Color(2.80f, 2.20f, 0.45f, (0.55f + 0.40f * frac) * fade),
                        yawDeg: -elapsed * 120f,
                        dashed: false);
                }
            }
        }

        void HandlePaperStackCue(UnitViews owner, UnitViews.Entry e, Unit rohan, System.Numerics.Vector2 simPos, int secondaryId, bool own)
        {
            RohanPaperStack.DecodeCue(secondaryId, out int cueKind, out int victimId, out int hudSlot);
            if (cueKind == RohanPaperStack.CueSheetHit)
            {
                ShowPaperImpact(owner, rohan, simPos, own, punch: false, sheet: true);
                return;
            }

            bool posVisible = owner.IsPointVisible(simPos);
            Vector3 stackWorld = WorldScale.ToWorld(simPos);

            if (cueKind == RohanPaperStack.CuePlaced)
            {
                if (!posVisible) return;
                owner.PlayPositionalSound(SfxPageHit, stackWorld, rohan.TimeScale, rohan.Id, 0.56f);
                var vfx = EnsurePageVfx();
                vfx.SpawnSketchBurst(stackWorld + Vector3.up * 0.24f, Vector3.up * 0.12f,
                    startScale: 0.24f, endScale: 0.96f, duration: 0.26f, peakAlpha: 0.84f,
                    RipImpactPrimary, RipImpactSecondary);
                vfx.SpawnPaperBurst(stackWorld + Vector3.up * 0.25f, Vector3.up * 0.75f,
                    count: 6, speedScale: 0.78f, includeInk: false);
                return;
            }

            bool victimHidden = false;
            var victimTr = victimId >= 0 ? owner.Drawn(victimId, out victimHidden) : null;
            bool anyVisible = posVisible || (victimTr != null && !victimHidden);
            if (!anyVisible) return;

            var burstVfx = EnsurePageVfx();
            Vector3 burstPos = stackWorld + Vector3.up * 0.65f;
            bool detonation = cueKind == RohanPaperStack.CueBurstDetonation
                || cueKind == RohanPaperStack.CueBurstKnockbackDetonation;
            bool knocked = cueKind == RohanPaperStack.CueBurstKnockback
                || cueKind == RohanPaperStack.CueBurstKnockbackDetonation;

            owner.PlayPositionalSound(SfxPageHit, burstPos, rohan.TimeScale, rohan.Id, detonation || knocked ? 1.0f : 0.90f);
            owner.PlayPositionalSound(SfxSkillWind, burstPos, rohan.TimeScale, rohan.Id, detonation ? 0.92f : knocked ? 0.80f : 0.58f);
            if (detonation)
            {
                owner.PlayPositionalSound(SfxFlash, burstPos, rohan.TimeScale, rohan.Id, 0.78f);
                owner.PlayPositionalSound(SfxDoubleHit, burstPos, rohan.TimeScale, rohan.Id, 0.72f);
                burstVfx.SpawnSketchBurst(burstPos, Vector3.up * 0.24f,
                    startScale: 0.45f, endScale: 3.15f, duration: 0.44f,
                    peakAlpha: 1.35f,
                    ReviveGoldPrimary, ReviveGoldSecondary);
                burstVfx.SpawnSketchBurst(burstPos + Vector3.up * 0.12f, Vector3.up * 0.16f,
                    startScale: 0.28f, endScale: 2.20f, duration: 0.34f,
                    peakAlpha: 1.10f,
                    SlamImpactSecondary, SlamImpactPrimary);
                burstVfx.SpawnPaperBurst(burstPos, Vector3.up * 1.85f,
                    count: 34, speedScale: 2.05f, includeInk: true);
                if (own) FollowCamera.Shake(7.2f, 0.18f);
            }
            else
            {
                burstVfx.SpawnSketchBurst(burstPos, Vector3.up * 0.22f,
                    startScale: 0.34f, endScale: knocked ? 2.10f : 1.38f, duration: knocked ? 0.42f : 0.28f,
                    peakAlpha: knocked ? 1.18f : 0.96f,
                    knocked ? SlamImpactSecondary : RipImpactPrimary,
                    knocked ? SlamImpactPrimary : RipImpactSecondary);
                burstVfx.SpawnPaperBurst(burstPos, Vector3.up * (knocked ? 1.55f : 1.05f),
                    count: knocked ? 24 : 14, speedScale: knocked ? 1.68f : 1.24f, includeInk: true);
            }

            if (!knocked)
            {
                if (victimId >= 0 && victimTr != null && !victimHidden)
                    owner.TriggerHitFlash(victimId, detonation ? 0.18f : 0.12f);
                return;
            }

            owner.PlayPositionalSound(SfxPageRip, burstPos, rohan.TimeScale, rohan.Id, 0.98f);
            owner.PlayPositionalSound(SfxRipSlash, burstPos, rohan.TimeScale, rohan.Id, 0.72f);
            if (own && !detonation) FollowCamera.Shake(6.4f, 0.16f);

            if (victimId >= 0 && victimTr != null && !victimHidden)
            {
                owner.TriggerHitFlash(victimId, 0.22f);
                var victimUnit = owner.ResolveDrawnUnit(victimId);
                Vector3 victimFwd = ResolveForward(victimUnit, victimTr);
                Texture2D slotIcon = ResolveVictimSlotIcon(victimUnit, hudSlot);
                Vector3 hitCenter = victimTr.position + Vector3.up * 1.38f;
                burstVfx.SpawnFaceBookOpen(victimTr, victimFwd, duration: 1.05f);
                burstVfx.SpawnPageRip(victimTr, victimFwd, null,
                    hitCenter + victimFwd * 1.15f + Vector3.up * 0.85f,
                    optionalSkillIcon: slotIcon, duration: 1.24f, tearDuration: 0.22f, holdDuration: 0.10f);
                standStrokes.Sweep(hitCenter, victimFwd, RipSweepRoll, RipSweepScale, 0.20f, gold: true);
            }
        }

        void HandleRipPageCue(UnitViews owner, UnitViews.Entry e, Unit rohan, int secondaryId, bool own, bool rohanHidden)
        {
            RohanE.DecodeRipCue(secondaryId, out int victimId, out int hudSlot, out int cueKind);
            var victimTr = owner.Drawn(victimId, out bool victimHidden);

            if (cueKind == RohanE.CueAbort)
            {
                empoweredQ.Clear();
                standStrokes.Clear();
                if (wasRipping && e.Clip == "hha_hit")
                {
                    e.ActionRemaining = 0f;
                    e.PlayOutRate = -1f;
                }
                wasRipping = false;
                pageVfx?.CancelPageRip(activeRipVfxId);
                pageVfx?.CancelFaceBook(activeRipFaceBookId);
                activeRipVfxId = 0;
                activeRipFaceBookId = 0;
                return;
            }

            if (cueKind == RohanE.CueStart)
            {
                bool landed = RohanE.Of(rohan)?.RipFromMelee == true;
                if (!landed) empoweredQ.Clear();
                // Grab contact + start of slow 0.50 s page tear (tension spans p=0..0.48 = exact 0.50 s stun!).
                if (!rohanHidden)
                {
                    UnitViews.PlaySound(e, SfxStandHit, 0.50f);
                    UnitViews.PlaySound(e, SfxDraw1, 0.58f);
                }
                else if (!victimHidden && victimTr != null)
                {
                    owner.PlayPositionalSound(SfxStandHit, victimTr.position, rohan.TimeScale, rohan.Id, 0.50f);
                    owner.PlayPositionalSound(SfxDraw1, victimTr.position, rohan.TimeScale, rohan.Id, 0.58f);
                }

                if (victimHidden || victimTr == null) return;

                if (own) FollowCamera.Shake(landed ? 5.2f : 2.2f, landed ? 0.13f : 0.08f);
                owner.TriggerHitFlash(victimId, 0.10f);

                var victimUnit = owner.ResolveDrawnUnit(victimId);
                Vector3 victimFwd = ResolveForward(victimUnit, victimTr);
                Vector3 rohanFwd = ResolveForward(rohan, e.Transform);
                Vector3 handFallback = e.Transform != null
                    ? e.Transform.position + Vector3.up * 1.32f + rohanFwd * 0.48f
                    : victimTr.position + Vector3.up * 1.32f;

                var vfx = EnsurePageVfx();
                float stunDur = RohanE.Of(rohan)?.StunDuration ?? 0.50f;
                if (landed)
                {
                    Vector3 ground = victimTr.position + Vector3.up * 0.32f;
                    owner.PlayPositionalSound("Rohan/Sfx/S_groundHit", ground, rohan.TimeScale, rohan.Id, 0.78f);
                    vfx.SpawnSketchBurst(ground, Vector3.up * 0.6f, 0.48f, 2.6f, 0.26f, 1.1f,
                        SlamImpactPrimary, SlamImpactSecondary);
                }
                // Stand's single opening punch pops the enemy's face-book open with a crisp emerald-gold strike flash!
                Vector3 openImpactPos = victimTr.position + Vector3.up * 1.42f - rohanFwd * 0.14f;
                if (!landed)
                    standStrokes.Sweep(openImpactPos, rohanFwd, -32f, 1.06f, 0.17f, gold: false);
                vfx.SpawnSketchBurst(openImpactPos, rohanFwd * 0.25f + Vector3.up * 0.10f,
                    startScale: 0.24f, endScale: 0.96f, duration: 0.24f, peakAlpha: 0.95f,
                    RipImpactPrimary, RipImpactSecondary);
                vfx.SpawnPaperBurst(openImpactPos, rohanFwd * 0.85f + Vector3.up * 0.35f, count: 7, speedScale: 0.92f, includeInk: true);

                // Stage 1 (stunDur = 0.50 s): slow tear -> Stage 2 (0.36 s): held in hand -> Stage 3 (1.15 s): released & leaf-flutters down!
                const float holdDur = 0.36f;
                const float fallDur = 1.15f;
                activeRipFaceBookId = vfx.SpawnFaceBookOpen(victimTr, victimFwd, duration: stunDur + 0.55f);
                activeRipVfxId = vfx.SpawnPageRip(victimTr, victimFwd, e.Transform, handFallback,
                    optionalSkillIcon: null, duration: stunDur + holdDur + fallDur,
                    tearDuration: stunDur, holdDuration: holdDur);
                return;
            }

            // E and empowered Q share the same confirmed snap, including instant tears.
            if (!rohanHidden)
                UnitViews.PlaySound(e, SfxPageRip);
            else if (!victimHidden && victimTr != null)
                owner.PlayPositionalSound(SfxPageRip, victimTr.position, rohan.TimeScale, rohan.Id);

            if (victimHidden || victimTr == null)
            {
                activeRipVfxId = 0;
                activeRipFaceBookId = 0;
                return;
            }

            if (own) FollowCamera.Shake(6.2f, 0.16f);
            owner.TriggerHitFlash(victimId, 0.20f);

            var finVictimUnit = owner.ResolveDrawnUnit(victimId);
            Vector3 finVictimFwd = ResolveForward(finVictimUnit, victimTr);
            Vector3 finRohanFwd = ResolveForward(rohan, e.Transform);
            Texture2D slotIcon = ResolveVictimSlotIcon(finVictimUnit, hudSlot);

            var finVfx = EnsurePageVfx();
            if (activeRipVfxId > 0)
            {
                finVfx.SetPageRipSkillIcon(activeRipVfxId, slotIcon);
            }
            else
            {
                // Immediate finish fallback (e.g. target was stun-immune): show a crisp snap page-rip!
                Vector3 handFallback = e.Transform != null
                    ? e.Transform.position + Vector3.up * 1.32f + finRohanFwd * 0.48f
                    : victimTr.position + Vector3.up * 1.32f;
                finVfx.SpawnFaceBookOpen(victimTr, finVictimFwd, duration: 0.90f);
                finVfx.SpawnPageRip(victimTr, finVictimFwd, e.Transform, handFallback, optionalSkillIcon: slotIcon, duration: 1.05f);
            }
            activeRipVfxId = 0;
            activeRipFaceBookId = 0;

            Vector3 hitCenter = victimTr.position + Vector3.up * 1.38f;
            if (!empoweredQ.TryFinish(victimId, hitCenter, finRohanFwd))
                standStrokes.Sweep(hitCenter, finRohanFwd, RipSweepRoll, RipSweepScale, 0.20f, gold: true);
            finVfx.SpawnSketchBurst(hitCenter, finRohanFwd * 0.45f + Vector3.up * 0.18f,
                startScale: 0.40f, endScale: 1.50f, duration: 0.42f, peakAlpha: 1.08f,
                RipImpactPrimary, RipImpactSecondary);
            finVfx.SpawnPaperBurst(hitCenter, finRohanFwd * 1.65f + Vector3.up * 0.58f, count: 18, speedScale: 1.52f, includeInk: true);
        }

        void HandleSafetyLockCue(UnitViews owner, UnitViews.Entry e, Unit rohan, int secondaryId, bool own, bool rohanHidden)
        {
            RohanR.DecodeCue(secondaryId, out int victimId, out int cueBeat);
            if (cueBeat == RohanR.CueDashStart)
            {
                if (!rohanHidden && e?.Transform != null)
                {
                    UnitViews.PlaySound(e, SfxSkillWind, 0.62f);
                    Vector3 fwd = ResolveForward(rohan, e.Transform);
                    Vector3 burstPos = e.Transform.position + fwd * 0.65f + Vector3.up * 1.15f;
                    EnsurePageVfx().SpawnPaperBurst(burstPos, fwd * 1.35f + Vector3.up * 0.35f,
                        count: 8, speedScale: 1.25f, includeInk: true);
                }
                return;
            }
            if (cueBeat == RohanR.CueClash)
            {
                if (!rohanHidden && e?.Transform != null)
                {
                    UnitViews.PlaySound(e, SfxSpark, 0.72f);
                    UnitViews.PlaySound(e, SfxFlash, 0.60f);
                }
                if (own) FollowCamera.Shake(4.2f, 0.10f);
                return;
            }

            var victimTr = owner.Drawn(victimId, out bool victimHidden);

            if (cueBeat > RohanR.CueSlam)
            {
                HandleSafetyLockFlurryBeat(owner, rohan, victimId, victimTr, victimHidden, cueBeat, own);
                return;
            }

            // Initial Stand collision slam + Face-Book open + BIG 3D padlock snap + iconic «Safety Lock!» line!
            if (!rohanHidden)
                PlayRohanVoice(e, VoiceSafetyLock, VoiceVolume + 0.08f);

            if (!victimHidden && victimTr != null)
            {
                owner.PlayPositionalSound(SfxStandSlam, victimTr.position, rohan.TimeScale, rohan.Id, 0.62f);
                owner.PlayPositionalSound(SfxDraw2, victimTr.position, rohan.TimeScale, rohan.Id, 0.56f);
                owner.PlayPositionalSound(SfxFlash, victimTr.position, rohan.TimeScale, rohan.Id, 0.54f);
            }
            else if (!rohanHidden)
            {
                UnitViews.PlaySound(e, SfxStandSlam, 0.62f);
                UnitViews.PlaySound(e, SfxDraw2, 0.56f);
                UnitViews.PlaySound(e, SfxFlash, 0.54f);
            }

            if (victimHidden || victimTr == null) return;

            if (own) FollowCamera.Shake(5.4f, 0.14f);
            owner.TriggerHitFlash(victimId, 0.18f);

            var victimUnit = owner.ResolveDrawnUnit(victimId);
            Vector3 victimFwd = ResolveForward(victimUnit, victimTr);
            Vector3 impactDir = e.Transform != null
                ? (victimTr.position - e.Transform.position)
                : -victimFwd;
            impactDir.y = 0f;
            if (impactDir.sqrMagnitude > 1e-4f) impactDir.Normalize();
            else impactDir = -victimFwd;

            // Victim's face opens like a book during the 1 s stun while Heaven's Door slams into them
            var vfx = EnsurePageVfx();
            vfx.SpawnFaceBookOpen(victimTr, victimFwd, duration: 1.20f);

            Vector3 slamPos = victimTr.position + Vector3.up * 1.28f;
            standStrokes.Sweep(slamPos, impactDir, -58f, 1.28f, 0.14f, gold: true);
            vfx.SpawnSketchBurst(slamPos, impactDir * 0.35f + Vector3.up * 0.15f,
                startScale: 0.40f, endScale: 1.65f, duration: 0.38f, peakAlpha: 1.05f,
                SlamImpactPrimary, SlamImpactSecondary);
            vfx.SpawnPaperBurst(slamPos, impactDir * 1.45f + Vector3.up * 0.65f, count: 16, speedScale: 1.45f, includeInk: true);

            // Snap the BIG 3D PADLOCK right onto the enemy's torso!
            float torsoH = victimUnit != null ? Loadouts.HeadHeight(victimUnit.Loadout) * WorldScale.MetersPerUnit * 0.62f : 1.18f;
            EnsureSafetyLockVfx().TriggerOrRefresh(victimId, victimTr, torsoH);
        }

        void HandleSafetyLockFlurryBeat(UnitViews owner, Unit rohan, int victimId, Transform victimTr, bool victimHidden, int cueBeat, bool own)
        {
            if (victimHidden || victimTr == null) return;

            int beat = cueBeat - 1;
            bool isFinisher = cueBeat >= RohanR.CueFinishBeat;
            var victimUnit = owner.ResolveDrawnUnit(victimId);

            Vector3 fwd = ResolveForward(victimUnit, victimTr);
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            right.Normalize();

            float sideSign = (beat & 1) == 0 ? 1f : -1f;
            float heightOff = isFinisher ? 1.26f : 1.12f + (beat % 3) * 0.16f;
            Vector3 hitPos = victimTr.position + Vector3.up * heightOff
                + right * (sideSign * (isFinisher ? 0.04f : 0.22f))
                + fwd * 0.18f;

            // Drive alternating hands from confirmed hits so a cleanse or block ends the flurry.
            float roll = isFinisher ? 44f : (sideSign > 0f ? 0f : 180f) + (beat % 3 - 1) * 32f;
            standStrokes.Sweep(hitPos, ResolveForward(rohan, null), roll,
                isFinisher ? 1.58f : 0.92f, isFinisher ? 0.26f : 0.13f,
                gold: isFinisher || sideSign < 0f, cross: isFinisher);

            var vfx = EnsurePageVfx();
            float endSc = isFinisher ? 1.85f : 0.90f;
            Color primary = (beat & 1) == 0 ? SlamImpactPrimary : SlamImpactSecondary;
            Color secondary = (beat & 1) == 0 ? SlamImpactSecondary : SlamImpactPrimary;
            vfx.SpawnSketchBurst(hitPos, right * (sideSign * (isFinisher ? 0.15f : 0.28f)) + Vector3.up * 0.18f,
                startScale: isFinisher ? 0.36f : 0.22f, endScale: endSc, duration: isFinisher ? 0.42f : 0.22f,
                peakAlpha: isFinisher ? 1.18f : 0.88f, primary, secondary);
            if (isFinisher)
            {
                vfx.SpawnSketchBurst(hitPos + Vector3.up * 0.16f, Vector3.up * 0.28f,
                    startScale: 0.28f, endScale: 1.38f, duration: 0.50f, peakAlpha: 0.95f,
                    SlamImpactSecondary, SlamImpactPrimary);
            }
            vfx.SpawnPaperBurst(hitPos, right * (sideSign * 1.15f) + Vector3.up * 0.65f,
                count: isFinisher ? 20 : 7, speedScale: isFinisher ? 1.65f : 1.08f, includeInk: true);

            owner.TriggerHitFlash(victimId, isFinisher ? 0.20f : 0.08f);
            if (own) FollowCamera.Shake(isFinisher ? 6.8f : 2.1f, isFinisher ? 0.16f : 0.06f);

            owner.PlayPositionalSound(isFinisher ? SfxStandSlam : SfxStandHit, hitPos, rohan.TimeScale, rohan.Id, isFinisher ? 0.68f : 0.42f);
            owner.PlayPositionalSound((beat & 1) == 0 ? SfxDraw1 : SfxDraw2, hitPos, rohan.TimeScale, rohan.Id, 0.44f);
            if (isFinisher)
            {
                owner.PlayPositionalSound(SfxDoubleHit, hitPos, rohan.TimeScale, rohan.Id, 0.58f);
                owner.PlayPositionalSound(SfxFlash, hitPos, rohan.TimeScale, rohan.Id, 0.54f);
            }
        }

        void HandleInspirationCue(UnitViews owner, UnitViews.Entry e, Unit rohan, int encodedCue, bool rohanHidden)
        {
            RohanF.DecodeCue(encodedCue, out int allyId, out int cueKind);

            if (cueKind == RohanF.CueZealDashStart)
            {
                if (!rohanHidden && e?.Transform != null)
                {
                    UnitViews.PlaySound(e, SfxStandRush, 0.72f);
                    UnitViews.PlaySound(e, SfxSkillWind, 0.65f);
                    Vector3 pos = e.Transform.position + Vector3.up * 1.1f;
                    Vector3 fwd = ResolveForward(rohan, e.Transform);
                    inkStrokes.Sweep(pos, fwd, 28f, 1.35f, 0.22f, gold: true);
                    EnsurePageVfx().SpawnSketchBurst(pos, fwd * 0.4f + Vector3.up * 0.15f,
                        0.48f, 1.20f, 0.26f, 0.92f, SlamImpactPrimary, SlamImpactSecondary);
                }
                return;
            }

            if (cueKind == RohanF.CueZealDashArrive)
            {
                if (!rohanHidden && e?.Transform != null)
                {
                    UnitViews.PlaySound(e, SfxSpark, 0.62f);
                    Vector3 pos = e.Transform.position + Vector3.up * 1.05f;
                    EnsurePageVfx().SpawnSketchBurst(pos, Vector3.up * 0.2f,
                        0.45f, 1.08f, 0.24f, 0.88f, SlamImpactSecondary, SlamImpactPrimary);
                }
                return;
            }

            var allyTr = owner.Drawn(allyId, out bool allyHidden);

            // Keep Rohan playing his rapid brush-sketching strokes (gha_cut) strictly within [0..1.12 s] (before the tail backward leap!).
            if (!rohanHidden && e.Animation != null)
            {
                string drawClip = ResolveAnimClip(e.Animation, "gha_cut");
                if (drawClip != null)
                {
                    e.ActionBaseRate = 1.95f;
                    e.ActionRemaining = 0.34f;
                    e.PlayOutRate = -1f;
                    if (e.Clip != drawClip)
                        UnitViews.PlayFromStart(e, drawClip, 1.95f * rohan.TimeScale, rohan.TimeScale);
                }
            }

            if (!rohanHidden)
            {
                UnitViews.PlaySound(e, SfxDraw2, 0.54f);
                UnitViews.PlaySound(e, SfxDraw3, 0.58f);
                UnitViews.PlaySound(e, SfxSpark, 0.56f);
                UnitViews.PlaySound(e, SfxFlash, 0.40f);
            }
            else if (!allyHidden && allyTr != null)
            {
                owner.PlayPositionalSound(SfxDraw3, allyTr.position, rohan.TimeScale, rohan.Id, 0.58f);
                owner.PlayPositionalSound(SfxSpark, allyTr.position, rohan.TimeScale, rohan.Id, 0.56f);
            }

            var insp = EnsureInspirationVfx();

            if (!rohanHidden && e.Transform != null)
            {
                Vector3 fwd = ResolveForward(rohan, e.Transform);
                Vector3 allyPos = (!allyHidden && allyTr != null) ? allyTr.position : e.Transform.position;
                bool remoteAlly = allyId != rohan.Id && !allyHidden && allyTr != null;
                insp.SpawnCastStroke(e.Transform.position, fwd, allyPos, remoteAlly);
            }

            if (!allyHidden && allyTr != null)
            {
                var allyUnit = owner.ResolveDrawnUnit(allyId);
                float headH = allyUnit != null ? Loadouts.HeadHeight(allyUnit.Loadout) * WorldScale.MetersPerUnit : 1.90f;
                insp.SpawnEpiphanyBurst(allyTr.position, headH);
                if (cueKind == RohanF.CueZealHeal)
                {
                    EnsurePageVfx().SpawnSketchBurst(
                        allyTr.position + Vector3.up * 1.15f,
                        Vector3.up * 0.25f,
                        0.55f, 1.32f, 0.34f, 0.92f,
                        new Color(0.32f, 2.35f, 1.25f, 1f),
                        new Color(2.45f, 1.92f, 0.42f, 1f));
                }
            }
        }

        void HandleStoryDrawCue(UnitViews owner, UnitViews.Entry e, Unit rohan, System.Numerics.Vector2 simPos, int cueKind)
        {
            if (!owner.IsPointVisible(simPos)) return;
            Vector3 wp = WorldScale.ToWorld(simPos) + Vector3.up * 0.32f;
            if (cueKind == RohanStoryAbility.CueWallStart)
            {
                string sfx = (storyDrawSfxCycle++ % 3) switch { 0 => SfxDraw1, 1 => SfxDraw2, _ => SfxDraw3 };
                owner.PlayPositionalSound(sfx, wp, rohan.TimeScale, rohan.Id, 0.42f);
                EnsurePageVfx().SpawnSketchBurst(wp, Vector3.up * 0.35f,
                    0.32f, 0.72f, 0.20f, 0.85f, RipImpactPrimary, RipImpactSecondary);
            }
            else if (cueKind == RohanStoryAbility.CueWallStep)
            {
                if ((storyDrawSfxCycle++ & 3) == 0)
                    owner.PlayPositionalSound(SfxDraw2, wp, rohan.TimeScale, rohan.Id, 0.24f);
                EnsurePageVfx().SpawnSketchBurst(wp, Vector3.up * 0.28f,
                    0.22f, 0.46f, 0.14f, 0.72f, RipImpactPrimary, RipImpactSecondary);
            }
            else if (cueKind == RohanStoryAbility.CueEraseStart)
            {
                owner.PlayPositionalSound(SfxPageHit, wp, rohan.TimeScale, rohan.Id, 0.40f);
                EnsurePageVfx().SpawnSketchBurst(wp, Vector3.up * 0.25f,
                    0.40f, 0.88f, 0.22f, 0.84f, new Color(2.1f, 2.0f, 1.75f, 1f), RipImpactPrimary);
            }
            else if (cueKind == RohanStoryAbility.CueEraseStep)
            {
                if ((storyDrawSfxCycle++ & 3) == 0)
                    owner.PlayPositionalSound(SfxSkillWind, wp, rohan.TimeScale, rohan.Id, 0.22f);
            }
            else if (cueKind == RohanStoryAbility.CueWallBlock)
            {
                owner.PlayPositionalSound(SfxSpark, wp, rohan.TimeScale, rohan.Id, 0.56f);
                owner.PlayPositionalSound(SfxStandHit, wp, rohan.TimeScale, rohan.Id, 0.44f);
                EnsurePageVfx().SpawnSketchBurst(wp + Vector3.up * 0.55f, Vector3.up * 0.20f,
                    0.42f, 1.05f, 0.24f, 0.92f, RipImpactPrimary, RipImpactSecondary);
            }
            else if (cueKind == RohanStoryAbility.CueWallBreak)
            {
                owner.PlayPositionalSound(SfxRipSlash, wp, rohan.TimeScale, rohan.Id, 0.65f);
                owner.PlayPositionalSound(SfxPageRip, wp, rohan.TimeScale, rohan.Id, 0.58f);
                var vfx = EnsurePageVfx();
                vfx.SpawnSketchBurst(wp + Vector3.up * 0.65f, Vector3.up * 0.35f,
                    0.55f, 1.38f, 0.32f, 0.96f, SlamImpactSecondary, SlamImpactPrimary);
                vfx.SpawnPaperBurst(wp + Vector3.up * 0.65f, Vector3.up * 0.65f,
                    count: 10, speedScale: 1.25f, includeInk: true);
            }
            else if (cueKind == RohanStoryAbility.CueObstacleEject)
            {
                owner.PlayPositionalSound(SfxSkillWind, wp, rohan.TimeScale, rohan.Id, 0.58f);
                owner.PlayPositionalSound(SfxPageHit, wp, rohan.TimeScale, rohan.Id, 0.48f);
                var vfx = EnsurePageVfx();
                vfx.SpawnSketchBurst(wp + Vector3.up * 0.55f, Vector3.up * 0.30f,
                    0.48f, 1.20f, 0.28f, 0.94f, new Color(2.15f, 2.02f, 1.72f, 1f), RipImpactPrimary);
                vfx.SpawnPaperBurst(wp + Vector3.up * 0.55f, Vector3.up * 0.55f,
                    count: 8, speedScale: 1.15f, includeInk: false);
            }
        }

        void HandleBeautifulArtCue(UnitViews owner, UnitViews.Entry e, Unit rohan, int secondaryId, bool own, bool rohanHidden)
        {
            RohanT.DecodeCue(secondaryId, out int victimId, out int cueKind, out int hudSlot);

            if (cueKind == RohanT.CueStart)
            {
                if (!rohanHidden)
                {
                    UnitViews.PlaySound(e, SfxFlash, 0.42f);
                    UnitViews.PlaySound(e, SfxSkillWind, 0.40f);
                }
                return;
            }

            if (cueKind != RohanT.CueBookFace || victimId < 0) return;

            bool rippedPage = hudSlot != 0xF;
            var victimTr = owner.Drawn(victimId, out bool victimHidden);
            if (!victimHidden && victimTr != null)
            {
                owner.PlayPositionalSound(SfxDraw2, victimTr.position, rohan.TimeScale, rohan.Id, 0.62f);
                owner.PlayPositionalSound(SfxFlash, victimTr.position, rohan.TimeScale, rohan.Id, 0.56f);
                owner.PlayPositionalSound(SfxSpark, victimTr.position, rohan.TimeScale, rohan.Id, 0.54f);
                if (rippedPage)
                    owner.PlayPositionalSound(SfxPageRip, victimTr.position, rohan.TimeScale, rohan.Id, 0.88f);
            }
            else if (!rohanHidden)
            {
                UnitViews.PlaySound(e, SfxDraw2, 0.52f);
                UnitViews.PlaySound(e, SfxFlash, 0.48f);
            }

            if (victimHidden || victimTr == null) return;

            if (own) FollowCamera.Shake(rippedPage ? 4.8f : 3.4f, rippedPage ? 0.13f : 0.10f);
            owner.TriggerHitFlash(victimId, 0.16f);

            var victimUnit = owner.ResolveDrawnUnit(victimId);
            Vector3 victimFwd = ResolveForward(victimUnit, victimTr);
            var vfx = EnsurePageVfx();

            float bookDur = RohanArtBookModifier.Of(victimUnit, rohan)?.Remaining
                ?? RohanT.Of(rohan)?.DebuffDuration
                ?? 2.0f;
            if (activeArtFaceBooks.TryGetValue(victimId, out int prevFbId))
                vfx.CancelFaceBook(prevFbId);
            activeArtFaceBooks[victimId] = vfx.SpawnFaceBookOpen(victimTr, victimFwd, duration: Mathf.Max(0.35f, bookDur), spawnSketchFlash: true);
            if (activeArtOverheadPages.TryGetValue(victimId, out int prevOvId))
                vfx.CancelOverheadPage(prevOvId);
            activeArtOverheadPages[victimId] = vfx.SpawnOverheadPage(victimTr, optionalRuleIcon: null, duration: Mathf.Max(0.50f, bookDur));

            Vector3 facePos = victimTr.position + Vector3.up * 1.48f + victimFwd * 0.12f;
            if (rippedPage)
            {
                Texture2D slotIcon = ResolveVictimSlotIcon(victimUnit, hudSlot);
                vfx.SpawnPageRip(victimTr, victimFwd, null,
                    facePos + victimFwd * 0.95f + Vector3.up * 0.65f,
                    optionalSkillIcon: slotIcon, duration: 1.24f, tearDuration: 0.22f, holdDuration: 0.10f);
            }
            vfx.SpawnSketchBurst(facePos, victimFwd * 0.25f + Vector3.up * 0.12f,
                startScale: 0.26f, endScale: 1.18f, duration: 0.36f, peakAlpha: 0.96f,
                RipImpactPrimary, RipImpactSecondary);
            vfx.SpawnPaperBurst(facePos, victimFwd * 0.95f + Vector3.up * 0.48f, count: 10, speedScale: 1.05f, includeInk: true);
        }

        void SyncTrackedStatuses(UnitViews owner, Simulation drawnWorld, Unit rohan, float baseDt, Camera cam)
        {
            safetyLockVfx?.BeginSync();
            inspirationVfx?.BeginAuraSync();
            seenArtFaceBooks.Clear();

            var units = drawnWorld.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive) continue;

                var mods = u.Modifiers;
                for (int m = 0; m < mods.Count; m++)
                {
                    var mod = mods[m];
                    if (mod is RohanSafetyLockModifier lockMod
                        && lockMod.Remaining > 0f
                        && (lockMod.ProtectedUnitId == rohan.Id || lockMod.Caster == rohan))
                    {
                        var lfx = EnsureSafetyLockVfx();
                        var targetTr = owner.Drawn(u.Id, out bool targetHidden);
                        float torsoH = Loadouts.HeadHeight(u.Loadout) * WorldScale.MetersPerUnit * 0.62f;
                        float targetDt = baseDt * Mathf.Max(0f, u.TimeScale);
                        lfx.SyncLock(u.Id, targetTr, torsoH, targetHidden, targetDt, cam);
                    }
                    else if (mod is RohanInspirationModifier inspMod
                        && inspMod.Remaining > 0f
                        && inspMod.Caster == rohan)
                    {
                        var insp = EnsureInspirationVfx();
                        var targetTr = owner.Drawn(u.Id, out bool targetHidden);
                        float headH = Loadouts.HeadHeight(u.Loadout) * WorldScale.MetersPerUnit;
                        float targetDt = baseDt * Mathf.Max(0f, u.TimeScale);
                        insp.SyncAura(u.Id, targetTr, headH, targetHidden, targetDt, cam);
                    }
                    else if (mod is RohanArtBookModifier artBook
                        && artBook.Remaining > 0f
                        && artBook.Caster == rohan)
                    {
                        seenArtFaceBooks.Add(u.Id);
                        var targetTr = owner.Drawn(u.Id, out bool targetHidden);
                        Vector3 vFwd = ResolveForward(u, targetTr);
                        var pfx = EnsurePageVfx();
                        if (activeArtFaceBooks.TryGetValue(u.Id, out int fbId)
                            && pfx.SyncFaceBookTracking(fbId, vFwd, artBook.Remaining, targetHidden))
                        {
                            // Live face-book synced smoothly to victim's facing and remaining debuff duration.
                        }
                        else if (!targetHidden && targetTr != null)
                        {
                            activeArtFaceBooks[u.Id] = pfx.SpawnFaceBookOpen(
                                targetTr, vFwd, duration: Mathf.Max(0.35f, artBook.Remaining), spawnSketchFlash: false);
                        }

                        if (activeArtOverheadPages.TryGetValue(u.Id, out int ovId)
                            && pfx.SyncOverheadPageTracking(ovId, artBook.Remaining, targetHidden))
                        {
                            // Live overhead manga page synced smoothly to remaining silence duration.
                        }
                        else if (!targetHidden && targetTr != null)
                        {
                            activeArtOverheadPages[u.Id] = pfx.SpawnOverheadPage(
                                targetTr, optionalRuleIcon: null, duration: Mathf.Max(0.50f, artBook.Remaining));
                        }
                    }
                }
            }

            if (activeArtFaceBooks.Count > 0)
            {
                dropArtFaceBooks.Clear();
                foreach (var kv in activeArtFaceBooks)
                    if (!seenArtFaceBooks.Contains(kv.Key)) dropArtFaceBooks.Add(kv.Key);
                for (int i = 0; i < dropArtFaceBooks.Count; i++)
                {
                    int uid = dropArtFaceBooks[i];
                    if (activeArtFaceBooks.TryGetValue(uid, out int fbId))
                        pageVfx?.CancelFaceBook(fbId);
                    activeArtFaceBooks.Remove(uid);
                }
            }
            if (activeArtOverheadPages.Count > 0)
            {
                dropArtFaceBooks.Clear();
                foreach (var kv in activeArtOverheadPages)
                    if (!seenArtFaceBooks.Contains(kv.Key)) dropArtFaceBooks.Add(kv.Key);
                for (int i = 0; i < dropArtFaceBooks.Count; i++)
                {
                    int uid = dropArtFaceBooks[i];
                    if (activeArtOverheadPages.TryGetValue(uid, out int ovId))
                        pageVfx?.CancelOverheadPage(ovId);
                    activeArtOverheadPages.Remove(uid);
                }
            }

            safetyLockVfx?.EndSync();
            inspirationVfx?.EndAuraSync();
        }

        void EnsureVfxRoot()
        {
            if (vfxRoot != null) return;
            vfxRoot = new GameObject("RohanPageVfxRoot");
        }

        RohanPageVfx EnsurePageVfx()
        {
            if (pageVfx != null) return pageVfx;
            EnsureVfxRoot();
            EnsureTexturesLoaded();
            pageVfx = new RohanPageVfx(vfxRoot.transform, cachedPage1, cachedPage2,
                cachedHdrSketch, cachedTrail, cachedParticle);
            return pageVfx;
        }

        RohanSafetyLockVfx EnsureSafetyLockVfx()
        {
            if (safetyLockVfx != null) return safetyLockVfx;
            EnsureVfxRoot();
            EnsureTexturesLoaded();
            safetyLockVfx = new RohanSafetyLockVfx(vfxRoot.transform, cachedTrail, cachedParticle);
            return safetyLockVfx;
        }

        RohanInspirationVfx EnsureInspirationVfx()
        {
            if (inspirationVfx != null) return inspirationVfx;
            EnsureVfxRoot();
            EnsureTexturesLoaded();
            inspirationVfx = new RohanInspirationVfx(vfxRoot.transform, cachedTrail, cachedAura, cachedParticle, cachedHdrSketch, cachedPage1);
            return inspirationVfx;
        }

        RohanArtVfx EnsureArtVfx()
        {
            if (artVfx != null) return artVfx;
            EnsureVfxRoot();
            EnsureTexturesLoaded();
            artVfx = new RohanArtVfx(vfxRoot.transform, cachedPage2, cachedHdrSketch, cachedAura, cachedParticle);
            return artVfx;
        }

        RohanReviveVfx EnsureReviveVfx()
        {
            if (reviveVfx != null) return reviveVfx;
            EnsureVfxRoot();
            EnsureTexturesLoaded();
            reviveVfx = new RohanReviveVfx(vfxRoot.transform, cachedAura, cachedParticle, cachedJojoSymbols);
            return reviveVfx;
        }

        void ClearAllVfx()
        {
            pageVfx?.Clear();
            safetyLockVfx?.Clear();
            inspirationVfx?.Clear();
            artVfx?.Clear();
            reviveVfx?.Clear();
            activeArtFaceBooks.Clear();
            activeArtOverheadPages.Clear();
            seenArtFaceBooks.Clear();
            dropArtFaceBooks.Clear();
        }

        void DisposeAllVfx()
        {
            pageVfx?.Dispose();
            pageVfx = null;

            safetyLockVfx?.Dispose();
            safetyLockVfx = null;

            inspirationVfx?.Dispose();
            inspirationVfx = null;

            artVfx?.Dispose();
            artVfx = null;

            storyVfx?.Dispose();
            storyVfx = null;

            reviveVfx?.Dispose();
            reviveVfx = null;

            activeArtFaceBooks.Clear();
            activeArtOverheadPages.Clear();
            seenArtFaceBooks.Clear();
            dropArtFaceBooks.Clear();

            if (vfxRoot != null)
            {
                Object.Destroy(vfxRoot);
                vfxRoot = null;
            }
        }

        static Texture2D LoadVfxTex(string texResourcePath, string refMatResourcePath)
        {
            var tex = Resources.Load<Texture2D>(texResourcePath);
            if (tex != null) return tex;
            var refMat = Resources.Load<Material>(refMatResourcePath);
            if (refMat != null && refMat.HasProperty("_MainTex"))
                return refMat.GetTexture("_MainTex") as Texture2D;
            return null;
        }

        static void EnsureTexturesLoaded()
        {
            if (texturesLoaded) return;
            texturesLoaded = true;

            cachedPage1 = LoadVfxTex("Vfx/RohanPage1", "Vfx/RohanMangaPageRef");

            cachedPage2 = LoadVfxTex("Vfx/RohanPage2", "Vfx/RohanPage2Ref");

            cachedHdrSketch = LoadVfxTex("Vfx/RohanHdrSketch", "Vfx/RohanSketchAuraRef");

            cachedAura = LoadVfxTex("Vfx/RohanAura", "Vfx/RohanAuraRef");
            cachedTrail = LoadVfxTex("Vfx/RohanTrail", "Vfx/RohanTrailRef");
            cachedParticle = LoadVfxTex("Vfx/RohanParticle", "Vfx/RohanParticleRef");
            cachedCutInSheet = Resources.Load<Texture2D>("Hud/rohan_daga_kotowaru_cutin");
            cachedJojoSymbols = Resources.Load<Texture2D>("Vfx/RohanJojoSymbols");

#if UNITY_EDITOR
            if (cachedPage1 == null)
                cachedPage1 = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Heroes/rohan/vfx/t_4rhn01_page1.png");
            if (cachedPage2 == null)
                cachedPage2 = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Heroes/rohan/vfx/t_4rhn01_page2.png");
            if (cachedHdrSketch == null)
                cachedHdrSketch = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Heroes/rohan/vfx/4rhn01_eff_2d_hdr01.png");
            if (cachedAura == null)
                cachedAura = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Heroes/rohan/vfx/4rhn01_eff_aura01.png");
            if (cachedTrail == null)
                cachedTrail = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Heroes/rohan/vfx/4rhn01_eff_trail00.png");
            if (cachedParticle == null)
                cachedParticle = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Heroes/rohan/vfx/4rhn01_eff_particle00.png");
            if (cachedCutInSheet == null)
                cachedCutInSheet = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Fbt/View/Resources/Hud/rohan_daga_kotowaru_cutin.png");
            if (cachedJojoSymbols == null)
                cachedJojoSymbols = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Fbt/View/Resources/Vfx/RohanJojoSymbols.png");
#endif

            if (cachedPage2 == null) cachedPage2 = cachedPage1;
            if (cachedAura == null) cachedAura = cachedHdrSketch;
        }

        static Vector3 ResolveForward(Unit unit, Transform fallbackTransform)
        {
            if (unit != null)
            {
                var f = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                if (f.sqrMagnitude > 1e-4f) return f.normalized;
            }
            if (fallbackTransform != null)
            {
                var f = new Vector3(fallbackTransform.forward.x, 0f, fallbackTransform.forward.z);
                if (f.sqrMagnitude > 1e-4f) return f.normalized;
            }
            return Vector3.forward;
        }

        static Texture2D ResolveVictimSlotIcon(Unit victim, int hudSlot)
        {
            if (victim == null || hudSlot < 0) return null;
            var slots = Loadouts.Slots(victim.Loadout);
            if (slots == null || hudSlot >= slots.Count) return null;
            int abilityIndex = slots[hudSlot];
            if (abilityIndex < 0 || abilityIndex >= victim.Abilities.Count) return null;
            return AbilityVisual.For(victim.Abilities[abilityIndex], victim)?.IconTexture;
        }

        internal static string ResolveAnimClip(Animation anim, string clip)
        {
            if (anim == null || string.IsNullOrEmpty(clip)) return null;
            return anim[clip] != null ? clip : null;
        }
    }

    /// <summary>
    /// Heaven's Door (Kishibe Rohan's Stand) standalone loadout presentation: drives Stand action animations,
    /// forward-diving rush lean, collision slam lunge, basic attack cycle, snap turning, and hovering bob.
    /// </summary>
    internal sealed class RohanStandLoadoutView : UnitViews.IUnitLoadoutView
    {
        RohanStandAction lastAction;
        long lastSeenAttackTick = -1;
        float hoverPhase;
        float currentPitchDeg;
        float slamLungeOffset;
        float grabLiftOffset;
        int attackCycle;

        public void MarkSeen(Simulation drawnWorld, Unit unit, UnitViews.Entry e, bool resetActive)
        {
            if (resetActive)
            {
                lastAction = RohanStandAction.Idle;
                lastSeenAttackTick = e != null ? e.SeenAttackTick : -1;
                hoverPhase = 0f;
                currentPitchDeg = 0f;
                slamLungeOffset = 0f;
                grabLiftOffset = 0f;
                attackCycle = 0;
            }
        }

        public void Cleanup(UnitViews owner, UnitViews.Entry e, int entryIndex, bool dropTimed)
        {
            lastAction = RohanStandAction.Idle;
            lastSeenAttackTick = -1;
            hoverPhase = 0f;
            currentPitchDeg = 0f;
            slamLungeOffset = 0f;
            grabLiftOffset = 0f;
            attackCycle = 0;
        }

        public bool SnapsTurn(Unit unit) => true;

        public bool TryResolveBasicAttackAnim(Unit unit, Animation anim, bool toggle, out string clip, out float rate, out float duration)
        {
            int step = attackCycle % 3;
            attackCycle = (attackCycle + 1) % 3;
            string want = step == 0 ? "attack_1" : (step == 1 ? "attack_2" : "attack_3");
            float impactAt = (step == 0 ? 6f : step == 1 ? 16f : 9f) / 30f;
            clip = RohanLoadoutView.ResolveAnimClip(anim, want) ?? RohanLoadoutView.ResolveAnimClip(anim, "attack_1");
            if (clip == null)
            {
                rate = 1f;
                duration = 0.65f;
                return false;
            }
            float clipLen = anim[clip] != null ? anim[clip].length : 0.80f;
            rate = impactAt / Simulation.HeroAttackPoint;
            duration = Mathf.Clamp(clipLen / rate, 0.45f, 1.15f);
            return true;
        }

        public void OnLateUpdate(UnitViews owner, UnitViews.Entry e, int entryIndex)
        {
            if (e == null || e.Transform == null || e.CurrentUnit == null || !e.CurrentUnit.IsAlive) return;
            float bob = 0.16f + 0.075f * Mathf.Sin(hoverPhase * 3.4f);
            var flatFwd = new Vector3(e.CurrentUnit.Facing.X, 0f, e.CurrentUnit.Facing.Y);
            if (flatFwd.sqrMagnitude > 1e-4f) flatFwd.Normalize();
            else flatFwd = Vector3.forward;

            e.Transform.position += Vector3.up * (bob + grabLiftOffset) + flatFwd * slamLungeOffset;
            if (Mathf.Abs(currentPitchDeg) > 0.1f)
                e.Transform.rotation = Quaternion.LookRotation(flatFwd, Vector3.up) * Quaternion.Euler(currentPitchDeg, 0f, 0f);
        }

        internal bool UpdateStand(UnitViews owner, UnitViews.Entry e, Simulation drawnWorld, Unit unit, bool hidden)
        {
            if (e == null || unit == null) return false;
            float dt = (drawnWorld != null && !drawnWorld.Paused)
                ? Mathf.Min(Time.deltaTime, 0.1f) * Mathf.Max(0f, unit.TimeScale)
                : 0f;
            hoverPhase += dt;
            if (dt > 0f)
                slamLungeOffset = Mathf.MoveTowards(slamLungeOffset, 0f, dt * 1.65f);

            if (!unit.IsAlive)
            {
                lastAction = RohanStandAction.Idle;
                lastSeenAttackTick = e.SeenAttackTick;
                currentPitchDeg = 0f;
                slamLungeOffset = 0f;
                grabLiftOffset = 0f;
                return false;
            }
            if (hidden || e.Animation == null)
            {
                lastSeenAttackTick = e.SeenAttackTick;
                var hiddenCore = RohanStandCore.Of(unit);
                lastAction = hiddenCore != null ? hiddenCore.Action : RohanStandAction.Idle;
                currentPitchDeg = 0f;
                grabLiftOffset = 0f;
                return false;
            }

            bool basicAttackStarted = e.SeenAttackTick != lastSeenAttackTick;
            lastSeenAttackTick = e.SeenAttackTick;

            if (Simulation.IsEffectivelyStunned(unit))
            {
                currentPitchDeg = 0f;
                grabLiftOffset = 0f;
                string hurt = RohanLoadoutView.ResolveAnimClip(e.Animation, "hurt");
                if (hurt != null && e.Clip != hurt)
                {
                    e.ActionBaseRate = 1.0f;
                    e.ActionRemaining = 0.45f;
                    e.PlayOutRate = -1f;
                    UnitViews.PlayFromStart(e, hurt, unit.TimeScale, unit.TimeScale);
                }
                return true;
            }

            var core = RohanStandCore.Of(unit);
            if (core == null) return false;

            var action = core.Action;
            bool actionChanged = action != lastAction;
            lastAction = action;

            float targetPitch = action == RohanStandAction.RushToTarget ? 28f
                : action == RohanStandAction.ThrowRelease ? 24f
                : action == RohanStandAction.GrabScruff ? -14f
                : action == RohanStandAction.Returning ? 16f
                : 0f;
            currentPitchDeg = dt > 0f ? Mathf.MoveTowards(currentPitchDeg, targetPitch, dt * 280f) : targetPitch;

            float targetLift = action == RohanStandAction.GrabScruff ? 0.48f : 0f;
            grabLiftOffset = dt > 0f ? Mathf.MoveTowards(grabLiftOffset, targetLift, dt * 3.4f) : targetLift;

            if (action == RohanStandAction.Idle)
            {
                if (actionChanged && !basicAttackStarted)
                    ClearStandActionClip(e);
                return false;
            }

            switch (action)
            {
                case RohanStandAction.Summon:
                    if (actionChanged)
                        PlayStandClip(e, unit, "summon", null, 1.15f, Mathf.Max(0.35f, core.ActionRemaining));
                    return core.ActionRemaining > 0f;
                case RohanStandAction.RushToTarget:
                    if (actionChanged)
                    {
                        slamLungeOffset = 0.14f;
                        PlayStandClip(e, unit, "dash", "spa_04_str", 1.50f, Mathf.Max(0.28f, core.ActionRemaining));
                    }
                    return core.ActionRemaining > 0f;
                case RohanStandAction.GrabScruff:
                    if (actionChanged)
                    {
                        slamLungeOffset = 0.08f;
                        PlayStandClip(e, unit, "spa_04_str", "attack_2", 1.35f, Mathf.Max(0.24f, core.ActionRemaining));
                    }
                    return core.ActionRemaining > 0f;
                case RohanStandAction.ThrowRelease:
                    if (actionChanged)
                    {
                        slamLungeOffset = 0.36f;
                        PlayStandClip(e, unit, "spa_04_hit", "attack_3", 1.55f, Mathf.Max(0.28f, core.ActionRemaining));
                    }
                    return core.ActionRemaining > 0f;
                case RohanStandAction.RipPage:
                    if (actionChanged)
                    {
                        slamLungeOffset = 0.22f;
                        PlayStandClip(e, unit, "attack_1", "attack_2", 1.55f, Mathf.Max(0.28f, core.ActionRemaining));
                    }
                    return core.ActionRemaining > 0f;
                case RohanStandAction.OpenBook:
                    if (actionChanged)
                    {
                        slamLungeOffset = 0.30f;
                        PlayStandClip(e, unit, "spa_05_01", "spa_04_hit", 1.35f, Mathf.Max(0.50f, core.ActionRemaining));
                    }
                    return core.ActionRemaining > 0f;
                case RohanStandAction.Returning:
                {
                    string dashClip = RohanLoadoutView.ResolveAnimClip(e.Animation, "dash");
                    if (dashClip != null && e.Clip != dashClip)
                    {
                        e.ActionBaseRate = 1.35f;
                        e.ActionRemaining = 0.25f;
                        e.PlayOutRate = -1f;
                        UnitViews.PlayFromStart(e, dashClip, 1.35f * unit.TimeScale, unit.TimeScale);
                    }
                    return true;
                }
                default:
                    return false;
            }
        }

        static void PlayStandClip(UnitViews.Entry e, Unit unit, string clipName, string fallbackClip, float rate, float dur)
        {
            string clip = RohanLoadoutView.ResolveAnimClip(e.Animation, clipName)
                ?? RohanLoadoutView.ResolveAnimClip(e.Animation, fallbackClip);
            if (clip == null) return;
            e.ActionBaseRate = rate;
            e.ActionRemaining = dur;
            e.PlayOutRate = -1f;
            UnitViews.PlayFromStart(e, clip, rate * unit.TimeScale, unit.TimeScale);
        }

        static void ClearStandActionClip(UnitViews.Entry e)
        {
            e.ActionRemaining = 0f;
            e.PlayOutRate = -1f;
            e.ActionIgnoresStun = false;
            e.ActionIgnoresInterrupt = false;
        }
    }
}
