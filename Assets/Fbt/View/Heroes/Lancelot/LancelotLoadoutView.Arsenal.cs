using Fbt.Core;
using UnityEngine;
using static Fbt.View.UnitViews;

namespace Fbt.View
{
    // The cables as a weapon (bare Q, D with full hands, the spare trophy on the back), E by the kind of the weapon, what R leaves in the body.
    internal sealed partial class LancelotLoadoutView
    {
        const float EchoAfter = 0.28f, SlideAim = 0.2f, SpareHazeGap = 0.05f, SpareGlowGap = 0.006f, RaiseHeight = 2.7f, ChestLift = 1.1f;

        readonly LancelotHeld spare = new LancelotHeld();
        // The double that stays at the hit place for the second blow.
        readonly LancelotDouble echo = new LancelotDouble();
        // The shadow that waits where E began.
        readonly LancelotShade homeShade = new LancelotShade();
        Vector3 echoAt, vanishFrom;
        Quaternion echoTurn = Quaternion.identity, homeTurn = Quaternion.identity;
        float echoAge = float.PositiveInfinity, echoDelay, echoHaze, vanishLeft, spareHaze, spareGlow;

        /// <summary>The end of the cables that fly out with bare Q.</summary>
        internal void FlyCables(Vector3 position) => cables.Fly(position);

        void ClearArsenal()
        {
            echo.Clear();
            spare.Clear();
            homeShade.Clear();
            echoAge = float.PositiveInfinity;
            vanishLeft = 0f;
        }

        /// <summary>The windup of a new move. False when it is not one of these.</summary>
        bool WindUp(UnitViews owner, Entry e, Unit unit, Ability ability, float cast)
        {
            switch (ability)
            {
                case LancelotHurl _ when LancelotD.Of(unit)?.Weapon == LancelotWeapon.Club: Pose(Hurl, HurlStart, HurlHit, cast, 0.20f); return true;
                case LancelotHurl _: Pose(Reach, ReachStart, ReachEnd, cast, 0.15f); return true;
                case LancelotReelIn _: return true; // instant, its cue brings the pose
                case LancelotKnifeStep knife:
                    if (!knife.AwaitsSecondPress(unit)) Pose(Cut, CutStart, CutReady, cast, 0.08f);
                    return true;
                case LancelotHeavySlam slam:
                    if (slam.AwaitsSecondPress(unit)) return true;
                    // Raised over the cast, down on the ground together with the end of the step.
                    float step = Mathf.Clamp(System.Numerics.Vector2.Distance(unit.Position, unit.CastTarget.Point), slam.MinDistance, slam.Distance) / slam.Speed;
                    PlayActionClipAt(e, unit, Cut, SmashStart, cast + step + 0.34f, (SmashHit - SmashStart) / (cast + step), -1f, fade: 0.05f);
                    return true;
                case LancelotReel reel:
                    Pose(Hurl, HurlStart, HurlHit, cast, 0.12f);
                    var toPoint = WorldScale.ToWorld(unit.CastTarget.Point) - e.Transform.position;
                    toPoint.y = 0f;
                    var way = toPoint.sqrMagnitude > 1e-4f ? toPoint.normalized : e.Transform.forward;
                    float length = Mathf.Clamp(toPoint.magnitude, reel.MinDistance * WorldScale.MetersPerUnit, reel.Distance * WorldScale.MetersPerUnit);
                    line.Anchor(owner.GetUnitModelPrefab(LancelotD.Of(unit)?.TrophyOwnerId ?? -1), e.Transform.position + way * length + Vector3.up * ChestLift, cast);
                    return true;
                case LancelotRam _: Pose(Sweep, SweepStart - 0.15f, SweepStart, cast, 0.05f); return true;
                case LancelotSlideShot slide:
                    Pose(Cut, AimStart, AimEnd, cast, 0.05f);
                    aimLeft = cast + slide.Distance / slide.Speed + SlideAim;
                    return true;
                case LancelotDoubleRush _: Pose(Lash, LashStart, LashHit, cast, 0.20f); return true;
                case LancelotTrophyCut cut when cut.AwaitsSecondPress(unit): return true;
                default: return false;
            }

            void Pose(string clip, float from, float hit, float seconds, float after) =>
                PlayActionClipAt(e, unit, clip, from, seconds + after, (hit - from) / seconds, -1f, fade: 0.04f);
        }

