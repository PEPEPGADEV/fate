using Fbt.Core;
using UnityEngine;
using static Fbt.View.UnitViews;

namespace Fbt.View
{
    /// <summary>
    /// Lancelot: clips of FGO Arcade timed to the kit's blows, the weapon in hand, effects and sounds.
    /// Clip times below are the moments of the blow inside each clip, in seconds.
    /// </summary>
    // shortcut: bare hands have no clips of their own and use the nearest poses of the armed ones.
    internal sealed partial class LancelotLoadoutView : IUnitLoadoutView
    {
        const string Lash = "atk_a01", Sweep = "atk_a02", Leap = "atk_b01", Cut = "atk_q02", Rise = "atk_q01", Hurl = "atk_ex01",
            Vault = "atk_sp01", Pounce = "atk_b02", Draw = "noble_st", Reach = "skill", Rush = "spell_one", GuardPose = "guard", OpenPose = "guard_break";
        // The speed at which the feet of the run clip stay on the ground.
        const float WalkClipSpeed = 395f;
        const float LashStart = 0.10f, LashHit = 0.39f, SweepStart = 0.40f, SweepHit = 0.65f, RiseStart = 0.32f, RiseHit = 0.58f, ThrustStart = 0.18f, ThrustHit = 0.42f,
            CutStart = 0.08f, CutReady = 0.25f, HurlStart = 0.25f, HurlHit = 0.42f, HurlLast = 0.75f, HurlFlurry = 0.30f, LeapUp = 0.40f, LeapFly = 0.22f, SmashStart = 0.34f, SmashHit = 0.57f, LeapCrouch = 0.18f, PounceStart = 0.50f,
            VaultJump = 0.74f, VaultLand = 1.67f, ReachStart = 0.20f, ReachEnd = 0.50f, DrawStart = 0.35f;
        const float HurtGap = 3.5f, HurtShare = 0.03f, VeinGap = 0.12f;
        // Metres of a stolen weapon covered by one puff of smoke a second.
        const float HazeSpacing = 0.035f, DragGap = 1f / 60f;
        // Metres of flight for one puff behind a thrown one; a longer step is a new throw, not a flight.
        const float TrailSpacing = 0.09f, TrailBreak = 3f;
        // Seconds a stolen shape stays on him after the blow, and seconds between puffs of smoke on it and on bare hands.
        const float ShapeAfter = 0.32f, ShapeHazeGap = 0.022f, HandHazeGap = 0.07f;

        const string Sfx = "Lancelot/Sfx/", Voice = "Lancelot/Voice/";
        static readonly string[] Clashes = { Sfx + "clash_1", Sfx + "clash_2", Sfx + "clash_3" };
        static readonly string[] Heavy = { Sfx + "heavy_hit_1", Sfx + "heavy_hit_2" };
        static readonly string[] Armor = { Sfx + "armor_1", Sfx + "armor_2", Sfx + "armor_3", Sfx + "armor_4", Sfx + "armor_5", Sfx + "armor_6", Sfx + "armor_7", Sfx + "armor_8" };
        static readonly string[] Shouts = { Voice + "attack_1", Voice + "attack_2", Voice + "throw_1", Voice + "throw_2", Voice + "throw_3", Voice + "throw_4" };
        static readonly string[] Growls = { Voice + "growl_1", Voice + "growl_2" };
        static readonly string[] Hurts = new string[17];

        static LancelotLoadoutView()
        {
            for (int i = 0; i < Hurts.Length; i++) Hurts[i] = Voice + "hurt_" + (i + 1);
        }

        readonly LancelotHands hands = new LancelotHands();
        readonly LancelotCables cables = new LancelotCables();
        readonly LancelotHeld club = new LancelotHeld(), trophy = new LancelotHeld();
        readonly LancelotDouble twin = new LancelotDouble();
        readonly LancelotMarks marks = new LancelotMarks();
        readonly LancelotShade shade = new LancelotShade();
        LancelotFx fx;
        int lastSwing = -1, lastHit = -1, lastClash = -1, lastHeavy = -1, lastArmor = -1, lastShout = -1, lastGrowl = -1, lastHurt = -1;
        float hurtWait, veinWait, hazeWait, dragWait, seenHealth = -1f;
        bool seenAlive = true, swingsBat, meshOff;
        LancelotStyles.Style warm;
        // Blows of the drag already seen, 0 when it is over.
        int dragHit;
        // Blows of the series already shown: cuts of the web, or cuts with a step.
        int seriesShown;
        bool beatShown;
        // Whose shape is in his bare hands, or -1.
        int stolenShape = -1;
        string stolenLoadout;
        Vector3 trailAt;
        float trailTime = float.PositiveInfinity;

        LancelotFx Fx(UnitViews owner) => fx ??= new LancelotFx(owner.transform);

        /// <summary>For things that live away from him (bullets, blasts, the double): seen even when he is not.</summary>
        LancelotFx OpenFx(UnitViews owner) => marks.Fx(owner);

        /// <summary>The black smoke a stolen weapon leaves behind in flight. Drawn with his other effects, so it is not seen while he himself is in the fog.</summary>
        internal void TrailThrown(UnitViews owner, Vector3 position, float elapsed)
        {
            var step = position - trailAt;
            float length = step.magnitude;
            if (elapsed < trailTime || length > TrailBreak) trailAt = position;
            else if (length >= TrailSpacing)
            {
                var stride = step * (TrailSpacing / length);
                for (; length >= TrailSpacing; length -= TrailSpacing)
                    Fx(owner).Haze(trailAt += stride, Random.Range(0.22f, 0.36f));
            }
            trailTime = elapsed;
        }

        /// <summary>The stolen shape itself in flight. False when the thrown thing is a weapon.</summary>
        internal bool FlyDouble(GameObject model, Vector3 position, Quaternion rotation) => twin.Fly(model, position, rotation);

