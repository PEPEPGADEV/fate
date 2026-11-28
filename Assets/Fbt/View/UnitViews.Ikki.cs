using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        void ShowIkkiCombo(Entry e, Unit unit, bool hidden, bool own)
        {
            var g = IkkiCombo.Of(unit);
            if (g == null) return;
            if (g.CastEvent < e.SeenIkkiComboCast) e.SeenIkkiComboCast = g.CastEvent;
            if (g.ActivateEvent < e.SeenIkkiComboActivate) e.SeenIkkiComboActivate = g.ActivateEvent;

            bool casting = !hidden && unit.IsAlive && unit.Casting == g;
            if (g.CastEvent > e.SeenIkkiComboCast)
            {
                e.SeenIkkiComboCast = g.CastEvent;
                if (e.IkkiComboMusicStarted)
                {
                    if (e.ComboMusic != null) e.ComboMusic.Stop();
                    e.IkkiComboMusicStarted = false;
                }
            }

            if (casting)
            {
                if (e.IkkiComboRings == null || !e.IkkiComboRings.IsAlive)
                    e.IkkiComboRings = VfxPlayer.Play(AbilityVisual.IkkiComboRingsEffect, e.Transform.position, e.Transform.rotation);
                if (e.IkkiComboRings != null)
                {
                    e.IkkiComboRings.TimeScale = unit.TimeScale;
                    e.IkkiComboRings.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
                }
                if (e.Animation != null && e.Clip == "spell_channel" && e.Animation["spell_channel"] != null)
                    e.Animation["spell_channel"].speed = unit.TimeScale;
            }
            else if (e.IkkiComboRings != null)
            {
                bool abort = g.LastCastAborted || !unit.IsAlive || hidden;
                if (abort)
                {
                    e.IkkiComboRings.Destroy();
                    if (e.IkkiComboCasting && e.Audio != null) e.Audio.Stop();
                }
                else e.IkkiComboRings.Stop();
                e.IkkiComboRings = null;
            }
            e.IkkiComboCasting = casting;

            var slow = unit.IsAlive ? IkkiComboTimeSlowModifier.Of(unit) : null;
            bool music = GameSettings.Current.MusicEnabled && slow != null && !hidden;
            if (e.ComboMusic == null && music)
            {
                e.ComboMusic = e.Transform.gameObject.AddComponent<AudioSource>();
                e.ComboMusic.playOnAwake = false;
                e.ComboMusic.spatialBlend = 0f;
            }
            if (e.ComboMusic != null && e.IkkiComboMusicStarted)
                e.ComboMusic.volume = GameSettings.Current.MusicVolume;

            bool activated = g.ActivateEvent > e.SeenIkkiComboActivate;
            if (activated) e.SeenIkkiComboActivate = g.ActivateEvent;

            if (!music)
            {
                if (e.IkkiComboMusicStarted)
                {
                    if (e.ComboMusic != null) e.ComboMusic.Stop();
                    e.IkkiComboMusicStarted = false;
                }
            }
            else if (!e.IkkiComboMusicStarted || activated)
            {
                e.IkkiComboMusicStarted = true;
                string ostKey = Random.Range(0, 2) == 0 ? "Ikki/YH-G_ost" : "Ikki/YH_G_ost2";
                if (!soundClips.TryGetValue(ostKey, out var ostClip))
                    soundClips[ostKey] = ostClip = Resources.Load<AudioClip>("Audio/" + ostKey);
                if (ostClip != null)
                {
                    e.ComboMusic.clip = ostClip;
                    e.ComboMusic.volume = GameSettings.Current.MusicVolume;
                    e.ComboMusic.Play();
                }
            }

            bool showOverlay = own && slow != null;
            if (showOverlay)
            {
                if (activated && e.IkkiComboOverlay != null)
                {
                    e.IkkiComboOverlay.Destroy();
                    e.IkkiComboOverlay = null;
                }
                if (e.IkkiComboOverlay == null || !e.IkkiComboOverlay.IsAlive)
                {
                    e.IkkiComboOverlay = VfxPlayer.Play(AbilityVisual.IkkiComboRedOverlayEffect, Vector3.zero, Quaternion.identity);
                    if (e.IkkiComboOverlay != null)
                    {
                        float realDuration = Mathf.Max(slow.Remaining / Mathf.Max(0.0001f, unit.TimeScale), 0.1f);
                        VfxPlayer.SetControlPointValue(e.IkkiComboOverlay, 1, Vector3.zero);
                        VfxPlayer.SetControlPointValue(e.IkkiComboOverlay, 2, new Vector3(realDuration, 0f, 0f));
                        e.IkkiComboOverlay.TimeScale = 1f;
                    }
                }
            }
            else if (e.IkkiComboOverlay != null)
            {
                e.IkkiComboOverlay.Stop();
                e.IkkiComboOverlay = null;
            }
        }

        // Created by ChatGPT/Codex: one uninterrupted spell_channel_two, with a separate clock per dash stage.
        void ShowBoostDash(Entry e, Unit unit, bool hidden)
        {
            var ff = IkkiFF.Of(unit);
            if (ff == null) return;
            var stage = ff.Stage;
            const string clip = "spell_channel_two";
            // Reset high-water counters if a mispredicted cast was rolled back by the server.
            if (ff.SequenceId < e.SeenFFSequence) { e.SeenFFSequence = ff.SequenceId; e.HeardFFVictims.Clear(); }
            if (ff.StrikeEvent < e.SeenFFStrike) e.SeenFFStrike = ff.StrikeEvent;
            bool started = ff.SequenceId > e.SeenFFSequence;
            if (started)
            {
                e.SeenFFSequence = ff.SequenceId;
                e.HeardFFVictims.Clear();
                if (!hidden) PlaySound(e, "YH-F2");
            }
            if (stage != BoostDashStage.None && unit.IsAlive)
            {
                if (started || e.Clip != clip) PlayFromStart(e, clip, 1f);
                float rate = stage == BoostDashStage.Windup ? IkkiFF.WindupAnimationRate
                    : stage == BoostDashStage.Strike ? IkkiFF.StrikeAnimationRate : 0f;
                if (e.Animation != null && e.Animation[clip] != null)
                    e.Animation[clip].speed = rate * unit.TimeScale * (unit.Dash?.Clock.Scale ?? 1f);
                e.ActionUntil = float.MaxValue; e.PlayOutRate = -1f;
            }
            else if (e.FFStage != BoostDashStage.None && e.Clip == clip) e.ActionUntil = 0f;
            bool sword = !hidden && (stage == BoostDashStage.Windup || stage == BoostDashStage.Strike);
            if (sword && e.BoostDashSword == null)
            {
                bool isBone = e.SwordTip != null;
                var at = isBone ? e.SwordTip : e.Transform;
                e.BoostDashSword = VfxPlayer.Play(AbilityVisual.IkkiFFSwordEffect, at.position, at.rotation, boneAttachment: isBone);
                if (e.BoostDashSword != null) { e.BoostDashSword.Attachment = at; e.BoostDashSword.AttachmentIsBone = isBone; }
            }
            if (e.BoostDashSword != null)
            {
                if (!sword || !unit.IsAlive) { e.BoostDashSword.Destroy(); e.BoostDashSword = null; }
                else
                {
                    e.BoostDashSword.TimeScale = unit.TimeScale * (unit.Dash?.Clock.Scale ?? 1f);
                    e.BoostDashSword.SetControlPoint(1, e.Transform.position, e.Transform.rotation);
                }
            }
            if (ff.StrikeEvent > e.SeenFFStrike)
            {
                e.SeenFFStrike = ff.StrikeEvent;
                if (!hidden)
                {
                    // Created by ChatGPT/Codex: the attack phase shares the forward book dash cue.
                    PlaySound(e, "YH-R-Q");
                    var from = WorldScale.ToWorld(ff.StrikeOrigin) + Vector3.up * (128f * WorldScale.MetersPerUnit);
                    var forward = new Vector3(ff.Direction.X, 0f, ff.Direction.Y);
                    var rotation = Quaternion.LookRotation(forward);
                    var rope = SpawnTimed(AbilityVisual.IkkiFFRopeEffect, unit, -1, null, 1f, from, rotation);
                    if (rope != null)
                    {
                        rope.SetControlPoint(3, from + forward * (ff.Distance * WorldScale.MetersPerUnit), rotation);
                        timedEffects[timedEffects.Count - 1].BoostDash = ff;
                    }
                }
            }
            // Created by ChatGPT/Codex: new victims can arrive even after the dash has ended.
            if (ff.SequenceId == e.SeenFFSequence)
                foreach (int id in ff.HitTargetIds)
                    if (e.HeardFFVictims.Add(id)) PlayImpact(id);
            e.FFStage = stage;
        }

        // Created by ChatGPT/Codex: T replaces clips on stage changes, never at the strike itself.
        void ShowHeavySlash(Entry e, Unit unit, bool hidden)
        {
            var t = IkkiT.Of(unit);
            if (t == null) return;
            var stage = t.Stage;
            if (stage == HeavySlashStage.Tail && (unit.MoveTarget != null || unit.Dash != null || (unit.Casting != null && unit.Casting != t)))
                stage = HeavySlashStage.None;
            string clip = stage == HeavySlashStage.Windup ? "new_3"
                : stage >= HeavySlashStage.Swing ? "spell_channel_three" : null;
            if (clip != null)
            {
                if (e.Clip != clip) PlayFromStart(e, clip, 1.5f * unit.TimeScale);
                if (e.Animation != null && e.Animation[clip] != null) e.Animation[clip].speed = 1.5f * unit.TimeScale;
                e.ActionUntil = float.MaxValue;
            }
            else if (e.TStage >= HeavySlashStage.Windup && (e.Clip == "new_3" || e.Clip == "spell_channel_three"))
                e.ActionUntil = 0f;
            e.TStage = stage;
            if (t.SwingEvent < e.SeenTSwing) e.SeenTSwing = t.SwingEvent;
            if (t.StrikeEvent < e.SeenTStrike) e.SeenTStrike = t.StrikeEvent;
            if (t.SecondHitEvent < e.SeenTSecond) e.SeenTSecond = t.SecondHitEvent;
            if (t.SwingEvent > e.SeenTSwing)
            {
                e.SeenTSwing = t.SwingEvent;
                if (!hidden) SpawnTimed(AbilityVisual.IkkiTSwordEffect, unit, unit.Id, e.Sword, 2f, e.Transform.position, e.Transform.rotation, boneAttachment: e.Sword != null);
            }
            if (t.StrikeEvent > e.SeenTStrike)
            {
                e.SeenTStrike = t.StrikeEvent;
                if (!hidden)
                {
                    // Created by ChatGPT/Codex: first strike plays the T cue, the delayed strike has its own cue.
                    PlaySound(e, "ikki_T");
                    var slash = SpawnTimed(AbilityVisual.IkkiTSlashEffect, unit, -1, null, 1f, e.Transform.position, e.Transform.rotation);
                    if (slash != null) AbilityVisual.For(t).SetControlPoints?.Invoke(slash, unit);
                    ShowHeavySlashHits(unit, t.FirstHitIds);
                }
            }
            if (t.SecondHitEvent > e.SeenTSecond)
            {
                e.SeenTSecond = t.SecondHitEvent;
                if (!hidden)
                {
                    // Created by ChatGPT/Codex: the second strike cue also plays if its targets died in the meantime.
                    PlaySound(e, "YY-R2TR");
                    foreach (int id in t.SecondHitIds) PlayImpact(id);
                    ShowHeavySlashHits(unit, t.SecondHitIds);
                }
            }
        }

        // Created by ChatGPT/Codex: Dota attaches red impact particles to each actual victim's hit location.
        void ShowHeavySlashHits(Unit caster, IReadOnlyList<int> ids)
        {
            foreach (int id in ids)
            {
                if (id < 0 || id >= entries.Count) continue;
                var e = entries[id];
                if (e.Hidden) continue;
                SpawnTimed(AbilityVisual.IkkiTHitEffect, caster, id, e.HitLocation, 1f, e.Transform.position, e.Transform.rotation, boneAttachment: e.HitLocation != null);
            }
        }

        // Created by ChatGPT/Codex.

        void ShowPassive(Entry e, Unit unit, bool hidden)
        {
            var passive = IkkiD.Of(unit);
            if (passive == null || hidden)
            {
                ClearPassive(e);
                e.SeenPassiveProc = passive?.LastProcTick ?? -1;
                return;
            }
            if (e.PassiveRing == null)
            {
                e.PassiveRing = VfxPlayer.Play(AbilityVisual.IkkiDRingEffect, e.Transform.position, e.Transform.rotation);
                if (e.PassiveRing != null) VfxPlayer.SetControlPointValue(e.PassiveRing, 1, new Vector3(passive.Radius, 0f, 0f));
            }
            if (passive.LastProcTick > e.SeenPassiveProc)
            {
                bool shifted = e.SeenPassiveProc >= 0 && passive.LastProcTick - e.SeenPassiveProc
                    < passive.MinRecastTicks(unit.TimeScale, boundClient.World.Wtf);
                e.SeenPassiveProc = passive.LastProcTick;
                if (!shifted)
                {
                    // Created by ChatGPT/Codex: the D event has two samples in ikki_sounds.vsndevts.
                    PlaySound(e, Random.Range(0, 2) == 0 ? "YH-D" : "YH-D2");
                    e.PassiveProc?.Destroy();
                    e.PassiveProc = VfxPlayer.Play(AbilityVisual.IkkiDProcEffect, e.Transform.position, e.Transform.rotation);
                    e.PassiveProcRemaining = 2f;
                }
            }
            e.PassiveProcRemaining -= Time.deltaTime * unit.TimeScale;
            if (e.PassiveProcRemaining <= 0f) { e.PassiveProc?.Destroy(); e.PassiveProc = null; }
            if (e.PassiveRing != null)
            {
                e.PassiveRing.TimeScale = unit.TimeScale;
                e.PassiveRing.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
            }
            if (e.PassiveProc != null)
            {
                e.PassiveProc.TimeScale = unit.TimeScale;
                e.PassiveProc.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
            }
        }

        // Created by ChatGPT/Codex.
        static void ClearPassive(Entry e)
        {
            e.PassiveRing?.Destroy(); e.PassiveRing = null;
            e.PassiveProc?.Destroy(); e.PassiveProc = null;
        }

    }
}
