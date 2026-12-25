using Fbt.Core;
using UnityEngine;
using static Fbt.View.UnitViews;

namespace Fbt.View
{
    // F: the fog that always hangs on him, and the empty armour that walks instead of him.
    internal sealed partial class LancelotLoadoutView
    {
        // Smoke only, his body stays solid (the user's word): thicker until the first damage, thin afterwards.
        const float VeilGap = 0.035f, MistGap = 0.11f;

        readonly LancelotHands doubleHands = new LancelotHands();
        readonly LancelotHeld doubleHeld = new LancelotHeld(), doubleTrophy = new LancelotHeld();
        float mistWait, doubleMist;

        void FogCue(UnitViews owner, Entry e, int cue, Vector3 at, bool own, bool seen)
        {
            var effects = Fx(owner);
            switch (cue)
            {
                // Only he sees the parting: for the others he simply walks on.
                case LancelotCues.Start when own:
                    effects.Shroud(e.Transform.position + Vector3.up);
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
            if (mist && visible && !unit.IsInvisible) Mist(owner, e.Transform, veiled ? VeilGap : MistGap, dt, ref mistWait);
            StepDoubleOf(owner, unit, mist, veiled, dt);
        }

        void Mist(UnitViews owner, Transform body, float gap, float dt, ref float wait)
        {
            for (wait -= dt; wait <= 0f; wait += gap)
            {
                var round = Random.insideUnitCircle * 0.42f;
                Fx(owner).Mist(body.position + new Vector3(round.x, Random.Range(0.1f, 1.75f), round.y), Random.Range(0.28f, 0.5f));
            }
        }

        // The double is drawn with his model but has no kit of its own, so what he carries is put into its hands from here.
        void StepDoubleOf(UnitViews owner, Unit unit, bool mist, bool veiled, float dt)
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
                doubleHands.Show(false, LancelotMadness.FormOf(unit) != null);
                if (!copy.Transform.gameObject.activeSelf || copy.HiddenByFog || copy.MeshHidden || FollowCamera.BlackBackdropActive) continue;
                if (mist) Mist(owner, copy.Transform, veiled ? VeilGap : MistGap, dt, ref doubleMist);
                var d = LancelotD.Of(unit);
                if (d == null) continue;
                if (LancelotArmory.IsGun(d.Weapon)) LancelotGunHold.DrawInHand(d.Weapon, doubleHands.Pole);
                LancelotHeld held = null;
                if (d.Weapon == LancelotWeapon.Club) (held = doubleHeld).Sync(owner.mapPropViews, d.Prop);
                else if (d.Weapon == LancelotWeapon.Trophy) (held = doubleTrophy).SyncTrophy(owner.GetUnitModelPrefab(d.TrophyOwnerId));
                if (held != null && held.TryPose(doubleHands.Pole, planted: false, out var center, out var rotation)) held.Draw(center, rotation);
            }
        }

        void ClearFog()
        {
            doubleHands.Clear();
            doubleHeld.Clear();
            doubleTrophy.Clear();
        }
    }
}