        public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
        {
            seenHealth = unit?.Health ?? -1f;
            seenAlive = unit == null || unit.IsAlive;
            if (!resetActive) return;
            fx?.Clear();
            marks.Clear();
            cables.Finish();
            twin.TakeOff();
            shade.Hide();
            line.Clear();
            homeShade.Hide();
            echo.TakeOff();
            echoAge = float.PositiveInfinity;
            vanishLeft = 0f;
        }

        public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
        {
            twin.Clear();
            ClearArsenal();
            shade.Clear();
            line.Clear();
            stolenShape = -1;
            meshOff = false;
            StopMusic(e);
            fx?.Dispose();
            fx = null;
            marks.Dispose();
            hands.Clear();
            cables.Clear();
            club.Clear();
            trophy.Clear();
            gun.Clear();
            ClearFog();
            seenHealth = -1f;
        }

        // ------------------------------------------------------------------ clips

        public string ResolveIdleClip(Simulation world, Unit unit, Animation anim) =>
            unit != null && unit.IsStunned ? "stun" : "stand";

        public string ResolveWalkClip(Simulation world, Unit unit, Animation anim, out float speedMult)
        {
            speedMult = Mathf.Clamp((unit?.CurrentMoveSpeed ?? WalkClipSpeed) / WalkClipSpeed, 0.6f, 1.7f);
            return "walk";
        }

        public bool SnapsTurn(Unit unit) => unit.Dash != null || unit.Casting is LancelotThunder;

        public bool TryResolveBasicAttackAnim(Unit unit, Animation anim, bool toggle, out string clip, out float rate, out float duration)
        {
            bool sword = LancelotD.Of(unit)?.Weapon == LancelotWeapon.Trophy && stolenShape < 0 || LancelotMadness.FormOf(unit) != null;
            if (LancelotArmory.Of(unit)?.IsRangedBasicAttackActive(unit) == true)
            {
                clip = "stand"; // the arms fire by themselves
                rate = 1f;
                duration = 0.3f;
                return true;
            }
            clip = toggle ? Lash : sword ? Cut : Sweep;
            rate = 1.25f;
            duration = 0.72f;
            return true;
        }

        public void OnCastStart(UnitViews owner, Entry e, Unit unit, int abilityIndex, bool hidden)
        {
            if (hidden || abilityIndex < 0 || abilityIndex >= unit.Abilities.Count) return;
            var ability = unit.Abilities[abilityIndex];
            float cast = Mathf.Max(0.05f, ability.CastTimeFor(unit));
            swingsBat = ability is LancelotHomeRun;
            if (!WindUpGun(owner, e, unit, ability, cast) && !WindUpMadness(owner, e, unit, ability, cast) && !WindUp(owner, e, unit, ability, cast)) switch (ability)
            {
                case LancelotQ _: Blow(Lash, LashStart, LashHit, 0.25f); break;
                case LancelotE _: Blow(Leap, 0f, LeapCrouch, 0.05f); break;
                case LancelotD _: Blow(Reach, ReachStart, ReachEnd, 0.10f); break;
                case LancelotClubSweep _: Blow(Sweep, SweepStart, SweepHit, 0.32f); break;
                case LancelotHomeRun _: Blow(Rise, RiseStart, RiseHit, 0.32f); break;
                case LancelotThrust _: Blow(Rise, ThrustStart, ThrustHit, 0.16f); break;
                // The first press only sends the shadow, the second one is the cut he makes as he comes out of it.
                case LancelotShadow shadow when shadow.AwaitsSecondPress(unit): Blow(Sweep, SweepStart, SweepHit, 0.34f); break;
                case LancelotShadow _:
                    shade.Prepare(owner, e, unit, owner.GetUnitModelPrefab(LancelotD.Of(unit)?.TrophyOwnerId ?? -1));
                    Blow(Lash, LashStart, LashHit, 0.25f);
                    break;
                case LancelotAmbush _: Blow(Reach, 0f, ReachStart, 0.05f); break;
                case LancelotWeb _: Blow(Leap, 0f, LeapCrouch, 0.05f); break;
                case LancelotPass _: Blow(Cut, CutStart, CutReady, 0.1f); break;
                case LancelotHarpoon harpoon when !harpoon.AwaitsSecondPress(unit): Blow(Hurl, HurlStart, HurlHit, 0.30f); break;
                case LancelotWire wire when !wire.AwaitsSecondPress(unit): Blow(Lash, LashStart, LashHit, 0.25f); break;
                case LancelotHarpoon _:
                case LancelotWire _: break; // the second press is instant, its cue brings the pose
                case LancelotRicochet _:
                    Blow(Cut, AimStart, AimEnd, 0.05f);
                    aimLeft = cast + AimAfter;
                    break;
                case LancelotTriple _:
                    seriesShown = 0;
                    Blow(Sweep, SweepStart, SweepHit, 0.12f);
                    break;
                // Under the stolen shape his own body only keeps the time; it is seen when the shape is not there.
                case LancelotTechnique _ when !(ability is LancelotThunder): Blow(Lash, LashStart, LashHit, 0.20f); break;
                // A full circle: two turns inside the cast, thrown on the last one.
                case LancelotR _ when LancelotR.ClosesCircle(unit): Blow(Hurl, 0f, HurlLast, 0.25f); break;
                case LancelotR _: Blow(Hurl, HurlStart, HurlHit, 0.25f); break;
                case LancelotTrophyCut _: Blow(Cut, CutStart, CutReady, 0.1f); break;
                // The clip reaches the levelled stance at once and stays in it for the whole charge.
                case LancelotThunder _: PlayActionClipAt(e, unit, Draw, DrawStart, cast + 0.1f, 1f, -1f, fade: 0.08f); break;
                // The pole goes into the ground with the cast, he turns over it and lands with the dash. A short jump starts later in the clip.
                case LancelotClubVault vault:
                    float flight = cast + vault.FlightFor(unit, unit.CastTarget.Point) / Mathf.Max(1f, vault.Speed);
                    float vaultRate = Mathf.Clamp((VaultLand - VaultJump) / flight, 1.5f, 2.2f);
                    PlayActionClipAt(e, unit, Vault, VaultLand - vaultRate * flight, flight + 0.25f, vaultRate, -1f, fade: 0.05f);
                    break;
            }

            if (ability is LancelotWeaponAbility && LancelotD.Of(unit)?.Weapon == LancelotWeapon.Trophy && !IsSecondOfMove(ability, unit)) WearDouble(owner, e, unit, ability, cast);

            void Blow(string clip, float from, float hit, float after) =>
                PlayActionClipAt(e, unit, clip, from, cast + after, (hit - from) / cast, -1f, fade: 0.04f);
        }