        /// <summary>The first blow of a new move.</summary>
        bool StartMove(UnitViews owner, Entry e, Unit unit, Ability ability, Vector3 here, Quaternion facing, bool own, LancelotStyles.Style style, in LancelotFx.Look look)
        {
            const float Metre = WorldScale.MetersPerUnit;
            switch (ability)
            {
                case LancelotQ _:
                    Fx(owner).Release(here + Vector3.up * 1.4f, facing);
                    PlaySound(e, PickRandomNoRepeat(Armor, ref lastArmor), 0.9f);
                    PlaySwing(e, style);
                    return true;
                case LancelotHurl _ when cables.IsReaching: // the old prop has left his hand, the next one is on its way there
                    cables.Haul();
                    Fx(owner).Release(Hand(e, here), facing);
                    PlayStrong(e, style);
                    Shout(e);
                    if (own) FollowCamera.Shake(5f, 0.12f);
                    return true;
                case LancelotHurl _:
                    cables.Fling(facing * Vector3.forward);
                    Fx(owner).Release(here + Vector3.up * RaiseHeight, facing);
                    PlayStrong(e, style);
                    Shout(e);
                    if (own) FollowCamera.Shake(5f, 0.12f);
                    return true;
                case LancelotTrophyCut cut when LancelotD.PerkOf(unit) == LancelotPerk.Vanish:
                    // Nothing is seen of him on the way; the cut is drawn at the end of it.
                    vanishLeft = cut.Distance / cut.Speed;
                    vanishFrom = here;
                    Fx(owner).Shroud(here + Vector3.up);
                    PlayActionClipAt(e, unit, Cut, CutReady, vanishLeft + 0.30f, 1f, -1f, fade: 0f);
                    PlaySound(e, LancelotStyles.Vanish, 0.85f);
                    return true;
                case LancelotTrophyCut cut when cut.AwaitsSecondPress(unit):
                    homeTurn = facing;
                    homeShade.Prepare(owner, e, unit, owner.GetUnitModelPrefab(LancelotD.Of(unit)?.TrophyOwnerId ?? -1));
                    Fx(owner).Shroud(here + Vector3.up);
                    PlaySound(e, LancelotStyles.ShadowRun, 0.6f);
                    return false; // and the usual cut
                case LancelotKnifeStep knife:
                    StepCut(owner, e, unit, Cut, CutReady, knife.Distance, knife.Speed, here, facing, look);
                    PlaySwing(e, style);
                    return true;
                case LancelotHeavySlam _:
                    PlaySwing(e, style);
                    return true;
                case LancelotRam ram:
                    float run = ram.Distance / ram.Speed;
                    PlayActionClipAt(e, unit, Rush, 0f, run + 0.12f, 1.2f, -1f, fade: 0.03f);
                    Fx(owner).Lance(here, facing, ram.Distance * Metre, run, bolt: false, followsHero: true, look);
                    PlayStrong(e, style);
                    if (own) FollowCamera.Shake(6f, 0.14f);
                    return true;
                case LancelotSlideShot _:
                    shotAt = Muzzle(here, facing);
                    shotTime = 0f;
                    Fx(owner).MuzzleFlash(shotAt, facing);
                    PlayActionClipAt(e, unit, Cut, AimEnd, aimLeft, AimRate, -1f, fade: 0f);
                    PlaySound(e, PickRandomNoRepeat(LancelotStyles.Shots, ref lastShot), 0.95f);
                    if (own) FollowCamera.Shake(6f, 0.12f);
                    return true;
                case LancelotDoubleRush rush:
                    StepCut(owner, e, unit, Rush, 0f, rush.Distance, rush.Speed, here, facing, look);
                    PlaySwing(e, style);
                    return true;
                default:
                    return false;
            }
        }

        void StepCut(UnitViews owner, Entry e, Unit unit, string clip, float from, float distance, float speed, Vector3 here, Quaternion facing, in LancelotFx.Look look)
        {
            PlayActionClipAt(e, unit, clip, from, distance / speed + 0.22f, 1.2f, -1f, fade: 0.02f);
            Fx(owner).Lance(here, facing, distance * WorldScale.MetersPerUnit, distance / speed, bolt: false, followsHero: true, look);
        }

