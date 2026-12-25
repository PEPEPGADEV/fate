using Fbt.Core;
using UnityEngine;
using static Fbt.View.UnitViews;

namespace Fbt.View
{
    // F: the fog that always hangs on him, and the empty armour that walks instead of him.
    internal sealed partial class LancelotLoadoutView
    {
        // Smoke only, his body stays solid (the user's word): thicker until the first damage, thin afterwards.
        const float VeilGap = 0.035f, MistGap = 0.11f, HideGap = 0.012f;

        // Hidden, he is the thickest smoke of all for those who still see him. Enemies are not drawn anything (Entry.HiddenByFog).
        public bool StaysSolidWhenInvisible => true;

        readonly LancelotHands doubleHands = new LancelotHands();
        readonly LancelotHeld doubleHeld = new LancelotHeld(), doubleTrophy = new LancelotHeld(), doubleSpare = new LancelotHeld();
        float mistWait, doubleMist, doubleVeins, doubleHaze, doubleSpareHaze, doubleGlow;

        void FogCue(UnitViews owner, Entry e, int cue, Vector3 at, bool own, bool seen)
        {
            var effects = OpenFx(owner);
            switch (cue)
            {
                // Only he sees the parting: for the others he simply walks on.
                case LancelotCues.Start when own:
                    Fx(owner).Shroud(e.Transform.position + Vector3.up);
                    PlaySound(e, LancelotStyles.FogPart, 0.9f);
                    break;
                case LancelotCues.Blast when seen || own:
                    effects.Shroud(at + Vector3.up);
                    effects.Slam(at, 1.1f);
                    // The enemy never hears F (the user's word), not even the double falling apart.
                    if (!own) break;
                    PlaySound(e, LancelotStyles.FogBurst, 0.9f);
                    FollowCamera.Shake(4f, 0.12f);
                    break;
                case LancelotCues.Faded when seen || own:
                    effects.Shroud(at + Vector3.up);
                    break;
            }
        }

        void StepFog(UnitViews owner, Entry e, Unit unit, float dt, bool visible)
        {
            var fog = LancelotFog.Of(unit);
            bool alive = unit != null && unit.IsAlive && fog != null;
            bool veiled = alive && unit.IsVeiled;
            bool mist = alive && fog.HidesHealthFromEnemies(unit);
            if (mist && visible) Mist(Fx(owner), e.Transform, unit.IsInvisible ? HideGap : veiled ? VeilGap : MistGap, dt, ref mistWait);
            StepDoubleOf(owner, e, unit, mist, veiled, dt);
        }

        static void Mist(LancelotFx effects, Transform body, float gap, float dt, ref float wait)
        {
            for (wait -= dt; wait <= 0f; wait += gap)
            {
                var round = Random.insideUnitCircle * 0.42f;
                effects.Mist(body.position + new Vector3(round.x, Random.Range(0.1f, 1.75f), round.y), Random.Range(0.28f, 0.5f));
            }
        }

        // The double is drawn with his model but has no kit of its own, so what he carries is put into its hands from here.
        // Its smoke goes to the open layer: while he is invisible his own is not drawn for enemies, and a clean double would give him away.
        void StepDoubleOf(UnitViews owner, Entry e, Unit unit, bool mist, bool veiled, float dt)
        {
            if (unit == null || drawn == null) return;
            for (int i = 0; i < drawn.Units.Count; i++)
            {
                var other = drawn.Units[i];
                if (other.Kind != UnitKind.Decoy || other.Loadout != Loadouts.HeroDecoy || !other.IsAlive || drawn.GetMasterTargetHero(other) != unit) continue;
                if ((uint)other.Id >= (uint)owner.entries.Count) continue;
                var copy = owner.entries[other.Id];
                if (copy?.Transform == null || copy.Animation == null) continue;
                doubleHands.Bind(copy.Animation.transform);
                var d = LancelotD.Of(unit);
                LancelotHeld held = null;
                if (d?.Weapon == LancelotWeapon.Club) (held = doubleHeld).Sync(owner.mapPropViews, d.Prop);
                else if (d?.Weapon == LancelotWeapon.Trophy) (held = doubleTrophy).SyncTrophy(owner.GetUnitModelPrefab(d.TrophyOwnerId));
                // The same stand-ins as in his own hands.
                doubleHands.Show(held == doubleHeld && held != null && !held.IsKnown, held == doubleTrophy && held != null && !held.IsKnown && stolenShape < 0 || LancelotMadness.FormOf(unit) != null);
                if (!copy.Transform.gameObject.activeSelf || copy.HiddenByFog || copy.MeshHidden || FollowCamera.BlackBackdropActive) continue;
                var effects = OpenFx(owner);
                if (mist) Mist(effects, copy.Transform, veiled ? VeilGap : MistGap, dt, ref doubleMist);
                if (d == null) continue;
                if (d.HasReserve)
                {
                    // Over its shoulders like over his: the same place in the space of the body.
                    var place = Quaternion.Inverse(e.Transform.rotation) * (cables.SparePlace(e.Transform) - e.Transform.position);
                    doubleSpare.SyncTrophy(owner.GetUnitModelPrefab(d.ReserveOwnerId));
                    DrawSpare(effects, doubleSpare, copy.Transform.position + copy.Transform.rotation * place, copy.Transform, d.WaitsOnBack(unit), dt, ref doubleSpareHaze, ref doubleGlow);
                }
                if (d.Weapon == LancelotWeapon.None) continue;
                if (LancelotArmory.IsGun(d.Weapon)) LancelotGunHold.DrawInHand(d.Weapon, doubleHands.Pole);
                bool posed = false;
                if (held != null && held.TryPose(doubleHands.Pole, planted: false, out var center, out var rotation))
                {
                    held.Draw(center, rotation);
                    posed = true;
                }
                var hand = doubleHands.Grip != null ? doubleHands.Grip.position : copy.Transform.position + Vector3.up;
                WeaponSmoke(effects, posed ? held : null, hand, d, dt, ref doubleVeins, ref doubleHaze);
                if (posed || d.Weapon == LancelotWeapon.Club) continue;
                for (doubleHaze -= dt; doubleHaze <= 0f; doubleHaze += HandHazeGap) effects.Haze(Random.value < 0.5f && stolenShape >= 0 && doubleHands.Other != null ? doubleHands.Other.position : hand, 0.16f);
            }
        }

        void ClearFog()
        {
            doubleHands.Clear();
            doubleHeld.Clear();
            doubleTrophy.Clear();
            doubleSpare.Clear();
        }
    }
}