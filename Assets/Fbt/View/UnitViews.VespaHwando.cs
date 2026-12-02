using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        static readonly int[] VespaHwandoSlashSeqs = { 10, 14, 8, 12 };

        static bool HasDefenseFromAbility(Unit unit, Ability ability)
        {
            if (unit == null || ability == null) return false;
            int idx = -1;
            for (int i = 0; i < unit.Abilities.Count; i++)
            {
                if (unit.Abilities[i] == ability) { idx = i; break; }
            }
            if (idx < 0) return false;
            for (int i = 0; i < unit.Modifiers.Count; i++)
            {
                if (unit.Modifiers[i] is DefenseModifier dm && !dm.Persistent && dm.SourceAbility == idx)
                    return true;
            }
            return false;
        }

        void ShowVespaHwandoVisuals(
            Entry e,
            VespaLoadoutView vv,
            Unit unit,
            bool usePredicted,
            bool ownShake,
            bool hidden,
            bool casterVisible,
            Vector3 casterGround,
            Quaternion casterRot)
        {
            // 1. Instinct white talent: Guard Charm-style LVL 1 (or +Shin) shield sphere during R1 cast.
            bool r1ShieldActive = casterVisible && unit.Casting is VespaT vt
                && VespaTalents.HasInstinct(unit) && HasDefenseFromAbility(unit, vt);
            SyncLoopEffect(ref vv.R1ShieldFx, r1ShieldActive, "particles/valve/other/items_fx/immunity_sphere_buff.vpcf",
                unit.Id, HitPos(e), casterRot, destroyOnEnd: true);

            // 2. Hwando W sword-flurry slashes: crisp chained procedural sword swings + golden circular & linear slash VFX.
            if (VespaW.Of(unit) is VespaW w
                && NewVespaEvent(w.LastSlashTick, usePredicted, ref vv.SeenWSlashTick, shiftWindowTicks: 2))
            {
                int slashIdx = w.LastSlashIndex >= 0 ? w.LastSlashIndex : 0;
                Vector3 slashDir = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                Entry victim = null;
                if (w.LastSlashTargetId >= 0 && w.LastSlashTargetId < entries.Count)
                {
                    var cand = entries[w.LastSlashTargetId];
                    if (!cand.HiddenByFog && cand.Transform != null && cand.Transform.gameObject.activeSelf)
                    {
                        victim = cand;
                        var delta = cand.Transform.position - casterGround;
                        delta.y = 0f;
                        if (delta.sqrMagnitude > 1e-4f) slashDir = delta.normalized;
                    }
                }
                if (slashDir.sqrMagnitude > 1e-6f) slashDir.Normalize();
                else slashDir = casterRot * Vector3.forward;
                var slashRot = Quaternion.LookRotation(slashDir, Vector3.up);

                if (!hidden && unit.IsAlive && unit.Casting == null && unit.Dash == null)
                {
                    if (e.Transform != null) e.Transform.rotation = slashRot;
                    vv.HwandoPose.TriggerWSlash(slashIdx, w.HwandoSlashInterval);
                    vv.HwandoBladeRibbon?.BreakStrip();
                }

                if (casterVisible || victim != null)
                {
                    Vector3 slashGround = victim != null
                        ? Vector3.Lerp(casterGround, victim.Transform.position, 0.35f)
                        : casterGround;
                    Vector3 slashPos = victim != null
                        ? HitPos(victim, 0.95f)
                        : casterGround + slashDir * 1.45f + Vector3.up * 0.95f;

                    // Base-E-style circular golden lightning slash tilted to match each of the 4 cut planes,
                    // crisp and fast so consecutive cuts read distinctly instead of stacking into glare.
                    float roll = (slashIdx & 3) switch { 0 => 8f, 1 => -28f, 2 => 30f, _ => -10f };
                    var arcRot = slashRot * Quaternion.Euler(0f, 0f, roll);
                    SpawnVespaMdx(unit, AbilityVisual.VespaCircularSlashMdx, slashGround, arcRot, scale: 1.32f, speedMult: 1.45f, visibleDuration: 0.24f);

                    int seq = VespaHwandoSlashSeqs[slashIdx % VespaHwandoSlashSeqs.Length];
                    SpawnVespaLinearSlash(unit, slashPos, slashRot, seq, 1.65f);
                    PlaySound(victim ?? e, PickVespaSlashSound(vv));
                    if (victim != null)
                        SpawnVespaBlood(unit, slashPos, slashDir, 0.95f);
                }
                if (ownShake) FollowCamera.Shake(3.8f, 0.11f);
            }

            // 3. Hwando lethal death-save proc burst (1 HP + 0.3s invulnerability).
            if (VespaD.Of(unit) is VespaD d
                && NewVespaEvent(d.LastDeathSaveTick, usePredicted, ref vv.SeenDeathSaveTick)
                && casterVisible)
            {
                PlaySound(e, "Vespa/vespa_r_recall");
                SpawnTimed(AbilityVisual.VespaDashBlinkEffect, unit, -1, null, 1.0f, casterGround, casterRot);
                if (ownShake) FollowCamera.Shake(6.0f, 0.18f);
            }

            // 4. Hwando active D (Whirling Deflect) enemy knockback hit & projectile reflect cues.
            if (VespaHwandoD.Of(unit) is VespaHwandoD hd)
            {
                if (NewVespaEvent(hd.LastHitTick, usePredicted, ref vv.SeenHwandoDHitTick))
                {
                    if (casterVisible)
                        PlaySound(e, "Vespa/vespa_jump_crash", 0.72f);
                    if (ownShake) FollowCamera.Shake(6.5f, 0.18f);
                }
                if (NewVespaEvent(hd.LastReflectTick, usePredicted, ref vv.SeenHwandoDReflectTick))
                {
                    if (casterVisible)
                        PlaySound(e, "Vespa/vespa_pierce_1_1", 0.92f);
                }
            }
        }
    }
}