        /// <summary>The second half of a new move.</summary>
        bool SecondMove(UnitViews owner, Entry e, Unit unit, Ability ability, Vector3 at, Vector3 here, Quaternion facing, bool own, LancelotStyles.Style style, in LancelotFx.Look look)
        {
            const float Metre = WorldScale.MetersPerUnit;
            switch (ability)
            {
                case LancelotQ q:
                    // Caught: over the head and down, the blow of the clip meets the slam.
                    float left = Mathf.Max(0.08f, q.SlamRemaining);
                    cables.Grab();
                    PlayActionClipAt(e, unit, Cut, SmashStart, left + 0.34f, (SmashHit - SmashStart) / left, -1f, fade: 0.05f);
                    Fx(owner).Yank(at, here);
                    PlaySound(e, LancelotStyles.WireYank, 0.8f);
                    if (own) FollowCamera.Shake(5f, 0.12f);
                    return true;
                case LancelotTrophyCut _:
                    homeShade.Hide();
                    PlayActionClipAt(e, unit, Cut, CutReady, 0.26f, 0.6f, -1f, fade: 0f);
                    Fx(owner).Shroud(here + Vector3.up);
                    PlaySound(e, LancelotStyles.ShadowOut, 0.8f);
                    return true;
                case LancelotKnifeStep knife:
                    StepCut(owner, e, unit, Sweep, SweepStart, knife.Distance, knife.Speed, here, facing, look);
                    PlayStrong(e, style);
                    if (own) FollowCamera.Shake(5f, 0.12f);
                    return true;
                case LancelotHeavySlam slam:
                    beatShown = true;
                    Fx(owner).Sweep(here, facing, slam.SlamRadius * Metre, 360f, -1, heavy: true, look);
                    Fx(owner).Slam(here, slam.SlamRadius * Metre);
                    PlaySound(e, LancelotStyles.BeatHit, 0.8f);
                    PlayStrong(e, style);
                    if (own) FollowCamera.Shake(11f, 0.2f);
                    return true;
                case LancelotReel reel:
                    line.Anchor(null, at + Vector3.up * ChestLift, 0f);
                    FlyTo(owner, e, unit, here, facing, Vector3.Distance(here, at), reel.Speed * Metre, look);
                    if (own) FollowCamera.Shake(7f, 0.16f);
                    return true;
                case LancelotReelIn reelIn:
                    FlyTo(owner, e, unit, here, facing, Vector3.Distance(here, at), reelIn.Speed * Metre, look);
                    return true;
                case LancelotR _:
                    Fx(owner).Yank(at, here);
                    PlaySound(e, LancelotStyles.WireYank, 0.8f);
                    if (own) FollowCamera.Shake(6f, 0.14f);
                    return true;
                case LancelotDoubleRush rush:
                    Fx(owner).Slam(at, rush.EchoRadius * Metre * 0.8f);
                    PlayStrong(e, style);
                    if (own) FollowCamera.Shake(8f, 0.16f);
                    return true;
                default:
                    return false;
            }
        }

        void FlyTo(UnitViews owner, Entry e, Unit unit, Vector3 here, Quaternion facing, float length, float speed, in LancelotFx.Look look)
        {
            float flight = length / Mathf.Max(1f, speed);
            PlayActionClipAt(e, unit, Rush, 0f, flight + 0.12f, FlyRate, -1f, fade: 0.03f);
            Fx(owner).Lance(here, facing, length, flight, bolt: false, followsHero: true, look);
            PlaySound(e, LancelotStyles.HarpoonFly, 0.8f);
        }

        // D with full hands: the prop is already torn out, the cables swing it over his head for the whole cast.
        void LiftProp(UnitViews owner, Entry e, Unit unit, LancelotHurl hurl, Vector3 at)
        {
            PropShape shape = default;
            var center = at + Vector3.up * 0.6f;
            var rotation = Quaternion.identity;
            if (!hurl.Prop.IsNone)
            {
                owner.mapPropViews.TryGetPropShape(hurl.Prop.Id, hurl.Prop.Kind, hurl.Prop.SnowThemed, out shape);
                if (owner.mapPropViews.TryGetPropPose(hurl.Prop.Id, out var standing, out var turned))
                {
                    center = standing;
                    rotation = turned;
                }
            }
            if (LancelotD.Of(unit)?.Weapon == LancelotWeapon.Trophy) cables.Lift(center, rotation, shape, hurl.CastTimeFor(unit));
            else cables.Reach(center, rotation, shape, hurl.CastTimeFor(unit));
            Fx(owner).Slam(at, 0.6f);
            PlaySound(e, PickRandomNoRepeat(Armor, ref lastArmor), 0.9f);
        }

