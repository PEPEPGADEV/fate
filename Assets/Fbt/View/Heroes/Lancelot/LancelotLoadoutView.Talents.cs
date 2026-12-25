using Fbt.Core;
using UnityEngine;
using static Fbt.View.UnitViews;

namespace Fbt.View
{
    // What the talents show: a closed circle, a skill that is ready again, the enemy thrown off the cables, what D is going to take.
    internal sealed partial class LancelotLoadoutView
    {
        // The cables let go of the thrown enemy after this part of the flight.
        const float ThrowHold = 0.35f;

        /// <summary>False when the cue is not one of these.</summary>
        bool TalentCue(UnitViews owner, Entry e, Unit unit, int cue, Vector3 at, Vector3 here, bool own)
        {
            switch (cue)
            {
                case LancelotCues.Mastered:
                    Fx(owner).Take(Hand(e, here), here + Vector3.up * 2.2f);
                    Fx(owner).Veins(here + Vector3.up * 1.2f, 18);
                    PlaySound(e, PickRandomNoRepeat(Clashes, ref lastClash), 0.7f);
                    return true;
                case LancelotCues.Unleashed:
                    Fx(owner).Shroud(here + Vector3.up);
                    Fx(owner).Veins(here + Vector3.up * 1.2f, 14);
                    PlaySound(e, PickRandomNoRepeat(Armor, ref lastArmor), 0.8f);
                    return true;
                case LancelotCues.Thrown:
                    cables.Grab();
                    PlayActionClipAt(e, unit, Hurl, HurlStart, HurlHit - HurlStart + 0.22f, 1.6f, -1f, fade: 0.04f);
                    Fx(owner).Yank(here, at);
                    PlaySound(e, LancelotStyles.WireYank, 0.9f);
                    if (own) FollowCamera.Shake(7f, 0.16f);
                    return true;
                default:
                    return false;
            }
        }

        static bool HoldsThrown(LancelotQ q) => !q.IsThrowing || q.SlamRemaining > LancelotTalents.PreyThrowTime * (1f - ThrowHold);

        // The slot of D tells beforehand which stolen weapon will come to his hand; a prop keeps the usual picture.
        static void ShowWhatDTakes(UnitViews owner, Simulation world, Unit unit)
        {
            var d = LancelotD.Of(unit);
            if (d == null || d.Weapon != LancelotWeapon.None || !unit.IsAlive) return;
            int from = -1;
            string loadout = null;
            if (d.WaitsOnBack(unit))
            {
                from = d.ReserveOwnerId;
                loadout = d.ReserveLoadout;
            }
            else if (d.CanTakeStolen(unit) && d.TakesStolen(world, unit, owner.Input != null && owner.Input.HasGroundCursor ? owner.Input.GroundCursor : unit.Position))
            {
                from = d.StolenOwnerId;
                loadout = d.StolenLoadout;
            }
            if (from >= 0) AbilityVisual.PreviewLancelotD(from, AbilityVisual.For(LancelotQ.Of(unit)?.TechniqueFor(loadout))?.Icon);
        }
    }
}