        static bool IsSecondOfMove(Ability ability, Unit unit) => ability is LancelotTwoPressMove move && move.AwaitsSecondPress(unit);

        // His own clip goes on under the stolen shape, so after a throw he is already in the end of the swing.
        void WearDouble(UnitViews owner, Entry e, Unit unit, Ability ability, float cast)
        {
            var model = owner.GetUnitModelPrefab(LancelotD.Of(unit).TrophyOwnerId);
            if (LancelotDouble.MovesOf(model) == null) return;
            twin.Prepare(model, owner.transform, e.Transform.gameObject.layer);
            if (ability is LancelotDoubleRush rush) twin.WearRush(cast, rush.Distance / Mathf.Max(1f, rush.Speed) + 0.15f);
            // The palm meets the enemy inside the lunge, a little after the cast.
            else if (ability is LancelotTechnique) twin.WearSignature(0, ability is LancelotPalm ? cast + 0.08f : cast, ability is LancelotPalm ? 0.40f : ShapeAfter);
            else twin.WearStrike(cast, ShapeAfter, ability is LancelotR && LancelotR.ClosesCircle(unit) ? 2 : 0);
            Fx(owner).Shroud(e.Transform.position + Vector3.up);
        }

        void TakeOffDouble(UnitViews owner)
        {
            if (!twin.IsWorn) return;
            twin.TakeOff();
            Fx(owner).Shroud(twin.Center);
        }

        // His mesh is switched off by hand and not through HidesUnitMesh: he must still be picked with the mouse and keep his bars and ring.
        void ShowOwnMesh(Entry e, bool shown)
        {
            if (shown && !meshOff) return;
            meshOff = !shown;
            bool ring = e.Ring != null && e.Ring.enabled;
            if (shown) e.Bodygroups?.SetMeshHidden(e.MeshHidden, e.Renderers);
            else
                foreach (var renderer in e.Renderers)
                    if (renderer != null) renderer.enabled = false;
            if (e.Ring != null) e.Ring.enabled = ring;
        }

        public bool StepHeroView(UnitViews owner, Entry e, int entryIndex, Simulation drawnWorld, Unit unit, bool hidden, bool ownHeroUnit, Unit ownUnit, float unitSpeed)
        {
            drawn = drawnWorld;
            hurtWait = Mathf.Max(0f, hurtWait - Time.deltaTime);
            float health = unit.Health;
            if (!hidden && unit.IsAlive && seenAlive && seenHealth >= 0f && hurtWait <= 0f && seenHealth - health >= unit.MaxHealth * HurtShare)
            {
                hurtWait = HurtGap;
                PlaySound(e, PickRandomNoRepeat(Hurts, ref lastHurt), 0.8f);
            }
            StepAttackSounds(owner, e, unit, hidden);
            StepMusic(owner, e, drawnWorld, unit, hidden, ownHeroUnit);
            StepCables(owner, drawnWorld, unit, hidden);
            if (ownHeroUnit) ShowWhatDTakes(owner, drawnWorld, unit);
            marks.StepMarks(owner, drawnWorld, unit, ownUnit);
            if (seenAlive && !unit.IsAlive)
            {
                fx?.Cancel();
                echo.TakeOff();
                echoAge = float.PositiveInfinity;
                if (!hidden) PlaySound(e, Voice + "death", 0.9f);
            }
            seenAlive = unit.IsAlive;
            seenHealth = health;
            return false;
        }

        // ------------------------------------------------------------------ the thing he strikes with

        /// <summary>What is in his hands now, or what has just left them with R.</summary>
        static LancelotStyles.Style StyleOf(UnitViews owner, Unit unit, Ability ability)
        {
            if (LancelotMadness.FormOf(unit) != null) return LancelotStyles.Arondight;
            if (ability is LancelotQ or LancelotE) return LancelotStyles.Fists;
            if (ability is LancelotHurl hurl) return LancelotStyles.Of(hurl.Prop);
            if (ability is LancelotReelIn) return LancelotStyles.Of(owner.GetUnitModelPrefab(LancelotR.Of(unit)?.FlyingTrophyOwnerId ?? -1));
            var d = LancelotD.Of(unit);
            var thrown = ability as LancelotR;
            // The turns before the throw are still made with the thing in hand.
            bool inHand = thrown == null || (unit.Casting == thrown && d != null && d.Weapon != LancelotWeapon.None);
            var weapon = inHand ? d?.Weapon ?? LancelotWeapon.None : thrown.FlyingWeapon;
            return weapon switch
            {
                LancelotWeapon.Club => LancelotStyles.Of(inHand ? d.Prop : thrown.FlyingProp),
                LancelotWeapon.Trophy => LancelotStyles.Of(owner.GetUnitModelPrefab(inHand ? d.TrophyOwnerId : thrown.FlyingTrophyOwnerId)),
                LancelotWeapon.Automatic or LancelotWeapon.Rifle => LancelotStyles.Gun,
                _ => ability is LancelotClubSweep or LancelotClubVault ? LancelotStyles.Of(LancelotProp.None) : ability is LancelotWeaponAbility ? LancelotStyles.Sword : LancelotStyles.Fists,
            };
        }