        /// <summary>What a hit of the new moves adds to the common blow.</summary>
        void HitMove(UnitViews owner, Entry e, Unit unit, Ability ability, Vector3 at, Vector3 direction)
        {
            switch (ability)
            {
                case LancelotDoubleRush rush when rush.EchoRemaining > 0f:
                    echo.Prepare(owner.GetUnitModelPrefab(LancelotD.Of(unit)?.TrophyOwnerId ?? -1), owner.transform, e.Transform.gameObject.layer);
                    TakeOffDouble(owner);
                    echoAge = 0f;
                    echoDelay = Mathf.Max(0.05f, rush.EchoRemaining);
                    echoTurn = Quaternion.LookRotation(-direction);
                    echoAt = at + direction * 0.95f;
                    Fx(owner).Shroud(echoAt + Vector3.up);
                    break;
                case LancelotRam _: Fx(owner).Slam(at, 0.7f); break;
                case LancelotR r when r.FlyingWeapon == LancelotWeapon.Trophy && r.FlyingKind == LancelotTrophyKind.Line:
                    line.Embed(owner.GetUnitModelPrefab(r.FlyingTrophyOwnerId), VictimAt(drawn, unit, at), direction, r.LineSlowDuration);
                    PlaySound(e, LancelotStyles.HarpoonPlant, 0.8f);
                    break;
            }
        }

        /// <summary>The end of a thrown weapon that strikes everyone around.</summary>
        void ShowThrowBlast(UnitViews owner, Entry e, Unit unit, LancelotR r, Vector3 at)
        {
            const float Metre = WorldScale.MetersPerUnit;
            if (r.FlyingWeapon == LancelotWeapon.Rifle)
            {
                OpenFx(owner).Blast(at, r.RifleBlastRadius * Metre);
                LancelotMarks.Sound(owner, e, at, LancelotStyles.RifleBlast, 1f);
                return;
            }
            if (r.FlyingWeapon == LancelotWeapon.Trophy && r.FlyingKind != LancelotTrophyKind.Heavy)
            {
                marks.Blast(owner, e, at, r.BlastRadius * Metre);
                return;
            }
            bool club = r.FlyingWeapon == LancelotWeapon.Club;
            OpenFx(owner).Slam(at, (club ? LancelotD.Of(unit)?.StatsOf(r.FlyingProp.Kind).SplashRadius ?? 180f : r.HeavySplash) * Metre);
            if (club) OpenFx(owner).Crumble(at + Vector3.up);
            LancelotMarks.Sound(owner, e, at, PickRandomNoRepeat(Heavy, ref lastHeavy), 0.9f);
        }

        // Height of the arc of a caught one, like the drawing of the unit itself. One who is out of sight is not followed.
        Vector3 PlaceOf(UnitViews owner, int unitId, Vector3 otherwise)
        {
            var other = drawn?.GetUnit(unitId);
            return other == null || !IsUnitVisibleInView(drawn, other, owner.ActiveOwnUnit) ? otherwise : WorldScale.ToWorld(other.Position) + Vector3.up * (ChestLift + (other.Knockback?.CurrentHeight ?? 0f) * WorldScale.MetersPerUnit);
        }

        static Ability DashOf(Unit unit) => unit?.Dash != null && unit.Dash.AbilityIndex >= 0 && unit.Dash.AbilityIndex < unit.Abilities.Count ? unit.Abilities[unit.Dash.AbilityIndex] : null;

        // Before the cables are shaped: where they reach to this frame.
        void AimCables(UnitViews owner, Unit unit, Entry e, LancelotD d)
        {
            var q = LancelotQ.Of(unit);
            if (cables.IsGrabbing)
            {
                if (q != null && q.IsHolding && HoldsThrown(q)) cables.Follow(PlaceOf(owner, q.VictimId, cables.Target));
                else if (LancelotE.Of(unit) is LancelotE lunge && lunge.IsDragging) cables.Follow(PlaceOf(owner, lunge.VictimId, cables.Target));
                else if (LancelotShackle.HoldOf(unit) is LancelotShackleModifier hold) cables.Follow(PlaceOf(owner, hold.Parent.Id, cables.Target));
                else cables.Release();
            }
            var body = e.Transform;
            cables.Raise(body.position + Vector3.up * RaiseHeight + body.forward * 0.2f, body.rotation);
            cables.Carries = unit != null && unit.IsAlive && d != null && d.HasReserve;
        }

