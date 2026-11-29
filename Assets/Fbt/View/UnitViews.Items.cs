using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        static readonly string[] StrashilkaHitSounds = { "Items/Strashilka/BS-Hit2", "Items/Strashilka/BS-Hit3" };

        void ShowItemVisuals(Entry e, Simulation world, Unit unit, bool hidden)
        {
            // Persistent Guard Charm sphere attached to hitloc.
            bool hasGuard = !hidden && unit.IsAlive && HasPersistentDefense(unit);
            if (hasGuard)
            {
                var at = e.HitLocation != null ? e.HitLocation.position : e.Transform.position + Vector3.up * 0.9f;
                if (e.GuardCharmFx == null || !e.GuardCharmFx.IsAlive)
                {
                    e.GuardCharmFx = VfxPlayer.Play("particles/valve/other/items_fx/immunity_sphere_buff.vpcf", at, e.Transform.rotation);
                    e.GuardCharmFx?.BindClock(unit.Id);
                }
                if (e.GuardCharmFx != null)
                    e.GuardCharmFx.SetControlPoint(0, at, e.Transform.rotation);
            }
            else if (e.GuardCharmFx != null)
            {
                e.GuardCharmFx.Destroy();
                e.GuardCharmFx = null;
            }

            // Dante's Clock golden timer + 1 s tick/tok audio (shrine_recharge_timer.vpcf, CP24 = dark gold).
            var dante = !hidden ? DanteClockModifier.Of(unit) : null;
            if (dante != null)
            {
                if (!e.DanteClockActive)
                {
                    e.DanteClockActive = true;
                    e.DanteTickCount = 0;
                }
                if (e.DanteClockFx == null || !e.DanteClockFx.IsAlive)
                {
                    e.DanteClockFx = VfxPlayer.Play("particles/main/items/dante_clock/shrine_recharge_timer.vpcf", e.Transform.position, e.Transform.rotation);
                    if (e.DanteClockFx != null)
                    {
                        e.DanteClockFx.BindClock(unit.Id);
                        VfxPlayer.SetControlPointValue(e.DanteClockFx, 24, new Vector3(202f, 150f, 61f));
                    }
                }
                if (e.DanteClockFx != null)
                    e.DanteClockFx.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
                int elapsedSec = Mathf.FloorToInt(Mathf.Max(0f, dante.TotalDuration - dante.Remaining));
                if (elapsedSec > e.DanteTickCount)
                {
                    e.DanteTickCount = elapsedSec;
                    PlaySound(e, elapsedSec % 2 == 1 ? "Items/D_Tick" : "Items/D_Tok");
                }
            }
            else if (e.DanteClockFx != null || e.DanteClockActive)
            {
                e.DanteClockActive = false;
                e.DanteTickCount = 0;
                e.DanteClockFx?.Destroy();
                e.DanteClockFx = null;
            }

            // Vanish Step fade-out + ally/own stealth dimming on opaque URP Lit renderers.
            var vanish = !hidden && unit.IsAlive ? VanishStepModifier.Of(unit) : null;
            float targetAlpha = vanish != null && !vanish.Hidden ? Mathf.Clamp01(1f - vanish.FadeProgress) : 1f;
            bool stealthDim = !hidden && unit.IsAlive && unit.IsInvisible;
            if (unit.Kind != UnitKind.Ward && (!Mathf.Approximately(targetAlpha, e.VanishFadeAlpha) || stealthDim != e.StealthDimmed))
            {
                e.VanishFadeAlpha = targetAlpha;
                e.StealthDimmed = stealthDim;
                if (e.Renderers != null)
                {
                    var fullTint = stealthDim ? new Color(0.48f, 0.62f, 0.78f, 1f) : Color.white;
                    var tint = Color.Lerp(new Color(0.15f, 0.2f, 0.28f, 1f), fullTint, targetAlpha);
                    for (int i = 0; i < e.Renderers.Length; i++)
                    {
                        var r = e.Renderers[i];
                        if (r == null || r == e.Ring) continue;
                        r.GetPropertyBlock(block);
                        block.SetColor("_BaseColor", tint);
                        r.SetPropertyBlock(block);
                    }
                }
            }

            // Observer vs Sentry ward tint on the shared DefaultWard model.
            if (unit.Kind == UnitKind.Ward && unit.IsAlive && e.Renderers != null)
            {
                var wardColor = unit.Loadout == Loadouts.WardSentry
                    ? new Color(0.45f, 0.85f, 1f, 1f) : new Color(1f, 0.92f, 0.58f, 1f);
                for (int i = 0; i < e.Renderers.Length; i++)
                {
                    var r = e.Renderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(block);
                    block.SetColor("_BaseColor", wardColor);
                    r.SetPropertyBlock(block);
                }
            }
        }

        static bool HasPersistentDefense(Unit unit)
        {
            for (int i = 0; i < unit.Modifiers.Count; i++)
                if (unit.Modifiers[i] is DefenseModifier dm && dm.Persistent) return true;
            return false;
        }

        bool ShowStrashilka(Entry e, Simulation world, Unit unit, bool hidden)
        {
            if (unit.Loadout == Loadouts.StrashilkaMine)
            {
                var mine = StrashilkaMineAbility.Of(unit);
                if (mine == null) return false;
                if (mine.OpenEvent < e.SeenStrashilkaOpen) e.SeenStrashilkaOpen = mine.OpenEvent;

                // Neutral stash scale (1/1.5) & sink (60 u) from strashilka.lua.
                e.Transform.localScale = Vector3.one * (1f / 1.5f);
                bool showBait = !hidden && unit.IsAlive && mine.Stage != StrashilkaMineStage.Idle;
                if (showBait)
                {
                    var baitPos = e.Transform.position + Vector3.up * 0.45f;
                    if (e.StrashilkaBaitFx == null || !e.StrashilkaBaitFx.IsAlive)
                    {
                        e.StrashilkaBaitFx = VfxPlayer.Play("particles/main/items/strashilka/strashilka_bait.vpcf", baitPos, e.Transform.rotation);
                        e.StrashilkaBaitFx?.BindClock(unit.Id);
                    }
                    if (e.StrashilkaBaitFx != null)
                        e.StrashilkaBaitFx.SetControlPoint(0, baitPos, e.Transform.rotation);
                }
                else if (e.StrashilkaBaitFx != null)
                {
                    e.StrashilkaBaitFx.Destroy();
                    e.StrashilkaBaitFx = null;
                }

                if (mine.OpenEvent > e.SeenStrashilkaOpen)
                {
                    e.SeenStrashilkaOpen = mine.OpenEvent;
                    if (!hidden)
                    {
                        var fx = SpawnTimed("particles/valve/techies/techies_stasis_trap_explode.vpcf", unit, -1, null, 2f, e.Transform.position, Quaternion.identity);
                        fx?.SetControlPoint(0, e.Transform.position, Quaternion.identity);
                    }
                }
                return true;
            }

            if (unit.Loadout == Loadouts.StrashilkaHunter)
            {
                var hunter = StrashilkaHunterAbility.Of(unit);
                if (hunter == null) return false;
                if (hunter.SpawnEvent < e.SeenStrashilkaSpawn) e.SeenStrashilkaSpawn = hunter.SpawnEvent;
                if (hunter.StepEvent < e.SeenStrashilkaStep) e.SeenStrashilkaStep = hunter.StepEvent;
                if (hunter.ThrowEvent < e.SeenStrashilkaThrow) e.SeenStrashilkaThrow = hunter.ThrowEvent;

                if (hunter.SpawnEvent > e.SeenStrashilkaSpawn)
                {
                    e.SeenStrashilkaSpawn = hunter.SpawnEvent;
                    if (!hidden)
                    {
                        SpawnTimed("particles/main/emoji/bo_sinn.vpcf", unit, unit.Id, e.Transform, 5f, e.Transform.position, e.Transform.rotation);
                        if (e.StrashilkaWaitAudio == null)
                        {
                            var audioHost = e.Audio != null ? e.Audio.gameObject : e.Transform.gameObject;
                            e.StrashilkaWaitAudio = audioHost.AddComponent<AudioSource>();
                            e.StrashilkaWaitAudio.spatialBlend = 1f;
                            e.StrashilkaWaitAudio.minDistance = 8f;
                            e.StrashilkaWaitAudio.maxDistance = 42f;
                            e.StrashilkaWaitAudio.rolloffMode = AudioRolloffMode.Linear;
                            e.StrashilkaWaitAudio.playOnAwake = false;
                        }
                        ViewClock.ApplyBulletTimeAudio(e.Audio, e.StrashilkaWaitAudio, e.AudioLowPass, unit.TimeScale);
                        PlayOneShotOn(e.StrashilkaWaitAudio, "Items/Strashilka/freddy_laugh");
                        PlayOneShotOn(e.StrashilkaWaitAudio, "Items/Strashilka/freddy_music_box");
                    }
                }

                if (hunter.Stage != StrashilkaHunterStage.Dash && e.StrashilkaWaitAudio != null && e.StrashilkaWaitAudio.isPlaying)
                    e.StrashilkaWaitAudio.Stop();

                if (hunter.Stage == StrashilkaHunterStage.Dash && unit.IsAlive)
                {
                    Play(e, "strashilka", 0.5f * unit.TimeScale * (unit.Dash?.Clock.Scale ?? 1f), unit.TimeScale);
                    return true;
                }

                if (hunter.StepEvent > e.SeenStrashilkaStep)
                {
                    e.SeenStrashilkaStep = hunter.StepEvent;
                    int idx = hunter.LastStepIndex;
                    if (!hidden && idx >= 0 && idx < StrashilkaHunterAbility.ComboSteps.Length)
                    {
                        var step = StrashilkaHunterAbility.ComboSteps[idx];
                        PlayFromStart(e, step.Sequence, unit.TimeScale, unit.TimeScale);
                        if (step.Hit)
                        {
                            PlaySound(e, StrashilkaHitSounds[Random.Range(0, StrashilkaHitSounds.Length)]);
                            if (hunter.VictimUnitId >= 0 && hunter.VictimUnitId < entries.Count)
                            {
                                var ve = entries[hunter.VictimUnitId];
                                var hitAt = ve.HitLocation != null ? ve.HitLocation.position : ve.Transform.position + Vector3.up * 0.9f;
                                SpawnTimed("particles/main/vfx/vfx_hit_red.vpcf", unit, hunter.VictimUnitId, ve.HitLocation ?? ve.Transform, 1f, hitAt, Quaternion.identity, boneAttachment: ve.HitLocation != null);
                            }
                        }
                        if (step.Sounds != null)
                            for (int s = 0; s < step.Sounds.Length; s++)
                                PlaySound(e, step.Sounds[s]);
                        if (step.CloneIndex >= 0)
                        {
                            var cloneFx = SpawnTimed("particles/main/items/strashilka/strashilka_realnostrashno.vpcf", unit, -1, null, 1f, e.Transform.position, e.Transform.rotation);
                            if (cloneFx != null)
                            {
                                cloneFx.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
                                VfxPlayer.SetControlPointValue(cloneFx, 2, new Vector3(step.CloneIndex, 0f, 0f));
                            }
                        }
                    }
                }

                if (hunter.ThrowEvent > e.SeenStrashilkaThrow)
                {
                    e.SeenStrashilkaThrow = hunter.ThrowEvent;
                    if (!hidden)
                    {
                        PlaySound(e, "Items/Strashilka/BS-F5");
                        PlaySound(e, "Items/Strashilka/K-UW-WBZ");
                    }
                }

                if (hunter.Stage == StrashilkaHunterStage.Combo)
                {
                    if (e.Clip != null && e.Animation?[e.Clip] is AnimationState hcSt) hcSt.speed = unit.TimeScale;
                    return true;
                }
                return false;
            }

            return false;
        }

        static void PlayOneShotOn(AudioSource source, string clipPath)
        {
            if (source == null || string.IsNullOrEmpty(clipPath)) return;
            if (!soundClips.TryGetValue(clipPath, out var clip))
            {
                clip = Resources.Load<AudioClip>("Audio/" + clipPath);
                soundClips[clipPath] = clip;
            }
            if (clip != null) source.PlayOneShot(clip, GameSettings.Current.SfxVolume);
        }

        // Ikki G (ikki_g.lua): cast rings/wind following Ikki, owner-only screen-space red overlay, and combo music.
        // shortcut: ikki_g_red_wave uses C_OP_RenderProjected (projected decals unsupported); start screen-space ikki_g_red_overlay directly.
    }
}