        // Size next to a sword of 1.2 m. The root keeps a knife visible and a street lamp from filling the screen.
        LancelotFx.Look LookOf(LancelotStyles.Style style)
        {
            float length = style.Blow == LancelotBlow.Fist ? 1.2f : club.IsKnown ? club.Length : trophy.IsKnown ? trophy.Length : lastLength;
            lastLength = length;
            return new LancelotFx.Look(style.Blow, Mathf.Clamp(Mathf.Sqrt(length / 1.2f), 0.6f, 1.5f));
        }

        float lastLength = 1.2f;

        void PlaySwing(Entry e, LancelotStyles.Style style, float scale = 1f) => PlaySound(e, PickRandomNoRepeat(style.Swings, ref lastSwing), style.SwingVolume * scale);
        void PlayStrong(Entry e, LancelotStyles.Style style) => PlaySound(e, PickRandomNoRepeat(style.Strong, ref lastSwing), style.SwingVolume);

        // The cables go for the prop D would take now; the cue of the taken weapon starts the haul.
        void StepCables(UnitViews owner, Simulation world, Unit unit, bool hidden)
        {
            if (hidden || !unit.IsAlive || (cables.IsCarrying && unit.Casting != null && !(unit.Casting is LancelotD || unit.Casting is LancelotHurl))) cables.Finish();
            else if (!cables.IsReaching && unit.Casting is LancelotD d && !d.WaitsOnBack(unit) && !d.TakesStolen(world, unit, unit.CastTarget.Point)
                && d.TryFindProp(world, unit, unit.CastTarget.Point, out int propId, out var kind, out var position))
            {
                owner.mapPropViews.TryGetPropShape(propId, kind, world.FindDynamicProp(propId)?.IsSnowThemed == true, out var shape);
                if (!owner.mapPropViews.TryGetPropPose(propId, out var center, out var rotation))
                    center = WorldScale.ToWorld(position) + Vector3.up * 0.6f;
                cables.Reach(center, rotation, shape, d.CastTimeFor(unit));
            }
        }

        // ------------------------------------------------------------------ cues

        public void OnAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (ev.AbilityIndex < 0 || ev.AbilityIndex >= unit.Abilities.Count) return;
            var ability = unit.Abilities[ev.AbilityIndex];
            var at = WorldScale.ToWorld(ev.Position);
            if (IsMadness(ability))
            {
                if (!hidden) MadnessCue(owner, e, unit, ability, ev.SecondaryId, at, own);
                return;
            }
            if (ability is LancelotFog)
            {
                FogCue(owner, e, ev.SecondaryId, at, own, owner.IsPointVisible(ev.Position));
                return;
            }
            // These happen where the enemy is, not where he is.
            if (ev.SecondaryId == LancelotCues.Rip || ev.SecondaryId == LancelotCues.Blast)
            {
                if (ability is LancelotTouch && ev.SecondaryId == LancelotCues.Blast && !hidden && twin.WearSignature(1, 0.05f, 0.45f)) Fx(owner).Shroud(e.Transform.position + Vector3.up);
                if (!own && !owner.IsPointVisible(ev.Position)) return;
                if (ev.SecondaryId == LancelotCues.Rip) marks.Rip(owner, e, at);
                else if (ability is LancelotR thrown) ShowThrowBlast(owner, e, unit, thrown, at);
                else marks.Blast(owner, e, at, ((LancelotTouch)ability).BlastRadius * WorldScale.MetersPerUnit);
                if (own) FollowCamera.Shake(ev.SecondaryId == LancelotCues.Rip ? 5f : 12f, 0.2f);
                return;
            }
            if (ev.SecondaryId == LancelotCues.Faded)
            {
                if (own || owner.IsPointVisible(ev.Position)) OpenFx(owner).Shroud(at + Vector3.up);
                return;
            }
            if (hidden) return;
            var here = WorldScale.ToWorld(unit.Position);
            var facing = WorldScale.ToRotation(unit.Facing, e.Transform != null ? e.Transform.rotation : Quaternion.identity);
            if (TalentCue(owner, e, unit, ev.SecondaryId, at, here, own) || GunCue(owner, e, unit, ability, ev.SecondaryId, at, here, facing, own)) return;
            var style = StyleOf(owner, unit, ability);
            var look = LookOf(style);
            switch (ev.SecondaryId)
            {
                case LancelotCues.Start:
                    if (!StartShot(owner, e, unit, ability, here, facing, own, style) && !StartMove(owner, e, unit, ability, here, facing, own, style, look)) ShowStart(owner, e, unit, ability, here, facing, own, style, look);
                    break;
                case LancelotCues.Hit: ShowHit(owner, e, unit, ability, at, here, facing, own, style, look); break;
                case LancelotCues.Second:
                    if (!SecondShot(owner, e, unit, ability, at, here, facing, own, look) && !SecondMove(owner, e, unit, ability, at, here, facing, own, style, look)) ShowSecond(owner, e, unit, ability, here, facing, own, style, look);
                    break;
                case LancelotCues.Series:
                    seriesShown = 0;
                    var web = (LancelotWeb)ability;
                    PlayActionClipAt(e, unit, Hurl, HurlFlurry, web.HitCount * web.HitInterval + 0.12f, 1.5f, -1f, fade: 0.03f);
                    PlaySound(e, LancelotStyles.WebCuts, 0.9f);
                    Fx(owner).Slam(at, web.WebRadius * WorldScale.MetersPerUnit);
                    break;
                case LancelotCues.Land when ability is LancelotHarpoon: PlantHarpoon(owner, e, at, own); break;
                case LancelotCues.Land when ability is LancelotE: LandLunge(owner, e, at, own); break;
                case LancelotCues.Whiff when ability is LancelotE: MissLunge(owner, e, unit, here, facing); break;
                case LancelotCues.Land:
                    if (ability is LancelotQ) cables.Release();
                    if (ability is LancelotHeavySlam) beatShown = false;
                    // The clip meets the ground together with the blow, however long the flight was.
                    if (ability is LancelotClubVault) PlayActionClipAt(e, unit, Vault, VaultLand, 0.30f, 1f, -1f, fade: 0.02f);
                    Fx(owner).Crater(at, (ability is LancelotQ grab ? grab.SlamRadius : ability.AreaHintFor(unit)) * WorldScale.MetersPerUnit);
                    PlaySound(e, LancelotStyles.GroundSlam, 1f);
                    if (own) FollowCamera.Shake(14f, 0.28f);
                    break;
                case LancelotCues.WallHit:
                    Fx(owner).Slam(at, 1.2f);
                    PlaySound(e, PickRandomNoRepeat(Heavy, ref lastHeavy), 0.9f);
                    if (own) FollowCamera.Shake(10f, 0.22f);
                    break;
                case LancelotCues.Spin:
                    Fx(owner).Sweep(here, facing, ((LancelotR)ability).SpinRadiusFor(unit) * WorldScale.MetersPerUnit, 360f, 1, heavy: true, look);
                    PlaySwing(e, style);
                    break;
                case LancelotCues.WeaponTaken when ability is LancelotHurl lifted: LiftProp(owner, e, unit, lifted, at); break;
                case LancelotCues.Drawn:
                    Fx(owner).Take(Hand(e, here), here - facing * Vector3.forward * 0.4f + Vector3.up * 1.3f);
                    PlaySound(e, PickRandomNoRepeat(Armor, ref lastArmor), 0.9f);
                    break;
                case LancelotCues.WeaponTaken:
                    cables.Haul();
                    Fx(owner).Take(Hand(e, here), at + Vector3.up * 0.5f);
                    PlaySound(e, PickRandomNoRepeat(Armor, ref lastArmor), 0.9f);
                    break;
                case LancelotCues.WeaponExpired:
                    Fx(owner).Crumble(Hand(e, here));
                    PlaySound(e, PickRandomNoRepeat(Armor, ref lastArmor), 0.6f);
                    break;
                case LancelotCues.Caught:
                    PlayActionClipAt(e, unit, Rise, 0.45f, 0.45f, 1.2f, -1f, fade: 0.03f);
                    Fx(owner).Clash(here, facing, caught: true);
                    Fx(owner).Take(LancelotD.Of(unit)?.HasReserve == true ? cables.SparePlace(e.Transform) : Hand(e, here), here + facing * Vector3.forward * 1.2f + Vector3.up);
                    PlaySound(e, PickRandomNoRepeat(Clashes, ref lastClash), 1f);
                    PlaySound(e, Voice + "catch", 0.9f);
                    if (own) FollowCamera.Shake(9f, 0.2f);
                    break;
                case LancelotCues.Stopped:
                    Fx(owner).Clash(here, facing, caught: false);
                    PlaySound(e, PickRandomNoRepeat(Clashes, ref lastClash), 0.8f);
                    break;
                case LancelotCues.Whiff:
                    PlayActionClipAt(e, unit, OpenPose, 0.10f, LancelotW.Of(unit)?.WhiffDuration ?? 0.45f, 1f, -1f, fade: 0.06f);
                    PlaySound(e, PickRandomNoRepeat(Armor, ref lastArmor), 0.6f);
                    break;
            }
        }

