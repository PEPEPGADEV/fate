using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        static readonly string[] StrashilkaHitSounds = { "Items/Strashilka/BS-Hit2", "Items/Strashilka/BS-Hit3" };
        static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
        readonly Dictionary<int, (Renderer[] renderers, Color color)> appliedWardColors = new Dictionary<int, (Renderer[], Color)>();

        void ShowItemVisuals(Entry e, Simulation world, Unit unit, bool hidden, bool friendly, bool camoHidden)
        {
            bool hasGuard = !hidden && unit.IsAlive && HasPersistentDefense(unit);
            SyncLoopEffect(ref e.GuardCharmFx, hasGuard, "particles/valve/other/items_fx/immunity_sphere_buff.vpcf",
                unit.Id, HitPos(e), e.Transform.rotation, destroyOnEnd: true);

            var dante = !hidden ? DanteClockModifier.Of(unit) : null;
            if (dante != null)
            {
                SyncLoopEffect(ref e.DanteClockFx, true, "particles/main/items/dante_clock/shrine_recharge_timer.vpcf",
                    unit.Id, e.Transform.position, e.Transform.rotation,
                    onSpawn: fx => VfxPlayer.SetControlPointValue(fx, 24, new Vector3(202f, 150f, 61f)));
            }
            else if (e.DanteClockFx != null)
            {
                e.DanteClockFx.Destroy();
                e.DanteClockFx = null;
            }

            UpdateTeterivBeerFx(e, unit, hidden, wasWorldPaused);

            var vanish = !hidden && unit.IsAlive ? VanishStepModifier.Of(unit) : null;
            float vanishAlpha = vanish != null && !vanish.Hidden ? Mathf.Clamp01(1f - vanish.FadeProgress) : 1f;
            bool camouflaged = !hidden && unit.IsAlive && unit.IsCamouflaged;
            bool stealth = !hidden && unit.IsAlive && (unit.IsInvisible || (camouflaged && !camoHidden));
            if (unit.Kind != UnitKind.Ward)
            {
                if (camouflaged && camoHidden)
                    ApplyUnitAlpha(e, vanishAlpha * StealthAlpha, Color.white, stealth: friendly, chameleon: true);
                else
                    ApplyUnitAlpha(e, vanishAlpha * (stealth ? StealthAlpha : 1f), stealth ? StealthTint : Color.white, stealth: stealth, chameleon: false);
            }

            if (unit.Kind == UnitKind.Ward && unit.IsAlive && e.Renderers != null)
            {
                var wardColor = unit.Loadout == Loadouts.WardSentry
                    ? new Color(0.45f, 0.85f, 1f, 1f) : new Color(1f, 0.92f, 0.58f, 1f);
                if (!appliedWardColors.TryGetValue(unit.Id, out var prev) || prev.renderers != e.Renderers || prev.color != wardColor)
                {
                    appliedWardColors[unit.Id] = (e.Renderers, wardColor);
                    block ??= new MaterialPropertyBlock();
                    for (int i = 0; i < e.Renderers.Length; i++)
                    {
                        var r = e.Renderers[i];
                        if (r == null) continue;
                        r.GetPropertyBlock(block);
                        block.SetColor(IdBaseColor, wardColor);
                        r.SetPropertyBlock(block);
                    }
                }
            }
        }

        static bool HasPersistentDefense(Unit unit)
        {
            for (int i = 0; i < unit.Modifiers.Count; i++)
                if (unit.Modifiers[i] is DefenseModifier dm && dm.Persistent) return true;
            return false;
        }

        // attach_chest in neutral_stash.vmdl (chest_root → chest_cog → attach_chest): local +X points up so rays rise from the lid.
        static readonly Vector3 StrashilkaAttachChestLocalPos = new Vector3(0.1236f, 1.694f, 0.053f);
        static readonly Quaternion StrashilkaAttachChestLocalRot =
            Quaternion.LookRotation(new Vector3(0f, 0.9997875f, 0.02061423f), Vector3.left);

        internal static void ComputeStrashilkaBaitPose(Transform mineTransform, out Vector3 position, out Quaternion rotation)
        {
            position = mineTransform.TransformPoint(StrashilkaAttachChestLocalPos);
            rotation = mineTransform.rotation * StrashilkaAttachChestLocalRot;
        }

        bool ShowStrashilka(Entry e, Simulation world, Unit unit, bool hidden)
        {
            if (unit.Loadout == Loadouts.StrashilkaMine)
            {
                var mine = StrashilkaMineAbility.Of(unit);
                if (mine == null) return false;
                if (mine.OpenEvent < e.SeenStrashilkaOpen) e.SeenStrashilkaOpen = mine.OpenEvent;

                e.Transform.localScale = Vector3.one * (1f / 1.5f);
                bool showBait = !hidden && unit.IsAlive && mine.Stage != StrashilkaMineStage.Idle;
                ComputeStrashilkaBaitPose(e.Transform, out var baitPos, out var baitRot);
                SyncLoopEffect(ref e.StrashilkaBaitFx, showBait, "particles/main/items/strashilka/strashilka_bait.vpcf",
                    unit.Id, baitPos, baitRot, destroyOnEnd: true);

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
                            e.StrashilkaWaitAudio = e.VoiceAudio != null
                                ? ConfigureAudioSource(e.VoiceAudio, spatial: true, minDist: 8f, maxDist: 42f)
                                : AddAudioSource(e.Transform.gameObject, spatial: true, minDist: 8f, maxDist: 42f);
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
                                if (!ve.HiddenByFog && ve.Transform != null && ve.Transform.gameObject.activeSelf)
                                    SpawnTimed("particles/main/vfx/vfx_hit_red.vpcf", unit, hunter.VictimUnitId, ve.HitLocation != null ? ve.HitLocation : ve.Transform, 1f, HitPos(ve), Quaternion.identity, boneAttachment: ve.HitLocation != null);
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
                    if (e.Clip != null && e.Animation != null && e.Animation[e.Clip] != null) e.Animation[e.Clip].speed = unit.TimeScale;
                    return true;
                }
                return false;
            }

            return false;
        }
    }
}
