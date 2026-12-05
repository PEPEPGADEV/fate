using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const float SealGroundVfxLift = 0.06f;

        sealed partial class MasterLoadoutView
        {
            static bool TryHandleSealAbilityCue(UnitViews owner, Unit unit, in SimEvent ev)
            {
                var ability = unit.Abilities[ev.AbilityIndex];
                if (ability is SealShortTeleport)
                {
                    HandleSealWCue(owner, unit, in ev);
                    return true;
                }
                if (ability is SealRecoveryBurst)
                {
                    HandleSealECue(owner, unit, in ev);
                    return true;
                }
                return false;
            }

            static void HandleSealWCue(UnitViews owner, Unit unit, in SimEvent ev)
            {
                if (!owner.IsPointVisible(ev.Position)) return;

                int heroId = unit.OwnerUnitId;
                Entry heroEntry = (uint)heroId < (uint)owner.entries.Count ? owner.entries[heroId] : null;
                Unit hero = owner.ResolveDrawnUnit(heroId) ?? unit;
                Vector3 pos = WorldScale.ToWorld(ev.Position) + Vector3.up * SealGroundVfxLift;
                Quaternion rot = heroEntry != null && heroEntry.Transform != null
                    ? heroEntry.Transform.rotation
                    : Quaternion.identity;

                if (ev.SecondaryId == SealShortTeleport.CueDepart)
                {
                    // WC3 Trig_F2_W (A060): 2x huifuhudun_shousun.mdx at departure origin (uniform scale for HEAD quads).
                    for (int i = 0; i < 2; i++)
                    {
                        var fx = owner.SpawnTimed(AbilityVisual.SealWDepartEffect, hero, -1, null, 1.55f, pos, rot);
                        if (fx != null) { fx.SetUniformScale(1.85f); fx.SetSequence(0); }
                    }
                }
                else if (ev.SecondaryId == SealShortTeleport.CueArrive)
                {
                    // WC3 Trig_F2_W (A060): 3x funengfuhuo.mdx at arrival origin (sky beam ZX disabled; uniform scale + 1.65x fade speed).
                    const float arriveSpeed = 1.65f;
                    for (int i = 0; i < 3; i++)
                    {
                        var fx = owner.SpawnTimed(AbilityVisual.SealWArriveEffect, hero, -1, null, 2.55f, pos, rot, destroyImmediate: true);
                        if (fx != null)
                        {
                            fx.SetUniformScale(2.35f);
                            fx.SetSequence(0);
                            fx.BindClock(hero.Id, arriveSpeed);
                            if (owner.timedEffects.Count > 0 && owner.timedEffects[owner.timedEffects.Count - 1].Effect == fx)
                                owner.timedEffects[owner.timedEffects.Count - 1].BaseClockMultiplier = arriveSpeed;
                        }
                    }
                }
            }

            static void HandleSealECue(UnitViews owner, Unit unit, in SimEvent ev)
            {
                int heroId = unit.OwnerUnitId;
                Entry heroEntry = (uint)heroId < (uint)owner.entries.Count ? owner.entries[heroId] : null;
                Unit hero = owner.ResolveDrawnUnit(heroId) ?? unit;

                if (ev.SecondaryId == SealRecoveryBurst.CueBurst)
                {
                    if (!owner.IsPointVisible(ev.Position)) return;

                    Vector3 worldPos = WorldScale.ToWorld(ev.Position);
                    Vector3 burstPos = worldPos + Vector3.up * SealGroundVfxLift;
                    Quaternion rot = heroEntry != null && heroEntry.Transform != null
                        ? heroEntry.Transform.rotation
                        : Quaternion.identity;

                    if (heroEntry != null) PlaySound(heroEntry, "Masters/e_seal");
                    else owner.PlayPositionalSound("Masters/e_seal", worldPos, hero.TimeScale, hero.Id);

                    // WC3 Trig_F2_E (A064): 4 layered origin effects on e01F dummies.
                    var ring = owner.SpawnTimed(AbilityVisual.SealEBurstRingEffect, hero, -1, null, 0.85f, burstPos, rot);
                    if (ring != null) { ring.Scale = 2.50f; ring.SetSequence(0); }

                    var levelUp = owner.SpawnTimed(AbilityVisual.SealEBurstLevelUpEffect, hero, -1, null, 2.10f, burstPos, rot);
                    if (levelUp != null) { levelUp.Scale = 1.75f; levelUp.SetSequence(0); }

                    var shock = owner.SpawnTimed(AbilityVisual.SealEBurstShockEffect, hero, -1, null, 1.20f, burstPos, rot, destroyImmediate: true);
                    if (shock != null) { shock.Scale = 1.80f; shock.SetSequence(0); }

                    var portal = owner.SpawnTimed(AbilityVisual.SealEBurstPortalEffect, hero, -1, null, 1.80f, burstPos, rot);
                    if (portal != null) { portal.Scale = 2.75f; portal.SetSequence(0); }
                    return;
                }

                // WC3 Trig_F2_E (A064): QQQQQR.mdx on chest of each enemy hit by the burst.
                int victimId = ev.SecondaryId;
                Entry victim = (uint)victimId < (uint)owner.entries.Count ? owner.entries[victimId] : null;
                if (victim != null && !victim.HiddenByFog && victim.Transform != null && victim.Transform.gameObject.activeSelf)
                    owner.SpawnWc3ChestEffect(AbilityVisual.SealEHitChestEffect, hero, victimId, victim, 1.20f);
            }
        }
    }
}