        void ShowStart(UnitViews owner, Entry e, Unit unit, Ability ability, Vector3 here, Quaternion facing, bool own, LancelotStyles.Style style, in LancelotFx.Look look)
        {
            const float Metre = WorldScale.MetersPerUnit;
            var effects = Fx(owner);
            switch (ability)
            {
                case LancelotE lunge:
                    StartLunge(e, unit, lunge, here, own);
                    break;
                case LancelotW w:
                    PlayActionClipAt(e, unit, GuardPose, 0.10f, w.StanceDurationFor(unit), 1f, -1f, fade: 0.03f);
                    effects.Guard(here, facing, w.StanceAngle, w.StanceDurationFor(unit));
                    PlaySound(e, PickRandomNoRepeat(Armor, ref lastArmor), 0.7f);
                    PlaySound(e, PickRandomNoRepeat(Growls, ref lastGrowl), 0.9f); // he waits with a growl and shouts only when he has caught something
                    break;
                case LancelotClubSweep _:
                    effects.Sweep(here, facing, ability.RangeHintFor(unit) * Metre, ability.ConeAngleHintFor(unit), 1, heavy: true, look);
                    PlayStrong(e, style);
                    break;
                case LancelotHomeRun run:
                    effects.Sweep(here, facing, run.Reach * Metre, run.Angle, 1, heavy: true, look);
                    PlayStrong(e, style);
                    Shout(e);
                    if (own) FollowCamera.Shake(6f, 0.14f);
                    break;
                case LancelotClubVault _:
                    PlaySwing(e, style);
                    break;
                case LancelotTrophyCut cut:
                    float cutTime = cut.Distance / cut.Speed;
                    PlayActionClipAt(e, unit, Cut, CutReady, cutTime + 0.28f, 1f, -1f, fade: 0.02f);
                    effects.Lance(here, facing, cut.Distance * Metre, cutTime, bolt: false, followsHero: true, look);
                    PlaySwing(e, style);
                    break;
                case LancelotThunder thunder:
                    float distance = Mathf.Lerp(thunder.MinDistance, thunder.MaxDistance, thunder.LaunchProgress);
                    float flight = distance / thunder.Speed;
                    PlayActionClipAt(e, unit, Cut, CutReady, flight + 0.30f, 1f, -1f, fade: 0.02f);
                    effects.Lance(here, facing, distance * Metre, flight, bolt: true, followsHero: true, look);
                    PlayStrong(e, style);
                    Shout(e);
                    if (own) FollowCamera.Shake(7f, 0.16f);
                    break;
                case LancelotThrust thrust:
                    effects.Lance(here, facing, thrust.Length * Metre, 0.08f, bolt: false, followsHero: false,
                        style.Blow == LancelotBlow.Cut ? new LancelotFx.Look(LancelotBlow.Pierce, look.Size * 1.4f) : look); // a blade is thrust, not swung
                    PlayStrong(e, style);
                    break;
                case LancelotShadow _:
                    PlaySound(e, LancelotStyles.ShadowRun, 0.9f);
                    effects.Shroud(here + Vector3.up);
                    break;
                case LancelotAmbush _:
                    PlaySound(e, LancelotStyles.Vanish, 0.85f);
                    break;
                case LancelotWeb leap:
                    float hop = leap.Distance / leap.Speed;
                    PlayActionClipAt(e, unit, Leap, LeapUp, hop + 0.05f, LeapFly / hop, -1f, fade: 0.03f);
                    effects.Lance(here, facing, leap.Distance * Metre, hop, bolt: false, followsHero: true, look);
                    PlaySound(e, LancelotStyles.WebLeap, 0.85f);
                    break;
                case LancelotPass pass:
                    float there = pass.Distance / pass.Speed;
                    beatShown = false;
                    PlayActionClipAt(e, unit, Cut, CutReady, there + 0.30f, 1f, -1f, fade: 0.02f);
                    effects.Lance(here, facing, pass.Distance * Metre, there, bolt: false, followsHero: true, look);
                    PlayStrong(e, style);
                    break;
                case LancelotTriple triple:
                    // The cue comes when a cut lands; the pose of the next one starts here and lands with it.
                    effects.Sweep(here, facing, triple.Reach * Metre, triple.Angle, seriesShown == 0 ? 1 : -1, heavy: seriesShown > 0, look);
                    PlaySwing(e, style);
                    if (++seriesShown == 1)
                    {
                        PlayActionClipAt(e, unit, Cut, SmashStart, triple.HitInterval + 0.05f, (SmashHit - SmashStart) / triple.HitInterval, -1f, fade: 0.04f);
                    }
                    else PlayActionClipAt(e, unit, Rise, RiseStart, triple.HitInterval + 0.36f, (RiseHit - RiseStart) / triple.HitInterval, -1f, fade: 0.04f);
                    break;
                case LancelotPalm palm:
                    effects.Lance(here, facing, palm.Distance * Metre, palm.Distance / palm.Speed, bolt: false, followsHero: true, look);
                    PlayStrong(e, style);
                    break;
                case LancelotRift rift:
                    float dive = rift.Distance / rift.Speed;
                    twin.WearSignature(1, 0.05f, dive);
                    effects.Lance(here, facing, rift.Distance * Metre, dive, bolt: false, followsHero: true, look);
                    effects.Seam(here, facing, rift.Distance * Metre, dive);
                    PlaySound(e, "Bruno/Sfx/S_5bct_zipper1", 0.9f);
                    PlayStrong(e, style);
                    break;
                case LancelotTechnique _:
                    PlaySwing(e, style);
                    break;
                case LancelotR _:
                    TakeOffDouble(owner); // the shape leaves him and flies
                    PlayStrong(e, style);
                    Shout(e);
                    break;
            }
        }