        void StepArsenal(UnitViews owner, Entry e, Unit unit, LancelotD d, float dt, bool visible)
        {
            var body = e.Transform;
            StepSpare(owner, body, d, dt, visible && unit.IsAlive, d != null && d.WaitsOnBack(unit));

            if (echoAge < echoDelay + EchoAfter && unit != null && unit.IsAlive)
            {
                echoAge += dt;
                if (LancelotDouble.MovesOf(echo.Model) is LancelotDouble.Moves moves && echoAge < echoDelay + EchoAfter)
                {
                    float share = Mathf.Clamp01(echoAge / echoDelay);
                    bool seen = owner.IsPointVisible(new System.Numerics.Vector2(echoAt.x, echoAt.z) / WorldScale.MetersPerUnit) && !FollowCamera.BlackBackdropActive;
                    echo.Stand(moves.Strike.Clip, Mathf.Lerp(moves.Strike.From, moves.Strike.Hit, share * share) + Mathf.Max(0f, echoAge - echoDelay) * 0.4f, echoAt, echoTurn, seen);
                    if (seen)
                        for (echoHaze -= dt; echoHaze <= 0f; echoHaze += DragGap) OpenFx(owner).Haze(echo.RandomPoint(), 0.24f);
                }
                else
                {
                    echo.TakeOff();
                    echoAge = float.PositiveInfinity;
                    if (owner.IsPointVisible(new System.Numerics.Vector2(echoAt.x, echoAt.z) / WorldScale.MetersPerUnit)) OpenFx(owner).Shroud(echoAt + Vector3.up);
                }
            }

            if (vanishLeft > 0f)
            {
                vanishLeft -= dt;
                if (vanishLeft <= 0f || DashOf(unit) == null && vanishLeft < 0.1f)
                {
                    vanishLeft = 0f;
                    var way = body.position - vanishFrom;
                    way.y = 0f;
                    if (visible && way.sqrMagnitude > 0.2f)
                    {
                        Fx(owner).Lance(vanishFrom, Quaternion.LookRotation(way), way.magnitude, 0.06f, bolt: false, followsHero: false, LookOf(StyleOf(owner, unit, null)));
                        Fx(owner).Shroud(body.position + Vector3.up);
                    }
                }
            }

            var dash = DashOf(unit);
            if (visible && (dash is LancelotRam || dash is LancelotSlideShot))
                DragDust(owner, body.position, dash is LancelotRam ? body.forward : Flat(WorldScale.ToWorld(unit.Dash.Destination) - body.position, body.forward), dt);

            var cut = unit?.FindAbility<LancelotTrophyCut>();
            bool waits = cut != null && unit.IsAlive && cut.AwaitsSecondPress(unit);
            var origin = waits ? WorldScale.ToWorld(cut.Origin) : Vector3.zero;
            if (waits && !homeShade.IsOut)
            {
                homeTurn = body.rotation;
                homeShade.Prepare(owner, e, unit, owner.GetUnitModelPrefab(d?.TrophyOwnerId ?? -1));
            }
            homeShade.Step(waits, origin, origin, homeTurn, 1f, dt, waits && owner.IsPointVisible(cut.Origin) && !FollowCamera.BlackBackdropActive, OpenFx(owner));

            var r = LancelotR.Of(unit);
            if (line.IsEmbedded && r != null && r.FlyingPerk == LancelotPerk.ReelIn && r.HookRemaining <= 0f && !(dash is LancelotReelIn)) line.Unembed(Fx(owner));
        }

        static Vector3 Flat(Vector3 v, Vector3 otherwise)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-4f ? v.normalized : otherwise;
        }

        // The trophy that waits: the lower cables hold it over his shoulders, flat to the camera, until it comes to his hand.
        void StepSpare(UnitViews owner, Transform body, LancelotD d, float dt, bool visible, bool calls)
        {
            if (d == null || !d.HasReserve)
            {
                spare.Clear();
                return;
            }
            spare.SyncTrophy(owner.GetUnitModelPrefab(d.ReserveOwnerId));
            var middle = cables.SparePlace(body);
            if (visible) DrawSpare(Fx(owner), spare, middle, body, calls, dt, ref spareHaze, ref spareGlow);
        }

        static void DrawSpare(LancelotFx effects, LancelotHeld what, Vector3 middle, Transform body, bool calls, float dt, ref float haze, ref float glow)
        {
            if (what.IsKnown)
                what.DrawAcross(middle, (body.right + Vector3.up * (Mathf.Sin(Time.time * 2.1f) * 0.08f)).normalized, -body.forward);
            for (haze -= dt; haze <= 0f; haze += SpareHazeGap)
            {
                var puff = what.IsKnown ? what.PointAlong(Random.value) : middle;
                effects.Haze(puff, what.IsKnown ? 0.12f : 0.34f);
                if (Random.value < 0.35f) effects.Veins(puff, 1);
            }
            // D can take it right now: red light runs along it.
            if (!calls) return;
            for (glow -= dt; glow <= 0f; glow += SpareGlowGap)
                effects.Ember(what.IsKnown ? what.PointAlong(Random.value) : middle + Random.insideUnitSphere * 0.25f, 0.09f);
        }
    }
}