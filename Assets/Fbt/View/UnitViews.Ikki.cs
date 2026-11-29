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
                {
                    e.IkkiComboRings = VfxPlayer.Play(AbilityVisual.IkkiComboRingsEffect, e.Transform.position, e.Transform.rotation);
                    e.IkkiComboRings?.BindClock(unit.Id);
                }
                if (e.IkkiComboRings != null)
                    e.IkkiComboRings.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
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
                        e.IkkiComboOverlay.BindClock(unit.Id);
                        VfxPlayer.SetControlPointValue(e.IkkiComboOverlay, 1, Vector3.zero);
                        VfxPlayer.SetControlPointValue(e.IkkiComboOverlay, 2, new Vector3(Mathf.Max(slow.Remaining, 0.1f), 0f, 0f));
                    }
                }
            }
            else if (e.IkkiComboOverlay != null)
            {
                e.IkkiComboOverlay.Stop();
                e.IkkiComboOverlay = null;
            }
        }

        struct PendingIkkiFFHit { public int VictimId, CasterId; public float Remaining; }
        readonly List<PendingIkkiFFHit> pendingFFHits = new List<PendingIkkiFFHit>(4);

        // Created by ChatGPT/Codex: one uninterrupted spell_channel_two, with a separate clock per dash stage.
        void ShowBoostDash(Entry e, Unit unit, bool hidden, bool own)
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
            float dashScale = unit.Dash?.Clock.Scale ?? 1f;
            if (stage != BoostDashStage.None && unit.IsAlive)
            {
                float rate = (stage == BoostDashStage.Windup ? IkkiFF.WindupAnimationRate
                    : stage == BoostDashStage.Strike ? IkkiFF.StrikeAnimationRate : 0f) * unit.TimeScale * dashScale;
                if (started || e.Clip != clip) PlayFromStart(e, clip, rate, unit.TimeScale);
                if (e.Animation != null && e.Animation[clip] != null)
                    e.Animation[clip].speed = rate;
                e.ActionRemaining = float.PositiveInfinity; e.PlayOutRate = -1f;
            }
            else if (e.FFStage != BoostDashStage.None && e.Clip == clip) e.ActionRemaining = 0f;
            bool sword = !hidden && (stage == BoostDashStage.Windup || stage == BoostDashStage.Strike);
            if (sword && e.BoostDashSword == null)
            {
                bool isBone = e.SwordTip != null;
                var at = isBone ? e.SwordTip : e.Transform;
                e.BoostDashSword = VfxPlayer.Play(AbilityVisual.IkkiFFSwordEffect, at.position, at.rotation, boneAttachment: isBone);
                if (e.BoostDashSword != null)
                {
                    e.BoostDashSword.BindClock(unit.Id, dashScale);
                    e.BoostDashSword.Attachment = at;
                    e.BoostDashSword.AttachmentIsBone = isBone;
                }
            }
            if (e.BoostDashSword != null)
            {
                if (!sword || !unit.IsAlive) { e.BoostDashSword.Destroy(); e.BoostDashSword = null; }
                else
                {
                    e.BoostDashSword.ClockMultiplier = dashScale;
                    e.BoostDashSword.SetControlPoint(1, e.Transform.position, e.Transform.rotation);
                }
            }
            if (ff.StrikeEvent > e.SeenFFStrike)
            {
                e.SeenFFStrike = ff.StrikeEvent;
                if (own)
                    // WC3 Trig_YH_F2 (95507): CinematicFilterGenericBJ(1.00, BLEND, White_mask, 100/100/100 @ 5% trans -> 0/0/0 @ 100% trans).
                    GameHud.TriggerScreenFlash(new Color(1f, 1f, 1f, 0.95f), new Color(0f, 0f, 0f, 0f), 1.0f);
                if (!hidden)
                {
                    // Created by ChatGPT/Codex: the attack phase shares the forward book dash cue.
                    PlaySound(e, "YH-R-Q");
                    var from = WorldScale.ToWorld(ff.StrikeOrigin);
                    var to = WorldScale.ToWorld(ff.StrikeOrigin + ff.Direction * ff.Distance);
                    var mid = (from + to) * 0.5f;
                    mid.y = Mathf.Max(mid.y, WorldScale.GroundY(mid.x, mid.z));
                    var span = to - from;
                    var forward = span.sqrMagnitude > 1e-6f ? span : new Vector3(ff.Direction.X, 0f, ff.Direction.Y);
                    var rotation = Quaternion.LookRotation(forward);
                    float wc3Meters = VfxPlayer.Wc3UnitScale * WorldScale.MetersPerUnit;
                    // WC3 Trig_YH_F2_Duang: zhanji-blue-shu (scale 0.75, z 155, 0.33s flash) + zhanji-blueX-shu (scale 3.25, z 125, 0.93s core).
                    var flash = SpawnTimed(AbilityVisual.IkkiFFBeamFlashEffect, unit, -1, null, 1f,
                        mid + Vector3.up * (155f * wc3Meters), rotation);
                    if (flash != null)
                    {
                        flash.Scale = 0.75f;
                        flash.SetSequence(0);
                        timedEffects[timedEffects.Count - 1].BoostDash = ff;
                    }
                    var core = SpawnTimed(AbilityVisual.IkkiFFBeamCoreEffect, unit, -1, null, 1f,
                        mid + Vector3.up * (125f * wc3Meters), rotation);
                    if (core != null)
                    {
                        core.Scale = 3.25f;
                        core.SetSequence(0);
                        timedEffects[timedEffects.Count - 1].BoostDash = ff;
                    }
                }
            }
            // Created by ChatGPT/Codex: new victims can arrive even after the dash has ended.
            if (ff.SequenceId == e.SeenFFSequence)
                foreach (int id in ff.HitTargetIds)
                    if (e.HeardFFVictims.Add(id))
                    {
                        PlayImpact(id);
                        SpawnIkkiFFHit(unit, id, ff.Direction);
                    }
            e.FFStage = stage;
        }

        // WC3 Trig_YH_F2_Duang2 (95755-95788): QQQQQ on chest + bloodex2 (scale 2, z 150) on hit, kuriyamaq on chest after 0.24 s.
        void SpawnIkkiFFHit(Unit caster, int victimId, System.Numerics.Vector2 dashDir)
        {
            if ((uint)victimId >= (uint)entries.Count) return;
            var victim = entries[victimId];
            if (victim.Hidden || !victim.Transform.gameObject.activeSelf) return;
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
            for (int i = pendingFFHits.Count - 1; i >= 0; i--)
            {
                var h = pendingFFHits[i];
                if ((uint)h.VictimId >= (uint)entries.Count) { pendingFFHits.RemoveAt(i); continue; }
                h.Remaining -= Time.deltaTime * ResolveUnitClock(h.VictimId);
                if (h.Remaining > 0f) { pendingFFHits[i] = h; continue; }
                pendingFFHits.RemoveAt(i);
                var victim = entries[h.VictimId];
                if (victim.HiddenByInvisibility || !victim.Transform.gameObject.activeSelf) continue;
                var owner = ResolveDrawnUnit(h.CasterId) ?? ResolveDrawnUnit(h.VictimId);
                SpawnWc3ChestEffect(AbilityVisual.IkkiFFHitBurstEffect, owner, h.VictimId, victim, 2.0f);
            }
        }

        void SpawnWc3ChestEffect(string effectPath, Unit caster, int victimId, Entry victim, float duration)
        {
            bool isBone = victim.HitLocation != null;
            var chestPos = isBone ? victim.HitLocation.position : victim.Transform.position + Vector3.up * 0.9f;
            var fx = SpawnTimed(effectPath, caster, victimId, victim.HitLocation, duration,
                chestPos, victim.Transform.rotation, boneAttachment: isBone);
            if (fx != null) { fx.SetSequence(0); fx.Stop(); }
        }

        // WC3 Trig_YH_T / Trig_YH_T2 (94465-94852): cast ring + vortex + 5 white ghosts, strike burst + orange slash + chest hits + flash/shake.
        void ShowHeavySlash(Entry e, int entryIndex, Unit unit, bool hidden, bool own)
        {
            var t = IkkiT.Of(unit);
            if (t == null) return;
            var stage = t.Stage;
            if (stage == HeavySlashStage.Tail && (unit.MoveTarget != null || unit.Dash != null || (unit.Casting != null && unit.Casting != t)))
                stage = HeavySlashStage.None;
            string clip = stage == HeavySlashStage.Preparing ? "spell_channel_one"
                : stage == HeavySlashStage.Windup ? "new_3"
                : stage >= HeavySlashStage.Swing ? "spell_channel_three" : null;
            if (clip != null)
            {
                float rate = (stage == HeavySlashStage.Preparing ? 0.75f : 1.5f) * unit.TimeScale;
                if (e.Clip != clip) PlayFromStart(e, clip, rate, unit.TimeScale);
                if (e.Animation != null && e.Animation[clip] != null) e.Animation[clip].speed = rate;
                e.ActionRemaining = float.PositiveInfinity;
            }
            else if (e.TStage != HeavySlashStage.None
                && (e.Clip == "spell_channel_one" || e.Clip == "new_3" || e.Clip == "spell_channel_three"))
                e.ActionRemaining = 0f;
            e.TStage = stage;

            if (t.CastId < e.SeenTCastId) { e.SeenTCastId = t.CastId; e.SeenTStrikeCastId = 0; e.TGhostRemaining = 0; }
            if (t.StrikeEvent < e.SeenTStrike) e.SeenTStrike = t.StrikeEvent;
            if (t.SecondHitEvent < e.SeenTSecond) e.SeenTSecond = t.SecondHitEvent;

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
                    var vortex = SpawnTimed(AbilityVisual.IkkiTCastVortexEffect, unit, -1, null, 2.00f, pos, rot);
                    if (vortex != null) vortex.Scale = 1.45f;
                    e.TCastVortex = vortex;
                    e.TCastVortexCastId = t.CastId;
                    // WC3 Ghost_Pak (94832-94850): 5 white spell_channel_one ghosts every 0.16 s, rate 0.75 + 1.5/s, hold 0.60 s, fade 0.34 s.
                    e.TGhostRemaining = 5;
                    e.TGhostTimer = 0.16f;
                    e.TGhostRate = 0.75f;
                }
            }

            if (t.StrikeEvent > e.SeenTStrike)
            {
                e.SeenTStrike = t.StrikeEvent;
                e.SeenTStrikeCastId = t.CastId;
                if (own)
                {
                    // WC3 Trig_YH_T (94626-94634): 0.10 s white flash + 0.50 s EQ camera shake (20).
                    GameHud.TriggerScreenFlash(new Color(1f, 1f, 1f, 0.95f), new Color(0f, 0f, 0f, 0f), 0.10f);
                    FollowCamera.Shake(20f, 0.50f);
                }
                if (!hidden)
                {
                    PlaySound(e, "ikki_T");
                    var pos = e.Transform.position;
                    var rot = e.Transform.rotation;
                    var burst = SpawnTimed(AbilityVisual.IkkiTStrikeBurstEffect, unit, -1, null, 1.1f, pos, rot);
                    if (burst != null) burst.Scale = 1.45f;

                    var fwd = e.Transform.forward;
                    fwd.y = 0f;
                    fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : Vector3.forward;
                    var slashPos = pos + fwd * (95f * wc3Meters);
                    slashPos.y = WorldScale.GroundY(slashPos.x, slashPos.z) + 140f * wc3Meters;
                    var slash = SpawnTimed(AbilityVisual.IkkiTStrikeSlashEffect, unit, -1, null, 1.0f,
                        slashPos, rot * Quaternion.Euler(-5f, 0f, 0f));
                    if (slash != null) { slash.Scale = 8.50f; slash.SetSequence(0); }

                    ShowHeavySlashHits(unit, t.FirstHitIds, firstHit: true);
                }
            }

            if (t.SecondHitEvent > e.SeenTSecond)
            {
                e.SeenTSecond = t.SecondHitEvent;
                if (!hidden)
                {
                    PlaySound(e, "YY-R2TR");
                    foreach (int id in t.SecondHitIds) PlayImpact(id);
                    ShowHeavySlashHits(unit, t.SecondHitIds, firstHit: false);
                }
            }

            if (e.TCastVortex != null)
            {
                if (!e.TCastVortex.IsAlive) e.TCastVortex = null;
                else if (hidden || !unit.IsAlive) { e.TCastVortex.Destroy(); e.TCastVortex = null; }
                else if (stage == HeavySlashStage.None && e.SeenTStrikeCastId != e.TCastVortexCastId)
                {
                    e.TCastVortex.Stop();
                    e.TCastVortex = null;
                }
            }

            if (e.TGhostRemaining > 0)
            {
                if (hidden || !unit.IsAlive || unit.IsStunned || stage != HeavySlashStage.Preparing)
                    e.TGhostRemaining = 0;
                else
                {
                    float dt = Time.deltaTime * unit.TimeScale;
                    e.TGhostTimer -= dt;
                    e.TGhostRate += 1.5f * dt;
                    while (e.TGhostTimer <= 0f && e.TGhostRemaining > 0)
                    {
                        e.TGhostTimer += 0.16f;
                        e.TGhostRemaining--;
                        SpawnIkkiAfterimage(e.ModelPrefab != null ? e.ModelPrefab : unitModel,
                            e.Transform.position, e.Transform.rotation, "spell_channel_one", 0f, entryIndex, unit.TimeScale,
                            animRate: e.TGhostRate, freezeDuration: float.PositiveInfinity,
                            startAlpha: 0.55f, fadeDelay: 0.60f, fadeDuration: 0.34f);
                    }
                }
            }
        }

        // WC3 Trig_YH_T (94590-94591) & Trig_YH_T2 (94465-94480): StampedeMissileDeath + QQQQQ on 1st hit, kuriyamaq + QQQQQ on 2nd hit.
        void ShowHeavySlashHits(Unit caster, IReadOnlyList<int> ids, bool firstHit)
        {
            foreach (int id in ids)
            {
                if ((uint)id >= (uint)entries.Count) continue;
                var victim = entries[id];
                if (victim.Hidden || !victim.Transform.gameObject.activeSelf) continue;
                SpawnWc3ChestEffect(firstHit ? AbilityVisual.IkkiTFirstHitBloodEffect : AbilityVisual.IkkiFFHitBurstEffect,
                    caster, id, victim, firstHit ? 4.5f : 2.0f);
                SpawnWc3ChestEffect(AbilityVisual.IkkiFFHitSlashEffect, caster, id, victim, 1.2f);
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
                if (e.PassiveRing != null)
                {
                    e.PassiveRing.DisableDepthTest = true;
                    e.PassiveRing.BindClock(unit.Id);
                    VfxPlayer.SetControlPointValue(e.PassiveRing, 1, new Vector3(passive.Radius, 0f, 0f));
                }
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
                    if (e.PassiveProc != null)
                    {
                        e.PassiveProc.DisableDepthTest = true;
                        e.PassiveProc.BindClock(unit.Id);
                    }
                    e.PassiveProcRemaining = 2f;
                }
            }
            e.PassiveProcRemaining -= Time.deltaTime * unit.TimeScale;
            if (e.PassiveProcRemaining <= 0f) { e.PassiveProc?.Destroy(); e.PassiveProc = null; }
            if (e.PassiveRing != null)
                e.PassiveRing.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
            if (e.PassiveProc != null)
                e.PassiveProc.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
        }

        // Created by ChatGPT/Codex.
        static void ClearPassive(Entry e)
        {
            e.PassiveRing?.Destroy(); e.PassiveRing = null;
            e.PassiveProc?.Destroy(); e.PassiveProc = null;
        }

        void ShowIkkiFCastStart(Entry e, Unit unit)
        {
            e.IkkiFCastHand?.Destroy();
            bool isBone = e.RightHand != null;
            var at = isBone ? e.RightHand : e.Transform;
            var fx = SpawnTimed(AbilityVisual.IkkiFCastHandEffect, unit, unit.Id, at, 1.8f, at.position, at.rotation, boneAttachment: isBone);
            if (fx != null)
            {
                fx.Scale = 0.75f;
                fx.Stop();
            }
            e.IkkiFCastHand = fx;
        }

        void ShowIkkiFExecute(Entry e, Unit unit)
        {
            e.IkkiFCastHand = null;
            e.IkkiAfterimageHasPos = false;
            var pos = e.Transform.position;
            // WC3 Trig_YH_F: YDWETimerDestroyEffect stops bbb at 1.00 s and tx_white2 / LDQS_tx at 0.40 s
            // (UnitApplyTimedLife kills 'e000', whose corpse stays during Death Time so effects play out their full fade/Death).
            var bbb = SpawnTimed(AbilityVisual.IkkiFBurstBbbEffect, unit, -1, null, 1.0f, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            if (bbb != null) bbb.Scale = 1.35f;
            var white = SpawnTimed(AbilityVisual.IkkiFBurstWhiteEffect, unit, -1, null, 0.4f, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            if (white != null) white.Scale = 2.25f;
            var erupt = SpawnTimed(AbilityVisual.IkkiFBurstEruptEffect, unit, -1, null, 0.4f, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            if (erupt != null) erupt.Scale = 1.55f;
            // shortcut: WC3 TerrainDeformationRippleBJ is skipped because Fuyuki uses static baked map meshes.
        }

        void ShowIkkiBlink(Entry e, Unit unit, System.Numerics.Vector2 departureSimPos)
        {
            e.IkkiSwordRibbon?.BreakStrip();
            e.IkkiAfterimageLastPos = e.Transform.position;
            e.IkkiAfterimageHasPos = false;
            var from = WorldScale.ToWorld(departureSimPos);
            var facing = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
            var rot = facing.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(facing) : e.Transform.rotation;
            // WC3 Trig_YH_F_Duang: YDWETimerDestroyEffect(1.00, ...) lets both non-looping departure bursts fade out to 0.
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
            if (e.IkkiFCastHand != null)
            {
                bool castInterrupted = hidden || !unit.IsAlive || !(unit.Casting is Core.IkkiF);
                if (castInterrupted) { e.IkkiFCastHand.Destroy(); e.IkkiFCastHand = null; }
                else if (!e.IkkiFCastHand.IsAlive) e.IkkiFCastHand = null;
            }

            bool active = !hidden && unit.IsAlive && CombatBoostModifier.Of(unit) != null;
            if (!active)
            {
                EndIkkiBoostEffect(ref e.IkkiBoostLeftHand, unit, entryIndex, hidden);
                EndIkkiBoostEffect(ref e.IkkiBoostRightHand, unit, entryIndex, hidden);
                e.IkkiAfterimageAccum = 0f;
                e.IkkiAfterimageHasPos = false;
                return;
            }

            float dashScale = unit.Dash?.Clock.Scale ?? 1f;
            EnsureIkkiHandEffect(ref e.IkkiBoostLeftHand, e.LeftHand, e.Transform, unit.Id, dashScale);
            EnsureIkkiHandEffect(ref e.IkkiBoostRightHand, e.RightHand, e.Transform, unit.Id, dashScale);

            // WC3 Trig_YH_F (95001-95063): every 0.20 s while unpaused/unstunned and not dashing, spawn a walk afterimage
            // at alpha 130/255 if Ikki moved since the last check; it plays for 0.10 s, freezes, and fades -10/255 per 0.08 s.
            if (!e.IkkiAfterimageHasPos)
            {
                e.IkkiAfterimageLastPos = e.Transform.position;
                e.IkkiAfterimageHasPos = true;
                e.IkkiAfterimageAccum = 0.10f; // WC3 R_9444 starts at 0.10 so first check fires 0.10 s into boost, then every 0.20 s.
            }
            bool canTrail = !unit.IsStunned && unit.Dash == null && !unit.IsInvisible && !e.MeshHidden
                && unit.Casting == null && unit.LockRemaining <= 0f
                && (IkkiT.Of(unit)?.Stage ?? HeavySlashStage.None) == HeavySlashStage.None;
            if (canTrail)
            {
                e.IkkiAfterimageAccum += Time.deltaTime * unit.TimeScale;
                if (e.IkkiAfterimageAccum >= 0.20f)
                {
                    e.IkkiAfterimageAccum %= 0.20f;
                    var currPos = e.Transform.position;
                    var dx = currPos.x - e.IkkiAfterimageLastPos.x;
                    var dz = currPos.z - e.IkkiAfterimageLastPos.z;
                    float distSq = dx * dx + dz * dz;
                    if (distSq > 0.0025f && distSq <= 2.5f && e.Clip == "walk")
                    {
                        var walkState = e.Animation != null ? e.Animation["walk"] : null;
                        float clipTime = walkState != null && walkState.length > 0f ? Mathf.Repeat(walkState.time, walkState.length) : 0f;
                        SpawnIkkiAfterimage(e.ModelPrefab != null ? e.ModelPrefab : unitModel, currPos, e.Transform.rotation, "walk", clipTime, entryIndex, unit.TimeScale);
                    }
                    e.IkkiAfterimageLastPos = currPos;
                }
            }
            else
            {
                e.IkkiAfterimageLastPos = e.Transform.position;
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
                    fx.Scale = 1f;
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

        void ClearIkkiCombatBoost(Entry e)
        {
            e.IkkiFCastHand?.Destroy(); e.IkkiFCastHand = null;
            e.IkkiBoostLeftHand?.Destroy(); e.IkkiBoostLeftHand = null;
            e.IkkiBoostRightHand?.Destroy(); e.IkkiBoostRightHand = null;
            e.IkkiAfterimageAccum = 0f;
            e.IkkiAfterimageHasPos = false;
        }

        // WC3 htyh2222.mdx RIBB on bone_weapon: RibbonBlur1.blp additive trail keyed by KRVS on swing clips.
        // shortcut: htyh2222.mdx stores LifeSpan=0; we use 0.25 s (matching other WC3 sword heroes' 0.30 s trails).
        void ShowIkkiSwordRibbon(Entry e, Unit unit, bool hidden)
        {
            if (e.Sword == null || e.SwordTip == null) return;
            if (unit.LastTeleportTick < e.SeenTeleportTick) e.SeenTeleportTick = unit.LastTeleportTick;
            if (unit.LastTeleportTick > e.SeenTeleportTick)
            {
                e.SeenTeleportTick = unit.LastTeleportTick;
                e.IkkiSwordRibbon?.BreakStrip();
            }
            if (hidden || e.MeshHidden)
            {
                if (e.IkkiSwordRibbon != null)
                {
                    e.IkkiSwordRibbon.Emitting = false;
                    e.IkkiSwordRibbon.Clear();
                }
                return;
            }
            if (e.IkkiSwordRibbon == null || !e.IkkiSwordRibbon.IsAlive)
                e.IkkiSwordRibbon = VfxPlayer.CreateBladeRibbon(e.Sword, e.SwordTip);
            if (e.IkkiSwordRibbon == null) return;

            if (!unit.IsAlive)
            {
                e.IkkiSwordRibbon.TimeScale = unit.TimeScale;
                e.IkkiSwordRibbon.Emitting = false;
                return;
            }

            float normTime = 0f;
            float animSpeed = 0f;
            if (e.Animation != null && !string.IsNullOrEmpty(e.Clip))
            {
                var state = e.Animation[e.Clip];
                if (state != null)
                {
                    if (state.length > 0f)
                    {
                        float t = state.wrapMode == WrapMode.Loop ? Mathf.Repeat(state.time, state.length) : state.time;
                        normTime = Mathf.Clamp01(t / state.length);
                    }
                    if (state.speed > 0f) animSpeed = state.speed;
                }
            }
            // WC3 SetUnitTimeScale speeds up the model's RIBB along with its animation (e.g. 1.5x Q under F);
            // keep unit/dash clock floor so frozen-pose dashes (W spell_two) still advance smoothly.
            float baseClock = unit.TimeScale * (unit.Dash?.Clock.Scale ?? 1f);
            e.IkkiSwordRibbon.TimeScale = Mathf.Max(baseClock, animSpeed);

            // IkkiFF reuses spell_channel_two at slow rates (windup 0.05, strike 0.70, hold 0): emit on the actual strike dash only.
            var ffStage = IkkiFF.Of(unit)?.Stage ?? BoostDashStage.None;
            e.IkkiSwordRibbon.Emitting = ffStage != BoostDashStage.None
                ? ffStage == BoostDashStage.Strike
                : ShouldEmitIkkiSwordRibbon(e.Clip, normTime);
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