        // The second half of a move: he comes out of the shadow or from behind, turns back, or makes the last cut.
        void ShowSecond(UnitViews owner, Entry e, Unit unit, Ability ability, Vector3 here, Quaternion facing, bool own, LancelotStyles.Style style, in LancelotFx.Look look)
        {
            const float Metre = WorldScale.MetersPerUnit;
            var effects = Fx(owner);
            float shake = 7f;
            switch (ability)
            {
                case LancelotShadow shadow:
                    shade.Hide();
                    effects.Sweep(here, facing, shadow.CutRadius * Metre, 360f, 1, heavy: true, look);
                    effects.Slam(here, shadow.CutRadius * Metre * 0.9f);
                    PlaySound(e, LancelotStyles.ShadowOut, 0.8f);
                    break;
                case LancelotAmbush ambush:
                    float back = ambush.CutLength / ambush.Speed;
                    effects.Shroud(here + Vector3.up);
                    effects.Lance(here, facing, ambush.CutLength * Metre, back, bolt: false, followsHero: true, look);
                    PlayActionClipAt(e, unit, Cut, CutReady, back + 0.30f, 1f, -1f, fade: 0f);
                    break;
                case LancelotPass pass:
                    float home = pass.Distance / pass.Speed;
                    beatShown = true;
                    effects.Lance(here, facing, pass.Distance * Metre, home, bolt: false, followsHero: true, look);
                    PlayActionClipAt(e, unit, Sweep, SweepStart + 0.1f, home + 0.34f, 1.2f, -1f, fade: 0.02f);
                    if (pass.HitTheBeat)
                    {
                        effects.Burn(here, facing, pass.Distance * Metre, home);
                        PlaySound(e, LancelotStyles.BeatHit, 0.8f);
                        shake = 11f;
                    }
                    break;
                case LancelotTriple triple:
                    seriesShown = 0;
                    effects.Uppercut(here, facing, triple.Reach * Metre, look);
                    shake = 10f;
                    break;
            }
            PlayStrong(e, style);
            if (own) FollowCamera.Shake(shake, 0.18f);
        }

        // Cuts of the web appear as fast as the simulation makes them; the beat of the second press shines on the blade.
        void StepMoves(UnitViews owner, Entry e, Unit unit, bool visible)
        {
            if (unit?.FindAbility<LancelotWeb>() is LancelotWeb web && web.HitsDone > 0)
                for (; seriesShown < web.HitsDone; seriesShown++)
                    if (visible) Fx(owner).WebCut(WorldScale.ToWorld(web.Center), web.WebRadius * WorldScale.MetersPerUnit);
            var pass = unit?.FindAbility<LancelotPass>();
            var slam = unit?.FindAbility<LancelotHeavySlam>();
            if (pass == null || slam == null || beatShown || !(pass.IsOnBeat || slam.IsOnBeat)) return;
            beatShown = true;
            if (!visible) return;
            Fx(owner).Gleam(Hand(e, e.Transform.position) + Vector3.up * 0.2f, pass.BeatLength);
            PlaySound(e, LancelotStyles.Beat, 0.6f);
        }

