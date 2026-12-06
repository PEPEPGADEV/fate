using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class IkkiLoadoutView : IUnitLoadoutView
        {
            public VfxPlayer.Effect PassiveRing, PassiveProc;
            public float PassiveProcRemaining, PassiveRingRadius;
            public long SeenPassiveProc = -1;

            public int SeenTStrikeCastId, SeenTStrike, SeenTSecond, TCastVortexCastId;
            public float TGhostTimer, TGhostRate;
            public VfxPlayer.Effect TCastVortex;

            public Transform Sword, SwordTip, LeftHand, RightHand;
            public VfxPlayer.Effect BoostDashSword, IkkiFCastHand, IkkiBoostLeftHand, IkkiBoostRightHand;
            public VfxPlayer.BladeRibbon IkkiSwordRibbon;
            public bool RibbonUnitAlive;
            public float RibbonBaseClock = 1f, RibbonGlobalClock = 1f;
            public BoostDashStage RibbonFFStage;
            public float IkkiAfterimageAccum;
            public Vector3 IkkiAfterimageLastPos;
            public bool IkkiAfterimageHasPos;
            public BoostDashStage FFStage;
            public int SeenFFSequence, SeenFFStrike;
            public readonly HashSet<int> HeardFFVictims = new HashSet<int>();

            public VfxPlayer.Effect IkkiComboRings, IkkiComboOverlay;
            public AudioSource IkkiComboCastAudio;
            public int SeenIkkiComboCast, SeenIkkiComboActivate;
            public bool IkkiComboCasting, IkkiComboMusicStarted;
            public bool IsComboMusicActive => IkkiComboMusicStarted;

            public void OnCastStart(UnitViews owner, Entry e, Unit unit, int abilityIndex, bool hidden)
            {
                if (!hidden && unit.IsAlive && (uint)abilityIndex < (uint)unit.Abilities.Count
                    && unit.Abilities[abilityIndex] is IkkiCombo)
                    owner.PlayIkkiComboCastSound(e, this, unit);
            }

            public void OnPauseChanged(UnitViews owner, Entry e, bool paused) =>
                PauseSource(IkkiComboCastAudio, paused);

            public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
            {
                SeenPassiveProc = IkkiD.Of(unit)?.LastProcTick ?? -1;
                var t = IkkiT.Of(unit);
                e.SeenTCastId = t?.CastId ?? 0;
                SeenTStrike = t?.StrikeEvent ?? 0;
                SeenTSecond = t?.SecondHitEvent ?? 0;
                if (resetActive)
                {
                    SeenTStrikeCastId = 0;
                    e.TGhostRemaining = 0;
                    e.TStage = HeavySlashStage.None;
                }
                var ff = IkkiFF.Of(unit);
                SeenFFSequence = ff?.SequenceId ?? 0;
                SeenFFStrike = ff?.StrikeEvent ?? 0;
                if (resetActive) FFStage = BoostDashStage.None;
                var ikkiG = IkkiCombo.Of(unit);
                SeenIkkiComboCast = ikkiG?.CastEvent ?? 0;
                SeenIkkiComboActivate = ikkiG?.ActivateEvent ?? 0;
                if (resetActive)
                {
                    IkkiComboCasting = false;
                    if (IkkiComboCastAudio != null) IkkiComboCastAudio.Stop();
                }
                if (resetActive) HeardFFVictims.Clear();
                if (ff != null) HeardFFVictims.UnionWith(ff.HitTargetIds);
            }

            public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
            {
                PassiveRing?.Destroy(); PassiveRing = null;
                PassiveProc?.Destroy(); PassiveProc = null;
                IkkiFCastHand?.Destroy(); IkkiFCastHand = null;
                IkkiBoostLeftHand?.Destroy(); IkkiBoostLeftHand = null;
                IkkiBoostRightHand?.Destroy(); IkkiBoostRightHand = null;
                IkkiAfterimageAccum = 0f;
                IkkiAfterimageHasPos = false;
                TCastVortex?.Destroy(); TCastVortex = null;
                IkkiSwordRibbon?.Destroy(); IkkiSwordRibbon = null;
                BoostDashSword?.Destroy(); BoostDashSword = null;
                IkkiComboRings?.Destroy(); IkkiComboRings = null;
                IkkiComboOverlay?.Destroy(); IkkiComboOverlay = null;
                if (IkkiComboCastAudio != null)
                {
                    IkkiComboCastAudio.Stop();
                    Destroy(IkkiComboCastAudio);
                    IkkiComboCastAudio = null;
                }
                IkkiComboCasting = false;
                if (IkkiComboMusicStarted)
                {
                    if (e.ComboMusic != null) e.ComboMusic.Stop();
                    IkkiComboMusicStarted = false;
                }
            }
        }

        static IkkiLoadoutView EnsureIkki(Entry e)
        {
            if (e.LoadoutView is IkkiLoadoutView ik) return ik;
            ik = new IkkiLoadoutView();
            e.LoadoutView = ik;
            return ik;
        }

        void PlayIkkiComboCastSound(Entry e, IkkiLoadoutView ik, Unit unit)
        {
            if (e == null || e.Audio == null || !e.Audio.isActiveAndEnabled) return;
            var clip = LoadClip("YH-G", defaultIkkiFolder: true);
            if (clip == null) return;
            if (ik.IkkiComboCastAudio == null)
            {
                ik.IkkiComboCastAudio = e.VoiceAudio != null
                    ? ConfigureAudioSource(e.VoiceAudio, e.Audio.spatialBlend > 0.5f, e.Audio.minDistance, e.Audio.maxDistance)
                    : AddAudioSource(e.Transform.gameObject, e.Audio.spatialBlend > 0.5f, e.Audio.minDistance, e.Audio.maxDistance);
                ik.IkkiComboCastAudio.rolloffMode = e.Audio.rolloffMode;
                ik.IkkiComboCastAudio.spatialBlend = e.Audio.spatialBlend;
            }
            ik.IkkiComboCastAudio.Stop();
            ik.IkkiComboCastAudio.clip = clip;
            ik.IkkiComboCastAudio.volume = GameSettings.Current.SfxVolume;
            ik.IkkiComboCastAudio.pitch = ViewClock.EffectiveAudioPitch(unit.TimeScale);
            ik.IkkiComboCastAudio.Play();
            if (wasWorldPaused) ik.IkkiComboCastAudio.Pause();
        }

        void ShowIkkiCombo(Entry e, Unit unit, bool hidden, bool own, bool localMusic = false)
        {
            var g = IkkiCombo.Of(unit);
            if (g == null) return;
            var ik = EnsureIkki(e);
            if (g.CastEvent < ik.SeenIkkiComboCast) ik.SeenIkkiComboCast = g.CastEvent;
            if (g.ActivateEvent < ik.SeenIkkiComboActivate) ik.SeenIkkiComboActivate = g.ActivateEvent;

            bool casting = !hidden && unit.IsAlive && unit.Casting == g;
            if (g.CastEvent > ik.SeenIkkiComboCast)
            {
                ik.SeenIkkiComboCast = g.CastEvent;
                if (ik.IkkiComboMusicStarted)
                {
                    if (e.ComboMusic != null) e.ComboMusic.Stop();
                    ik.IkkiComboMusicStarted = false;
                }
            }

            if (casting)
            {
                SyncLoopEffect(ref ik.IkkiComboRings, true, AbilityVisual.IkkiComboRingsEffect, unit.Id,
                    e.Transform.position, e.Transform.rotation);
                if (e.Animation != null && e.Clip == "spell_channel" && e.Animation["spell_channel"] != null)
                    e.Animation["spell_channel"].speed = unit.TimeScale * g.CastAnimationRateScale(unit);
            }
            else if (ik.IkkiComboRings != null)
            {
                bool abort = g.LastCastAborted || !unit.IsAlive || hidden;
                if (abort) ik.IkkiComboRings.Destroy();
                else ik.IkkiComboRings.Stop();
                ik.IkkiComboRings = null;
            }
            ik.IkkiComboCasting = casting;

            if (ik.IkkiComboCastAudio != null)
            {
                if (!unit.IsAlive || hidden || g.LastCastAborted)
                {
                    if (ik.IkkiComboCastAudio.isPlaying || ik.IkkiComboCastAudio.time > 0f)
                        ik.IkkiComboCastAudio.Stop();
                }
                else if (ik.IkkiComboCastAudio.isPlaying)
                {
                    ik.IkkiComboCastAudio.pitch = ViewClock.EffectiveAudioPitch(unit.TimeScale);
                    ik.IkkiComboCastAudio.volume = GameSettings.Current.SfxVolume;
                }
            }

            var slow = unit.IsAlive ? IkkiComboTimeSlowModifier.Of(unit) : null;
            bool music = GameSettings.Current.MusicEnabled && slow != null && !hidden;
            if (e.ComboMusic == null && music)
                e.ComboMusic = AddAudioSource(e.Transform.gameObject, spatial: localMusic);
            if (e.ComboMusic != null) e.ComboMusic.spatialBlend = localMusic ? 1f : 0f;
            if (e.ComboMusic != null && ik.IkkiComboMusicStarted)
                e.ComboMusic.volume = GameSettings.Current.MusicVolume;

            bool activated = g.ActivateEvent > ik.SeenIkkiComboActivate;
            if (activated) ik.SeenIkkiComboActivate = g.ActivateEvent;

            if (!music)
            {
                if (ik.IkkiComboMusicStarted)
                {
                    if (e.ComboMusic != null) e.ComboMusic.Stop();
                    ik.IkkiComboMusicStarted = false;
                }
            }
            else if (!ik.IkkiComboMusicStarted || activated)
            {
                ik.IkkiComboMusicStarted = true;
                string ostKey = Random.Range(0, 2) == 0 ? "Ikki/YH-G_ost" : "Ikki/YH_G_ost2";
                var ostClip = LoadClip(ostKey);
                if (ostClip != null)
                {
                    e.ComboMusic.clip = ostClip;
                    e.ComboMusic.volume = GameSettings.Current.MusicVolume;
                    e.ComboMusic.Play();
                    if (wasWorldPaused) e.ComboMusic.Pause();
                }
            }

            bool showOverlay = own && slow != null;
            if (showOverlay)
            {
                if (activated && ik.IkkiComboOverlay != null)
                {
                    ik.IkkiComboOverlay.Destroy();
                    ik.IkkiComboOverlay = null;
                }
                if (ik.IkkiComboOverlay == null || !ik.IkkiComboOverlay.IsAlive)
                {
                    ik.IkkiComboOverlay = VfxPlayer.Play(AbilityVisual.IkkiComboRedOverlayEffect, Vector3.zero, Quaternion.identity);
                    if (ik.IkkiComboOverlay != null)
                    {
                        ik.IkkiComboOverlay.BindClock(unit.Id);
                        VfxPlayer.SetControlPointValue(ik.IkkiComboOverlay, 1, Vector3.zero);
                        VfxPlayer.SetControlPointValue(ik.IkkiComboOverlay, 2, new Vector3(Mathf.Max(slow.Remaining, 0.1f), 0f, 0f));
                    }
                }
            }
            else if (ik.IkkiComboOverlay != null)
            {
                ik.IkkiComboOverlay.Stop();
                ik.IkkiComboOverlay = null;
            }
        }

        const float IkkiBodyWc3Scale = 1.25f / VfxPlayer.Wc3UnitScale;
        internal const float Wc3ChestEffectScale = 1.60f;

        struct PendingIkkiFFHit { public int VictimId, CasterId; public float Remaining; }
        readonly List<PendingIkkiFFHit> pendingFFHits = new List<PendingIkkiFFHit>(4);

        static void WrapIkkiHandAttachments(IkkiLoadoutView ik)
        {
            if (ik.RightHand != null) ik.RightHand = CreateIkkiHandAttachment(ik.RightHand, "attach_ikki_hand_r");
            if (ik.LeftHand != null) ik.LeftHand = CreateIkkiHandAttachment(ik.LeftHand, "attach_ikki_hand_l");
        }

        static Transform CreateIkkiHandAttachment(Transform bone, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(bone, false);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            return go.transform;
        }

        void ShowBoostDash(Entry e, Unit unit, bool hidden, bool own)
        {
            var ff = IkkiFF.Of(unit);
            if (ff == null) return;
            var ik = EnsureIkki(e);
            var stage = ff.Stage;
            const string clip = "spell_channel_two";
            if (ff.SequenceId == 0 || stage == BoostDashStage.None)
            {
                if (ff.SequenceId < ik.SeenFFSequence) { ik.SeenFFSequence = ff.SequenceId; ik.HeardFFVictims.Clear(); }
                if (ff.StrikeEvent < ik.SeenFFStrike) ik.SeenFFStrike = ff.StrikeEvent;
            }
            bool started = ff.SequenceId > ik.SeenFFSequence;
            if (started)
            {
                ik.SeenFFSequence = ff.SequenceId;
                ik.HeardFFVictims.Clear();
                if (!hidden)
                {
                    PlaySound(e, "YH-F2");
                    var startDir = new Vector3(ff.Direction.X, 0f, ff.Direction.Y);
                    var startRot = startDir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(startDir) : e.Transform.rotation;
                    var startPos = e.Transform.position;
                    startPos.y = WorldScale.GroundY(startPos.x, startPos.z);
                    var startBurst = SpawnTimed(AbilityVisual.IkkiFBurstBbbEffect, unit, -1, null, 1.0f, startPos, startRot);
                    if (startBurst != null) startBurst.Scale = 1.35f;
                }
            }
            float dashScale = (unit.Dash?.Clock.Scale ?? 1f) * (unit.Dash != null ? unit.DashSpeedMultiplier : 1f);
            if (stage != BoostDashStage.None && unit.IsAlive)
            {
                float rate = (stage == BoostDashStage.Windup ? IkkiFF.WindupAnimationRate
                    : stage == BoostDashStage.Strike ? IkkiFF.StrikeAnimationRate : 0f) * unit.TimeScale * dashScale;
                if (started || e.Clip != clip) PlayFromStart(e, clip, rate, unit.TimeScale);
                if (e.Animation != null && e.Animation[clip] != null)
                    e.Animation[clip].speed = rate;
                e.ActionRemaining = float.PositiveInfinity;
                e.PlayOutRate = -1f;
            }
            else if (ik.FFStage != BoostDashStage.None && e.Clip == clip) e.ActionRemaining = 0f;
            bool sword = !hidden && (stage == BoostDashStage.Windup || stage == BoostDashStage.Strike);
            if (sword && ik.BoostDashSword == null)
            {
                bool isBone = ik.SwordTip != null;
                var at = isBone ? ik.SwordTip : e.Transform;
                ik.BoostDashSword = VfxPlayer.Play(AbilityVisual.IkkiFFSwordEffect, at.position, at.rotation, boneAttachment: isBone);
                if (ik.BoostDashSword != null)
                {
                    ik.BoostDashSword.BindClock(unit.Id, dashScale);
                    ik.BoostDashSword.Attachment = at;
                    ik.BoostDashSword.AttachmentIsBone = isBone;
                }
            }
            if (ik.BoostDashSword != null)
            {
                if (!sword || !unit.IsAlive) { ik.BoostDashSword.Destroy(); ik.BoostDashSword = null; }
                else
                {
                    ik.BoostDashSword.ClockMultiplier = dashScale;
                    ik.BoostDashSword.SetControlPoint(1, e.Transform.position, e.Transform.rotation);
                }
            }
            if (ff.StrikeEvent > ik.SeenFFStrike)
            {
                ik.SeenFFStrike = ff.StrikeEvent;
                if (own)
                    GameHud.TriggerScreenFlash(new Color(1f, 1f, 1f, 0.95f), new Color(0f, 0f, 0f, 0f), 1.0f);
                var endSim = ff.StrikeOrigin + ff.Direction * ff.Distance;
                var midSim = (ff.StrikeOrigin + endSim) * 0.5f;
                bool originVis = own || IsPointVisible(ff.StrikeOrigin);
                if (originVis || !hidden || IsPointVisible(midSim) || IsPointVisible(endSim))
                {
                    var from = WorldScale.ToWorld(ff.StrikeOrigin);
                    var to = WorldScale.ToWorld(endSim);
                    var mid = (from + to) * 0.5f;
                    mid.y = Mathf.Max(mid.y, WorldScale.GroundY(mid.x, mid.z));
                    if (!hidden) PlaySound(e, "YH-R-Q");
                    else PlayPositionalSound("YH-R-Q", mid, unit.TimeScale, unit.Id);
                    var flatDir = new Vector3(ff.Direction.X, 0f, ff.Direction.Y);
                    var flatRot = flatDir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(flatDir.normalized) : e.Transform.rotation;
                    var span = to - from;
                    var rotation = span.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(span) : flatRot;
                    float wc3Meters = VfxPlayer.Wc3UnitScale * WorldScale.MetersPerUnit;
                    if (originVis)
                    {
                        var wavePos = from - (flatRot * Vector3.forward) * (200f * wc3Meters);
                        wavePos.y = WorldScale.GroundY(wavePos.x, wavePos.z);
                        var wave = SpawnTimed(AbilityVisual.IkkiFFLaunchWaveEffect, unit, -1, null, 1.5f, wavePos, flatRot);
                        if (wave != null) { wave.Scale = 1.45f; timedEffects[timedEffects.Count - 1].BoostDash = ff; }
                        var launchBurst = SpawnTimed(AbilityVisual.IkkiFBurstBbbEffect, unit, -1, null, 1.0f, from, flatRot);
                        if (launchBurst != null) { launchBurst.Scale = 1.35f; timedEffects[timedEffects.Count - 1].BoostDash = ff; }
                    }
                    var flash = SpawnTimed(AbilityVisual.IkkiFFBeamFlashEffect, unit, -1, null, 1f,
                        mid + Vector3.up * (155f * wc3Meters), rotation);
                    if (flash != null) { flash.Scale = 0.75f; timedEffects[timedEffects.Count - 1].BoostDash = ff; }
                    var core = SpawnTimed(AbilityVisual.IkkiFFBeamCoreEffect, unit, -1, null, 1f,
                        mid + Vector3.up * (125f * wc3Meters), rotation);
                    if (core != null) { core.Scale = 3.25f; timedEffects[timedEffects.Count - 1].BoostDash = ff; }
                }
            }
            if (ff.SequenceId == ik.SeenFFSequence)
            {
                var hitIds = ff.HitTargetIds;
                for (int i = 0; i < hitIds.Count; i++)
                {
                    int id = hitIds[i];
                    if (ik.HeardFFVictims.Add(id))
                    {
                        PlayImpact(id);
                        SpawnIkkiFFHit(unit, id, ff.Direction);
                    }
                }
            }
            ik.FFStage = stage;
        }

        void SpawnIkkiFFHit(Unit caster, int victimId, System.Numerics.Vector2 dashDir)
        {
            if ((uint)victimId >= (uint)entries.Count) return;
            var victim = entries[victimId];
            if (victim.HiddenByFog || !victim.Transform.gameObject.activeSelf) return;
            SpawnWc3ChestEffect(AbilityVisual.IkkiFFHitSlashEffect, caster, victimId, victim, 1.2f);

            float wc3Meters = VfxPlayer.Wc3UnitScale * WorldScale.MetersPerUnit;
            var dir = new Vector3(dashDir.X, 0f, dashDir.Y);
            var hitRot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : victim.Transform.rotation;
            var ground = new Vector3(victim.Transform.position.x,
                WorldScale.GroundY(victim.Transform.position.x, victim.Transform.position.z),
                victim.Transform.position.z);
            var blood = SpawnTimed(AbilityVisual.IkkiFFHitBloodEffect, caster, -1, null, 4.0f,
                ground + Vector3.up * (150f * wc3Meters), hitRot);
            if (blood != null) { blood.Scale = 2f; blood.SetSequence(0); }

            pendingFFHits.Add(new PendingIkkiFFHit { VictimId = victimId, CasterId = caster.Id, Remaining = 0.24f });
        }

        void StepPendingIkkiFFHits()
        {
            if (frameDt <= 0f) return;
            for (int i = pendingFFHits.Count - 1; i >= 0; i--)
            {
                var h = pendingFFHits[i];
                if ((uint)h.VictimId >= (uint)entries.Count) { pendingFFHits.RemoveAt(i); continue; }
                h.Remaining -= frameDt * ResolveUnitClock(h.VictimId);
                if (h.Remaining > 0f) { pendingFFHits[i] = h; continue; }
                pendingFFHits.RemoveAt(i);
                var victim = entries[h.VictimId];
                if (victim.HiddenByFog || !victim.Transform.gameObject.activeSelf) continue;
                var owner = ResolveDrawnUnit(h.CasterId) ?? ResolveDrawnUnit(h.VictimId);
                SpawnWc3ChestEffect(AbilityVisual.IkkiFFHitBurstEffect, owner, h.VictimId, victim, 2.0f);
            }
        }

        VfxPlayer.Effect SpawnWc3ChestEffect(string effectPath, Unit caster, int victimId, Entry victim, float duration, float scale = Wc3ChestEffectScale)
        {
            var chestPos = HitPos(victim);
            var fx = SpawnTimed(effectPath, caster, victimId, victim.HitLocation, duration,
                chestPos, victim.Transform.rotation, positionOnly: true);
            if (fx != null) fx.Scale = scale;
            return fx;
        }

        void ShowHeavySlash(Entry e, int entryIndex, Unit unit, bool hidden, bool own)
        {
            var t = IkkiT.Of(unit);
            if (t == null) return;
            var ik = EnsureIkki(e);
            var stage = t.Stage;
            if (stage == HeavySlashStage.Tail && (unit.MoveTarget != null || unit.Dash != null || (unit.Casting != null && unit.Casting != t)))
                stage = HeavySlashStage.None;
            string clip = stage == HeavySlashStage.Preparing ? "spell_channel_one"
                : stage == HeavySlashStage.Windup ? "new_3"
                : stage >= HeavySlashStage.Swing ? "spell_channel_three" : null;
            if (clip != null && unit.IsAlive)
            {
                float rate = (stage == HeavySlashStage.Preparing ? 0.75f * t.CastAnimationRateScale(unit) : 1.5f) * unit.TimeScale;
                if (e.Clip != clip) PlayFromStart(e, clip, rate, unit.TimeScale);
                if (e.Animation != null && e.Animation[clip] != null) e.Animation[clip].speed = rate;
                e.ActionRemaining = float.PositiveInfinity;
            }
            else if (e.TStage != HeavySlashStage.None
                && (e.Clip == "spell_channel_one" || e.Clip == "new_3" || e.Clip == "spell_channel_three"))
                e.ActionRemaining = 0f;
            e.TStage = stage;

            if (t.CastId < e.SeenTCastId) { e.SeenTCastId = t.CastId; ik.SeenTStrikeCastId = 0; e.TGhostRemaining = 0; }
            if (t.StrikeEvent < ik.SeenTStrike) ik.SeenTStrike = t.StrikeEvent;
            if (t.SecondHitEvent < ik.SeenTSecond) ik.SeenTSecond = t.SecondHitEvent;

            float wc3Meters = VfxPlayer.Wc3UnitScale * WorldScale.MetersPerUnit;
            if (t.CastId > e.SeenTCastId)
            {
                e.SeenTCastId = t.CastId;
                if (!hidden && unit.IsAlive)
                {
                    var pos = e.Transform.position;
                    var rot = e.Transform.rotation;
                    var ring = SpawnTimed(AbilityVisual.IkkiTCastRingEffect, unit, -1, null, 0.50f,
                        pos + Vector3.up * (10f * wc3Meters), rot);
                    if (ring != null) ring.Scale = 2.50f;
                    var vortex = SpawnTimed(AbilityVisual.IkkiTCastVortexEffect, unit, -1, null, Mathf.Max(2.00f, t.CastTimeFor(unit) + 0.8f), pos, rot);
                    if (vortex != null) vortex.Scale = 1.45f;
                    ik.TCastVortex = vortex;
                    ik.TCastVortexCastId = t.CastId;
                    e.TGhostRemaining = 5;
                    ik.TGhostTimer = 0.16f;
                    ik.TGhostRate = 0.75f * t.CastAnimationRateScale(unit);
                }
            }

            if (t.StrikeEvent > ik.SeenTStrike)
            {
                ik.SeenTStrike = t.StrikeEvent;
                ik.SeenTStrikeCastId = t.CastId;
                if (own)
                {
                    GameHud.TriggerScreenFlash(new Color(1f, 1f, 1f, 0.95f), new Color(0f, 0f, 0f, 0f), 0.10f);
                    FollowCamera.Shake(20f, 0.50f);
                }
                if (!hidden)
                {
                    PlaySound(e, "ikki_T");
                    var pos = WorldScale.ToWorld(unit.Position);
                    var facing = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                    var fwd = facing.sqrMagnitude > 1e-6f ? facing.normalized : e.Transform.forward;
                    fwd.y = 0f;
                    fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : Vector3.forward;
                    var rot = Quaternion.LookRotation(fwd);
                    var burst = SpawnTimed(AbilityVisual.IkkiTStrikeBurstEffect, unit, -1, null, 1.1f, pos, rot);
                    if (burst != null) burst.Scale = 1.45f;

                    var slashPos = pos + fwd * (95f * wc3Meters);
                    slashPos.y = WorldScale.GroundY(slashPos.x, slashPos.z) + 140f * wc3Meters;
                    var slash = SpawnTimed(AbilityVisual.IkkiTStrikeSlashEffect, unit, -1, null, 1.0f,
                        slashPos, rot * Quaternion.Euler(-5f, 0f, 0f));
                    if (slash != null) { slash.Scale = 8.50f; slash.SetSequence(0); }

                    ShowHeavySlashHits(unit, t.FirstHitIds, firstHit: true);
                }
            }

            if (t.SecondHitEvent > ik.SeenTSecond)
            {
                ik.SeenTSecond = t.SecondHitEvent;
                if (!hidden)
                {
                    PlaySound(e, "YY-R2TR");
                    var secondIds = t.SecondHitIds;
                    for (int i = 0; i < secondIds.Count; i++) PlayImpact(secondIds[i]);
                    ShowHeavySlashHits(unit, t.SecondHitIds, firstHit: false);
                }
            }

            if (ik.TCastVortex != null)
            {
                if (!ik.TCastVortex.IsAlive) ik.TCastVortex = null;
                else if (hidden || !unit.IsAlive) { ik.TCastVortex.Destroy(); ik.TCastVortex = null; }
                else if (stage == HeavySlashStage.None && ik.SeenTStrikeCastId != ik.TCastVortexCastId)
                {
                    ik.TCastVortex.Stop();
                    ik.TCastVortex = null;
                }
            }

            if (e.TGhostRemaining > 0)
            {
                if (hidden || !unit.IsAlive || unit.IsStunned || stage != HeavySlashStage.Preparing)
                    e.TGhostRemaining = 0;
                else if (frameDt > 0f)
                {
                    float dt = frameDt * unit.TimeScale;
                    ik.TGhostTimer -= dt;
                    ik.TGhostRate += 1.5f * dt;
                    while (ik.TGhostTimer <= 0f && e.TGhostRemaining > 0)
                    {
                        ik.TGhostTimer += 0.16f;
                        e.TGhostRemaining--;
                        SpawnIkkiAfterimage(e.ModelPrefab != null ? e.ModelPrefab : unitModel,
                            e.Transform.position, e.Transform.rotation, "spell_channel_one", 0f, entryIndex, unit.TimeScale,
                            animRate: ik.TGhostRate, freezeDuration: float.PositiveInfinity,
                            startAlpha: 0.55f, fadeDelay: 0.60f, fadeDuration: 0.34f);
                    }
                }
            }
        }

        void ShowHeavySlashHits(Unit caster, IReadOnlyList<int> ids, bool firstHit)
        {
            for (int i = 0; i < ids.Count; i++)
            {
                int id = ids[i];
                if ((uint)id >= (uint)entries.Count) continue;
                var victim = entries[id];
                if (victim.HiddenByFog || !victim.Transform.gameObject.activeSelf) continue;
                SpawnWc3ChestEffect(firstHit ? AbilityVisual.IkkiTFirstHitBloodEffect : AbilityVisual.IkkiFFHitBurstEffect,
                    caster, id, victim, firstHit ? 4.5f : 2.0f);
                SpawnWc3ChestEffect(AbilityVisual.IkkiFFHitSlashEffect, caster, id, victim, 1.2f);
            }
        }

        void ShowPassive(Entry e, Unit unit, bool usePredicted, bool hidden, bool hideRing = false)
        {
            var passive = IkkiD.Of(unit);
            if (passive == null)
            {
                if (e.LoadoutView is IkkiLoadoutView prevIk)
                {
                    prevIk.PassiveRing?.Destroy(); prevIk.PassiveRing = null;
                    prevIk.PassiveProc?.Destroy(); prevIk.PassiveProc = null;
                }
                return;
            }
            var ik = EnsureIkki(e);
            if (hidden)
            {
                ik.PassiveRing?.Destroy(); ik.PassiveRing = null;
                ik.PassiveProc?.Destroy(); ik.PassiveProc = null;
                ik.SeenPassiveProc = passive.LastProcTick;
                return;
            }
            float ringRadius = passive.EffectiveRadius(unit);
            if (ik.PassiveRing != null && (hideRing || Mathf.Abs(ik.PassiveRingRadius - ringRadius) > 0.5f)) { ik.PassiveRing.Destroy(); ik.PassiveRing = null; }
            if (!hideRing && SyncLoopEffect(ref ik.PassiveRing, true, AbilityVisual.IkkiDRingEffect, unit.Id, e.Transform.position, e.Transform.rotation))
            {
                ik.PassiveRing.DisableDepthTest = true;
                VfxPlayer.SetControlPointValue(ik.PassiveRing, 1, new Vector3(ringRadius, 0f, 0f));
                ik.PassiveRingRadius = ringRadius;
            }
            if (passive.LastProcTick < ik.SeenPassiveProc) ik.SeenPassiveProc = passive.LastProcTick;
            if (passive.LastProcTick > ik.SeenPassiveProc)
            {
                bool shifted = usePredicted && ik.SeenPassiveProc >= 0 && passive.LastProcTick - ik.SeenPassiveProc < 6;
                ik.SeenPassiveProc = passive.LastProcTick;
                if (!shifted)
                {
                    PlaySound(e, Random.Range(0, 2) == 0 ? "YH-D" : "YH-D2");
                    ik.PassiveProc?.Destroy();
                    ik.PassiveProc = VfxPlayer.Play(AbilityVisual.IkkiDProcEffect, e.Transform.position, e.Transform.rotation);
                    if (ik.PassiveProc != null)
                    {
                        ik.PassiveProc.DisableDepthTest = true;
                        ik.PassiveProc.BindClock(unit.Id);
                    }
                    ik.PassiveProcRemaining = 2f;
                }
            }
            ik.PassiveProcRemaining -= frameDt * unit.TimeScale;
            if (ik.PassiveProcRemaining <= 0f) { ik.PassiveProc?.Destroy(); ik.PassiveProc = null; }
            ik.PassiveProc?.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
        }

        void ShowIkkiFCastStart(Entry e, Unit unit)
        {
            var ik = EnsureIkki(e);
            ik.IkkiFCastHand?.Destroy();
            bool isBone = ik.RightHand != null;
            var at = isBone ? ik.RightHand : e.Transform;
            var fx = SpawnTimed(AbilityVisual.IkkiFCastHandEffect, unit, unit.Id, at, 1.8f, at.position, at.rotation, boneAttachment: isBone);
            if (fx != null)
            {
                fx.Scale = IkkiBodyWc3Scale;
                fx.Stop();
            }
            ik.IkkiFCastHand = fx;
        }

        void ShowIkkiFExecute(Entry e, Unit unit)
        {
            var ik = EnsureIkki(e);
            ik.IkkiFCastHand = null;
            ik.IkkiAfterimageHasPos = false;
            var pos = e.Transform.position;
            var bbb = SpawnTimed(AbilityVisual.IkkiFBurstBbbEffect, unit, -1, null, 1.0f, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            if (bbb != null) bbb.Scale = 1.35f;
            var white = SpawnTimed(AbilityVisual.IkkiFBurstWhiteEffect, unit, -1, null, 0.4f, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            if (white != null) white.Scale = 2.25f;
            var erupt = SpawnTimed(AbilityVisual.IkkiFBurstEruptEffect, unit, -1, null, 0.4f, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            if (erupt != null) erupt.Scale = 1.55f;
            // shortcut: WC3 TerrainDeformationRippleBJ is skipped because Fuyuki uses static baked map meshes.
        }

        static void ResetIkkiBlinkTrailState(Entry e)
        {
            if (!(e.LoadoutView is IkkiLoadoutView ik)) return;
            ik.IkkiSwordRibbon?.BreakStrip();
            ik.IkkiBoostLeftHand?.BreakRibbons();
            ik.IkkiBoostRightHand?.BreakRibbons();
            ik.IkkiAfterimageLastPos = e.Transform.position;
            ik.IkkiAfterimageHasPos = false;
        }

        void ShowIkkiBlink(Entry e, Unit unit, System.Numerics.Vector2 departureSimPos)
        {
            var from = WorldScale.ToWorld(departureSimPos);
            var facing = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
            var rot = facing.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(facing) : e.Transform.rotation;
            var bbb = SpawnTimed(AbilityVisual.IkkiFBurstBbbEffect, unit, -1, null, 1.0f, from, rot);
            if (bbb != null)
            {
                bbb.Scale = 1.18f;
                bbb.SetSequence(0);
            }
            var ring = SpawnTimed(AbilityVisual.IkkiFBlinkRingEffect, unit, -1, null, 1.0f,
                from + Vector3.up * (5f * VfxPlayer.Wc3UnitScale * WorldScale.MetersPerUnit), rot);
            if (ring != null)
            {
                ring.Scale = 1.02f;
                ring.SetSequence(0);
            }
        }

        void ShowIkkiCombatBoost(Entry e, int entryIndex, Unit unit, bool hidden)
        {
            if (!(e.LoadoutView is IkkiLoadoutView ik)) return;
            if (ik.IkkiFCastHand != null)
            {
                bool castInterrupted = hidden || !unit.IsAlive || !(unit.Casting is Core.IkkiF);
                if (castInterrupted) { ik.IkkiFCastHand.Destroy(); ik.IkkiFCastHand = null; }
                else if (!ik.IkkiFCastHand.IsAlive) ik.IkkiFCastHand = null;
            }

            bool active = !hidden && unit.IsAlive && CombatBoostModifier.Of(unit) != null;
            if (!active)
            {
                EndIkkiBoostEffect(ref ik.IkkiBoostLeftHand, unit, entryIndex, hidden);
                EndIkkiBoostEffect(ref ik.IkkiBoostRightHand, unit, entryIndex, hidden);
                ik.IkkiAfterimageAccum = 0f;
                ik.IkkiAfterimageHasPos = false;
                return;
            }

            float dashScale = (unit.Dash?.Clock.Scale ?? 1f) * (unit.Dash != null ? unit.DashSpeedMultiplier : 1f);
            EnsureIkkiHandEffect(ref ik.IkkiBoostLeftHand, ik.LeftHand, e.Transform, unit.Id, dashScale);
            EnsureIkkiHandEffect(ref ik.IkkiBoostRightHand, ik.RightHand, e.Transform, unit.Id, dashScale);

            if (!ik.IkkiAfterimageHasPos)
            {
                ik.IkkiAfterimageLastPos = e.Transform.position;
                ik.IkkiAfterimageHasPos = true;
                ik.IkkiAfterimageAccum = 0.10f;
            }
            bool canTrail = !unit.IsStunned && unit.Dash == null && !unit.IsInvisible && !e.MeshHidden
                && unit.Casting == null && unit.LockRemaining <= 0f
                && (IkkiT.Of(unit)?.Stage ?? HeavySlashStage.None) == HeavySlashStage.None;
            if (canTrail && frameDt > 0f)
            {
                ik.IkkiAfterimageAccum += frameDt * unit.TimeScale;
                if (ik.IkkiAfterimageAccum >= 0.20f)
                {
                    ik.IkkiAfterimageAccum %= 0.20f;
                    var currPos = e.Transform.position;
                    var dx = currPos.x - ik.IkkiAfterimageLastPos.x;
                    var dz = currPos.z - ik.IkkiAfterimageLastPos.z;
                    float distSq = dx * dx + dz * dz;
                    if (distSq > 0.0025f && distSq <= 2.5f && e.Clip == "walk")
                    {
                        var walkState = e.Animation != null ? e.Animation["walk"] : null;
                        float clipTime = walkState != null && walkState.length > 0f ? Mathf.Repeat(walkState.time, walkState.length) : 0f;
                        SpawnIkkiAfterimage(e.ModelPrefab != null ? e.ModelPrefab : unitModel, currPos, e.Transform.rotation, "walk", clipTime, entryIndex, unit.TimeScale);
                    }
                    ik.IkkiAfterimageLastPos = currPos;
                }
            }
            else if (!canTrail)
            {
                ik.IkkiAfterimageLastPos = e.Transform.position;
            }
        }

        static void EnsureIkkiHandEffect(ref VfxPlayer.Effect fx, Transform handBone, Transform fallback, int unitId, float dashScale)
        {
            if (fx == null || !fx.IsAlive)
            {
                bool isBone = handBone != null;
                var at = isBone ? handBone : fallback;
                fx = VfxPlayer.Play(AbilityVisual.IkkiFHandEffect, at.position, at.rotation, boneAttachment: isBone);
                if (fx != null)
                {
                    fx.BindClock(unitId, dashScale);
                    fx.Scale = IkkiBodyWc3Scale;
                    fx.Attachment = at;
                    fx.AttachmentIsBone = isBone;
                }
            }
            if (fx != null) fx.ClockMultiplier = dashScale;
        }

        void EndIkkiBoostEffect(ref VfxPlayer.Effect fx, Unit unit, int targetId, bool destroyImmediate)
        {
            if (fx == null) return;
            if (fx.IsAlive)
            {
                if (destroyImmediate || unit == null) fx.Destroy();
                else
                {
                    fx.ClockMultiplier = 1f;
                    fx.Stop();
                    timedEffects.Add(new TimedEffect
                    {
                        Effect = fx,
                        Attachment = fx.Attachment,
                        ClockUnitId = unit.Id,
                        TargetId = targetId,
                        Remaining = 3.0f,
                        DestroyImmediate = false,
                    });
                }
            }
            fx = null;
        }

        // shortcut: htyh2222.mdx stores LifeSpan=0; we use 0.25 s (matching other WC3 sword heroes' 0.30 s trails).
        void ShowIkkiSwordRibbon(Entry e, Simulation drawnWorld, Unit unit, bool hidden)
        {
            if (!(e.LoadoutView is IkkiLoadoutView ik) || ik.Sword == null || ik.SwordTip == null) return;
            if (unit.LastTeleportTick < e.SeenTeleportTick) e.SeenTeleportTick = unit.LastTeleportTick;
            if (unit.LastTeleportTick > e.SeenTeleportTick)
            {
                e.SeenTeleportTick = unit.LastTeleportTick;
                ik.IkkiSwordRibbon?.BreakStrip();
                ik.IkkiBoostLeftHand?.BreakRibbons();
                ik.IkkiBoostRightHand?.BreakRibbons();
            }
            if (hidden || e.MeshHidden)
            {
                if (ik.IkkiSwordRibbon != null)
                {
                    ik.IkkiSwordRibbon.Emitting = false;
                    ik.IkkiSwordRibbon.Clear();
                }
                ik.RibbonUnitAlive = false;
                ik.RibbonBaseClock = ik.RibbonGlobalClock = drawnWorld.GlobalTimeScale;
                ik.RibbonFFStage = BoostDashStage.None;
                return;
            }
            if (ik.IkkiSwordRibbon == null || !ik.IkkiSwordRibbon.IsAlive)
            {
                ik.IkkiSwordRibbon = VfxPlayer.CreateBladeRibbon(ik.Sword, ik.SwordTip);
                if (ik.IkkiSwordRibbon != null)
                    ik.IkkiSwordRibbon.BeforeStep = r => SyncIkkiSwordRibbonInLateUpdate(e, ik, r);
            }
            if (ik.IkkiSwordRibbon == null) return;

            ik.RibbonUnitAlive = unit.IsAlive;
            ik.RibbonGlobalClock = drawnWorld.GlobalTimeScale;
            ik.RibbonBaseClock = unit.TimeScale * (unit.Dash != null ? unit.Dash.Clock.Scale * unit.DashSpeedMultiplier : 1f);
            ik.RibbonFFStage = IkkiFF.Of(unit)?.Stage ?? BoostDashStage.None;
            SyncIkkiSwordRibbonInLateUpdate(e, ik, ik.IkkiSwordRibbon);
        }

        static void SyncIkkiSwordRibbonInLateUpdate(Entry e, IkkiLoadoutView ik, VfxPlayer.BladeRibbon ribbon)
        {
            if (!ik.RibbonUnitAlive) { ribbon.TimeScale = ik.RibbonGlobalClock; ribbon.Emitting = false; return; }

            AnimationState state = e.Animation != null && !string.IsNullOrEmpty(e.Clip) ? e.Animation[e.Clip] : null;
            float normTime = 0f;
            if (state != null && state.length > 0f)
            {
                float t = state.wrapMode == WrapMode.Loop ? Mathf.Repeat(state.time, state.length) : state.time;
                normTime = Mathf.Clamp01(t / state.length);
            }

            bool emitting = ik.RibbonFFStage != BoostDashStage.None
                ? ik.RibbonFFStage == BoostDashStage.Strike
                : ShouldEmitIkkiSwordRibbon(e.Clip, normTime) && (state == null || state.weight >= 0.45f);
            ribbon.Emitting = emitting;
            // Symmetric WC3 SetUnitTimeScale: follow clip speed while swinging (fast speeds up, slow/freeze slows/freezes);
            // once emission ends, finish tail decay at the unit's base clock so freeze poses never pin a stale trail.
            ribbon.TimeScale = emitting && state != null ? Mathf.Max(0f, state.speed) : ik.RibbonBaseClock;
        }

        internal static bool ShouldEmitIkkiSwordRibbon(string clip, float normalizedTime)
        {
            if (string.IsNullOrEmpty(clip)) return false;
            return clip switch
            {
                "attack_1" => normalizedTime >= 10f / 1210f && normalizedTime < 0.995f,
                "attack_2" or "spell_ready" or "spell_three" or "spell_four" or "spell_four_old" => normalizedTime < 0.995f,
                "spell_two" => normalizedTime < 468f / 1010f,
                "spell_channel_two" => normalizedTime >= 0.198f,
                "spell_one" or "spell_channel_three" or "new_3" => true,
                _ => false,
            };
        }
    }
}