        public void OnBlink(UnitViews owner, Entry e, Unit unit, System.Numerics.Vector2 fromSim, bool fromVisible, bool hidden)
        {
            if (fromVisible && (!hidden || !unit.IsInvisible)) OpenFx(owner).Shroud(WorldScale.ToWorld(fromSim) + Vector3.up);
        }

        void ShowHit(UnitViews owner, Entry e, Unit unit, Ability ability, Vector3 at, Vector3 here, Quaternion facing, bool own, LancelotStyles.Style style, in LancelotFx.Look look)
        {
            bool fist = ability is LancelotQ or LancelotE;
            var direction = at - here;
            direction.y = 0f;
            direction = direction.sqrMagnitude > 1e-4f ? direction.normalized : facing * Vector3.forward;
            HitMove(owner, e, unit, ability, at, direction);
            if (ability is LancelotE lunge) HitLunge(owner, e, lunge, here + direction * 0.6f);
            switch (ability)
            {
                case LancelotPalm _: Fx(owner).Palm(at, direction); break;
                case LancelotPage _: marks.Tear(e, at, direction); break;
                case LancelotTouch _: PlaySound(e, "Kira/Sfx/S_flash1", 0.7f); break;
                // The cue of a blow comes when it lands: the next pose starts here and lands with the next one.
                case LancelotDrag drag:
                    dragHit = drag.IsDragging ? dragHit + 1 : 0;
                    if (dragHit > 0) twin.WearSignature(dragHit, drag.HitInterval, ShapeAfter);
                    break;
            }
            Fx(owner).Hit(at, direction, fist || ability is LancelotWeb ? 0.8f : ability is LancelotR ? 1.4f : 1.1f, look);
            PlaySound(e, PickRandomNoRepeat(style.Hits, ref lastHit), style.HitVolume);
            if (own) FollowCamera.Shake(fist || ability is LancelotWeb ? 5f : 8f, 0.15f);
        }

        Vector3 Hand(Entry e, Vector3 here) => hands.Grip != null ? hands.Grip.position : here + Vector3.up;

        public void OnSimEvent(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (ev.Kind != SimEventKind.CastCancel) return;
            fx?.Cancel();
            aimLeft = vanishLeft = 0f;
            if (cables.IsLifting) Fx(owner).Crumble(cables.Target);
            cables.Release();
            TakeOffDouble(owner);
        }

        // ------------------------------------------------------------------ every frame, after the clips

        public void OnLateUpdate(UnitViews owner, Entry e, int entryIndex)
        {
            if (e.Transform == null) return;
            var model = e.Animation != null ? e.Animation.transform : e.Transform;
            hands.Bind(model);
            cables.Bind(model);
            var unit = e.CurrentUnit;
            var d = LancelotD.Of(unit);
            var weapon = d?.Weapon ?? LancelotWeapon.None;
            // The stolen home run is swung with the pole, like the bat it was.
            bool asBat = swingsBat && weapon == LancelotWeapon.Trophy && e.Clip == Rise;
            club.Sync(owner.mapPropViews, d?.Prop ?? LancelotProp.None);
            var stolen = weapon == LancelotWeapon.Trophy ? owner.GetUnitModelPrefab(d.TrophyOwnerId) : null;
            trophy.SyncTrophy(stolen);
            SyncShape(owner, e, unit, d, stolen);
            var style = StyleOf(owner, unit, null);
            if (style != warm) LancelotStyles.Prewarm(warm = style);
            if (weapon != LancelotWeapon.None) LookOf(style); // remembers the length for the moment after the throw
            // The prop is still on its way; while the cables only reach for the next one, the old one is in his hand.
            bool Comes() => cables.IsCarrying && !(cables.IsReaching && unit?.Casting is LancelotHurl);
            // The pole and the sword of the model stand in only when the prop or the caught enemy has nothing to copy.
            hands.Show((weapon == LancelotWeapon.Club && !Comes() && !club.IsKnown) || (asBat && !trophy.IsKnown),
                weapon == LancelotWeapon.Trophy && !asBat && !trophy.IsKnown && stolenShape < 0 || HoldsArondight(unit));
            var camera = Camera.main;
            bool visible = camera != null && !FollowCamera.BlackBackdropActive && !e.HiddenByFog && !e.MeshHidden && e.Transform.gameObject.activeSelf;
            float dt = owner.wasWorldPaused ? 0f : Mathf.Min(Time.deltaTime, 0.05f) * e.CurrentTimeScale;
            bool held = club.TryPose(hands.Pole, planted: e.Clip == Vault, out var heldCenter, out var heldRotation);
            if (!held) heldCenter = Hand(e, e.Transform.position);
            StepGuns(owner, e, unit, weapon, dt, visible);
            StepFog(owner, e, unit, dt, visible);
            StepLunge(owner, e, unit, dt, visible);
            AimCables(owner, unit, e, d);
            if (cables.Step(dt, heldCenter, heldRotation, visible)) Fx(owner).Veins(Hand(e, e.Transform.position), 12);
            ShowPaws(owner, e, visible);
            held &= weapon == LancelotWeapon.Club && !Comes();
            var inHand = club;
            if (weapon == LancelotWeapon.Trophy)
            {
                inHand = trophy;
                held = trophy.TryPose(hands.Pole, planted: false, out heldCenter, out heldRotation);
            }
            held &= !IsWeaponAway(unit) && vanishLeft <= 0f;
            aimLeft = weapon == LancelotWeapon.Trophy ? Mathf.Max(0f, aimLeft - dt) : 0f;
            if (held && aimLeft > 0f) trophy.Aim(e.Transform.forward, out heldCenter, out heldRotation);
            if (held && visible) inHand.Draw(heldCenter, heldRotation);
            bool wasWorn = twin.IsWorn;
            if (wasWorn && (unit == null || !unit.IsAlive || !twin.StepWorn(dt, e.Transform.position, e.Transform.rotation, visible)))
            {
                twin.TakeOff();
                if (visible) Fx(owner).Shroud(twin.Center);
            }
            ShowOwnMesh(e, !twin.IsWorn && vanishLeft <= 0f);
            if (unit != null)
            {
                StepArsenal(owner, e, unit, d, dt, visible);
                StepMadness(owner, e, unit, dt, visible);
            }
            if (twin.HasLanded()) Fx(owner).Shroud(twin.Center);
            if (visible && (twin.IsWorn || twin.IsFlying))
                for (hazeWait -= dt; hazeWait <= 0f; hazeWait += ShapeHazeGap)
                {
                    Fx(owner).Haze(twin.RandomPoint(), Random.Range(0.16f, 0.3f));
                    if (Random.value < 0.3f) Fx(owner).Veins(twin.RandomPoint(), 1);
                }
            else if (visible && stolenShape >= 0)
                for (hazeWait -= dt; hazeWait <= 0f; hazeWait += HandHazeGap)
                {
                    var side = Random.value < 0.5f && hands.Other != null ? hands.Other.position : Hand(e, e.Transform.position);
                    Fx(owner).Haze(side, 0.16f);
                    Fx(owner).Veins(side, 1);
                }
            if (visible && weapon != LancelotWeapon.None && unit.IsAlive && !twin.IsWorn)
            {
                WeaponSmoke(Fx(owner), held ? inHand : null, Hand(e, e.Transform.position), d, dt, ref veinWait, ref hazeWait);
            }
            if (visible && dragHit > 0 && unit?.FindAbility<LancelotDrag>()?.IsDragging == true) DragDust(owner, e.Transform.position, e.Transform.forward, dt);
            StepMoves(owner, e, unit, visible);
            var shadow = unit?.FindAbility<LancelotShadow>();
            bool shadowSeen = camera != null && !FollowCamera.BlackBackdropActive && shadow != null && unit.IsAlive && owner.IsPointVisible(shadow.ShadowPosition);
            bool shadowWaits = shadow != null && shadow.AwaitsSecondPress(unit);
            if (shadowWaits && !shade.IsOut) shade.Prepare(owner, e, unit, owner.GetUnitModelPrefab(d?.TrophyOwnerId ?? -1)); // its beginning may have been out of sight
            shade.Step(shadowWaits, e.Transform.position, shadowWaits ? WorldScale.ToWorld(shadow.ShadowPosition) : Vector3.zero,
                shadowWaits ? WorldScale.ToRotation(shadow.ShadowDirection, Quaternion.identity) : Quaternion.identity, (shadow?.Speed ?? 0f) * WorldScale.MetersPerUnit, dt, shadowSeen, OpenFx(owner));
            line.Step(owner, unit, drawn, Hand(e, e.Transform.position), dt, visible, camera != null && !FollowCamera.BlackBackdropActive, Fx(owner));
            marks.Step(dt, Hand(e, e.Transform.position), e.Transform.rotation, camera, visible);
            fx?.Step(dt, e.Transform.position, e.Transform.rotation, camera, unit?.Dash != null, visible);
        }

        // The veins and the smoke of what he holds; nothing in the hand means a gun or bare fingers.
        static void WeaponSmoke(LancelotFx effects, LancelotHeld inHand, Vector3 hand, LancelotD d, float dt, ref float veins, ref float haze)
        {
            veins -= dt;
            if (veins <= 0f)
            {
                veins = d.IsWeaponFading ? VeinGap * 0.35f : VeinGap;
                effects.Veins(inHand != null ? inHand.PointAlong(Random.value) : hand, d.IsWeaponFading ? 2 : 1);
            }
            if (d.Weapon != LancelotWeapon.Trophy || inHand == null) return;
            float length = Mathf.Clamp(inHand.Length, 0.9f, 1.8f); // a knife or a gun smokes like a short sword, or it is lost in the hand
            for (haze -= dt; haze <= 0f; haze += HazeSpacing / length)
                effects.Haze(inHand.PointAlong(Random.value), Mathf.Lerp(0.2f, 0.3f, length - 0.9f));
        }

        // By time, not by frames: the dust is equally thick at any frame rate and stands still in a pause.
        void DragDust(UnitViews owner, Vector3 feet, Vector3 direction, float dt)
        {
            for (dragWait -= dt; dragWait <= 0f; dragWait += DragGap) Fx(owner).Drag(feet, direction);
        }

        // Bare hands show nothing, so the portrait of the robbed hero floats over his head while the shape is his.
        void SyncShape(UnitViews owner, Entry e, Unit unit, LancelotD d, GameObject stolen)
        {
            int shape = LancelotDouble.MovesOf(stolen) != null ? d.TrophyOwnerId : -1;
            string loadout = shape < 0 ? null : d.TrophyLoadout;
            if (shape == stolenShape && loadout == stolenLoadout) return;
            stolenShape = shape;
            stolenLoadout = loadout;
            if (shape < 0) return;
            if (!twin.IsFlying) twin.Prepare(stolen, owner.transform, e.Transform.gameObject.layer);
            ShowPortrait(e, shape, loadout, d.WeaponRemaining);
        }

        // Apart, or the closure would be made on every frame of SyncShape.
        void ShowPortrait(Entry e, int shape, string loadout, float seconds) =>
            OverheadEmoji.Show(e.Transform, HeroVisual.For(loadout)?.Portrait, e.HeadHeight + 0.75f, seconds,
                () => stolenShape == shape && stolenLoadout == loadout && e.CurrentUnit != null && e.CurrentUnit.IsAlive && !e.HiddenByFog && !e.HiddenByCamo && !e.MeshHidden && !e.HiddenInSky);
    }
}
