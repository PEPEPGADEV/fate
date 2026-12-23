using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        VfxPlayer.Effect SpawnRicardoMdx(string path, Unit owner, Vector3 worldPos, Quaternion rot, float duration, float scale = 1f, Transform attach = null, bool destroyImmediate = false)
        {
            var fx = SpawnTimed(path, owner, attach != null ? owner.Id : -1, attach, duration, worldPos, rot,
                boneAttachment: attach != null, destroyImmediate: destroyImmediate, positionOnly: attach != null);
            if (fx != null) fx.SetUniformScale(scale);
            return fx;
        }

        void SpawnRicardoQSwing(Entry e, RicardoLoadoutView rv, Unit unit, Vector3 localOffset, float duration, float scale)
        {
            if (rv.QSwingFx != null)
            {
                rv.QSwingFx.Destroy();
                rv.QSwingFx = null;
            }
            rv.QSwingRemaining = 0f;
            var pos = e.Transform.position + e.Transform.rotation * localOffset;
            var rot = e.Transform.rotation;
            var fx = VfxPlayer.Play(AbilityVisual.RicardoPunchSweepMdx, pos, rot);
            if (fx == null) return;
            fx.BindClock(unit.Id);
            fx.SetUniformScale(scale);
            rv.QSwingFx = fx;
            rv.QSwingRemaining = duration;
            rv.QSwingLocalOffset = localOffset;
        }

        Vector3 RicardoBonePos(Entry e, Transform bone, float fallbackHeight = 1.0f) =>
            bone != null ? bone.position : (e.Transform.position + Vector3.up * fallbackHeight);

        Vector3 RicardoEventWorldPos(Entry e, System.Numerics.Vector2 simPos, float yOffset = 0.85f) =>
            simPos != default ? WorldScale.ToWorld(simPos) + Vector3.up * yOffset : e.Transform.position + Vector3.up * yOffset;

        void HandleRicardoAbilityCue(Entry e, RicardoLoadoutView rv, Unit unit, Ability ab, in SimEvent ev, bool own, bool hidden)
        {
            var rot = e.Transform.rotation;
            var origin = e.Transform.position;
            bool posVisible = !hidden || (ev.Position != default && IsPointVisible(ev.Position));

            switch (ab)
            {
                case RicardoD _:
                    HandleRicardoDCue(e, rv, unit, in ev, own, hidden, posVisible, origin, rot);
                    break;
                case RicardoDFamily _:
                    HandleRicardoDFamilyCue(e, rv, unit, in ev, own, hidden, posVisible);
                    break;
                case RicardoQ q:
                    HandleRicardoQCue(e, rv, unit, q, in ev, own, hidden, posVisible, origin, rot);
                    break;
                case RicardoW _:
                    HandleRicardoWCue(e, rv, unit, in ev, own, hidden, posVisible, origin, rot);
                    break;
                case RicardoE _:
                    HandleRicardoECue(e, rv, unit, in ev, own, hidden, posVisible, origin, rot);
                    break;
                case RicardoF _:
                    HandleRicardoFCue(e, rv, unit, in ev, own, hidden, posVisible, origin, rot);
                    break;
                case RicardoR r:
                    HandleRicardoRCue(e, rv, unit, r, in ev, own, hidden, posVisible, origin, rot);
                    break;
                case RicardoT t:
                    HandleRicardoTCue(e, rv, unit, t, in ev, own, hidden, posVisible, origin, rot);
                    break;
                case RicardoCombo combo:
                    HandleRicardoComboCue(e, rv, unit, combo, in ev, own, hidden, posVisible, origin, rot);
                    break;
            }
        }

        void HandleRicardoDCue(Entry e, RicardoLoadoutView rv, Unit unit, in SimEvent ev, bool own, bool hidden, bool posVisible, Vector3 origin, Quaternion rot)
        {
            if (ev.SecondaryId == RicardoD.CueFullStacks)
            {
                PlayRicardoDAudio(e, rv, unit, ev.SecondaryId, origin, own, hidden, posVisible);
                if (!hidden)
                {
                    SpawnRicardoMdx(AbilityVisual.RicardoSoundtrackBurstMdx, unit, origin, rot, 1.85f, 1.30f);
                    SpawnRicardoMdx(AbilityVisual.RicardoPurpleWaveMdx, unit, origin + Vector3.up * 0.25f, Quaternion.identity, 1.15f, 1.05f);
                }
                if (own) FollowCamera.Shake(10.0f, 0.35f);
                return;
            }

            if (ev.SecondaryId == RicardoD.CueStacksLost)
            {
                PlayRicardoDAudio(e, rv, unit, ev.SecondaryId, origin, own, hidden, posVisible);
                if (!hidden)
                    SpawnRicardoMdx(AbilityVisual.RicardoDarkDustFastMdx, unit, origin + Vector3.up * 0.1f, Quaternion.identity, 0.85f, 0.90f);
                return;
            }

            if (ev.SecondaryId == RicardoD.CueTattooOverload)
            {
                PlayRicardoDAudio(e, rv, unit, ev.SecondaryId, origin, own, hidden, posVisible);
                if (!hidden)
                {
                    SpawnRicardoMdx(AbilityVisual.RicardoSoundtrackBurstMdx, unit, origin, rot, 1.90f, 1.40f);
                    SpawnRicardoMdx(AbilityVisual.RicardoLightningRadialMdx, unit, origin + Vector3.up * 0.20f, Quaternion.identity, 1.30f, 1.35f);
                    SpawnRicardoMdx(AbilityVisual.RicardoPurpleWaveMdx, unit, origin + Vector3.up * 0.25f, Quaternion.identity, 1.15f, 1.05f);
                }
                if (own) FollowCamera.Shake(11.0f, 0.30f);
                return;
            }

            if (ev.SecondaryId == RicardoD.CueTattooCrash)
            {
                PlayRicardoDAudio(e, rv, unit, ev.SecondaryId, origin, own, hidden, posVisible);
                if (!hidden)
                    SpawnRicardoMdx(AbilityVisual.RicardoDarkDustFastMdx, unit, origin + Vector3.up * 0.10f, Quaternion.identity, 1.35f, 1.35f);
                return;
            }

            if (RicardoD.TryDecodeMarkAppliedCue(ev.SecondaryId, out _))
            {
                if (!posVisible) return;
                var at = RicardoEventWorldPos(e, ev.Position, 1.05f);
                const float popScale = 2.15f;
                SpawnRicardoMdx(AbilityVisual.RicardoPurpleHitMdx, unit, at, Quaternion.identity, 0.85f, 1.05f);
                SpawnRicardoMdx(AbilityVisual.RicardoVendettaMarkMdx, unit,
                    RicardoEventWorldPos(e, ev.Position, 3.10f - 1.95f * popScale), Quaternion.identity, 0.75f, popScale);
                PlayRicardoDAudio(e, rv, unit, ev.SecondaryId, at, own, hidden, posVisible);
                return;
            }

            if (RicardoD.TryDecodeMarkConsumedCue(ev.SecondaryId, out _))
            {
                if (!posVisible) return;
                var at = RicardoEventWorldPos(e, ev.Position, 1.05f);
                SpawnRicardoMdx(AbilityVisual.RicardoCrystalBurstMdx, unit, at, Quaternion.identity, 0.85f, 0.85f);
                SpawnRicardoMdx(AbilityVisual.RicardoEnergyBurstMdx, unit, at, Quaternion.identity, 0.75f, 0.75f);
                PlayRicardoDAudio(e, rv, unit, ev.SecondaryId, at, own, hidden, posVisible);
                return;
            }

            if (RicardoD.TryDecodeWallSlamCue(ev.SecondaryId, out _))
            {
                var g = RicardoEventWorldPos(e, ev.Position, 0.15f);
                PlayRicardoDAudio(e, rv, unit, ev.SecondaryId, g, own, hidden, posVisible);
                if (posVisible)
                {
                    SpawnRicardoMdx(AbilityVisual.RicardoBlackRockCrackMdx, unit, g, Quaternion.identity, 1.50f, 1.30f);
                    SpawnRicardoMdx(AbilityVisual.RicardoGroundSlamMdx, unit, g, Quaternion.identity, 1.15f, 1.20f);
                    SpawnRicardoMdx(AbilityVisual.RicardoHitHeavyMdx, unit, g + Vector3.up * 0.75f, rot, 0.80f, 1.40f);
                    SpawnRicardoMdx(AbilityVisual.RicardoKamniLiteMdx, unit, g, Quaternion.identity, 1.15f, 1.10f);
                }
                if (own) FollowCamera.Shake(11.5f, 0.26f);
                return;
            }

            if (RicardoD.TryDecodeFamilyInterceptCue(ev.SecondaryId, out _))
            {
                var at = RicardoEventWorldPos(e, ev.Position, 0.85f);
                PlayRicardoDAudio(e, rv, unit, ev.SecondaryId, at, own, hidden, posVisible);
                if (posVisible)
                {
                    SpawnRicardoMdx(AbilityVisual.RicardoMirrorBlinkMdx, unit, at - Vector3.up * 0.65f, rot, 0.85f, 1.20f);
                    SpawnRicardoMdx(AbilityVisual.RicardoShieldSilentMdx, unit, at, rot, 1.15f, 1.20f);
                    SpawnRicardoMdx(AbilityVisual.RicardoGoldImpactMdx, unit, at - Vector3.up * 0.65f, Quaternion.identity, 1.00f, 1.05f);
                    SpawnRicardoMdx(AbilityVisual.RicardoEnergyBurstMdx, unit, at - Vector3.up * 0.35f, Quaternion.identity, 0.90f, 0.95f);
                }
                if (own) FollowCamera.Shake(10.0f, 0.24f);
                return;
            }

            if (RicardoD.TryDecodeStrictRuleActivatedCue(ev.SecondaryId, out _))
            {
                PlayRicardoDAudio(e, rv, unit, ev.SecondaryId, origin, own, hidden, posVisible);
                if (!hidden)
                {
                    SpawnRicardoMdx(AbilityVisual.RicardoGuardSphereMdx, unit, origin + Vector3.up * 0.90f, Quaternion.identity, 0.90f, 1.05f);
                    SpawnRicardoMdx(AbilityVisual.RicardoMirrorWaveMdx, unit, origin + Vector3.up * 0.20f, Quaternion.identity, 0.95f, 0.95f);
                }
                return;
            }

            if (RicardoD.TryDecodeStrictRuleViolatedCue(ev.SecondaryId, out _))
            {
                var at = RicardoEventWorldPos(e, ev.Position, 0.95f);
                PlayRicardoDAudio(e, rv, unit, ev.SecondaryId, at, own, hidden, posVisible);
                if (posVisible)
                {
                    const float popScale = 2.65f;
                    SpawnRicardoMdx(AbilityVisual.RicardoDarkFlashMdx, unit, at, Quaternion.identity, 0.95f, 1.05f);
                    SpawnRicardoMdx(AbilityVisual.RicardoMirrorWaveMdx, unit, at - Vector3.up * 0.45f, Quaternion.identity, 0.95f, 0.95f);
                    SpawnRicardoMdx(AbilityVisual.RicardoVendettaMarkMdx, unit,
                        RicardoEventWorldPos(e, ev.Position, 3.10f - 1.95f * popScale), Quaternion.identity, 1.05f, popScale);
                }
                if (own) FollowCamera.Shake(9.5f, 0.24f);
                return;
            }

            if (RicardoD.TryDecodeStrictRuleBlinkCue(ev.SecondaryId, out _))
            {
                var fromPos = RicardoEventWorldPos(e, ev.Position, 0.20f);
                PlayRicardoDAudio(e, rv, unit, ev.SecondaryId, fromPos, own, hidden, posVisible);
                if (posVisible)
                {
                    SpawnRicardoMdx(AbilityVisual.RicardoMirrorBlinkMdx, unit, fromPos, rot, 0.80f, 1.25f);
                    SpawnRicardoMdx(AbilityVisual.RicardoBackDashMdx, unit, fromPos, rot, 0.55f, 1.20f);
                }
                if (!hidden)
                {
                    SpawnRicardoMdx(AbilityVisual.RicardoMirrorBlinkMdx, unit, origin + Vector3.up * 0.20f, rot, 0.80f, 1.25f);
                    SpawnRicardoMdx(AbilityVisual.RicardoShikiDashMdx, unit, origin + Vector3.up * 0.55f, rot, 0.65f, 1.20f);
                }
                if (own) FollowCamera.Shake(5.5f, 0.14f);
                return;
            }

            if (RicardoD.TryDecodeVengeanceProcCue(ev.SecondaryId, out _))
            {
                if (!posVisible) return;
                var at = RicardoEventWorldPos(e, ev.Position, 1.30f);
                const float popScale = 2.30f;
                SpawnRicardoMdx(AbilityVisual.RicardoVendettaMarkMdx, unit,
                    RicardoEventWorldPos(e, ev.Position, 3.10f - 1.95f * popScale), Quaternion.identity, 1.05f, popScale);
                SpawnRicardoMdx(AbilityVisual.RicardoPurpleHitMdx, unit, at - Vector3.up * 0.35f, Quaternion.identity, 0.80f, 1.05f);
                PlayRicardoDAudio(e, rv, unit, ev.SecondaryId, at, own, hidden, posVisible);
            }
        }

        void HandleRicardoDFamilyCue(Entry e, RicardoLoadoutView rv, Unit unit, in SimEvent ev, bool own, bool hidden, bool posVisible)
        {
            PlayRicardoClip(e, unit, "spell", 1.35f, 0.35f);
            var at = RicardoEventWorldPos(e, ev.Position, 0.85f);
            PlayRicardoDFamilyAudio(e, rv, unit, at, own, hidden, posVisible);
            if (posVisible)
                SpawnRicardoMdx(AbilityVisual.RicardoShieldSilentMdx, unit, at, Quaternion.identity, 0.85f, 1.10f);
        }

        void HandleRicardoQCue(Entry e, RicardoLoadoutView rv, Unit unit, RicardoQ q, in SimEvent ev,
            bool own, bool hidden, bool posVisible, Vector3 origin, Quaternion rot)
        {
            if (ev.SecondaryId > RicardoQ.CuePunchBase && ev.SecondaryId < RicardoQ.CueKick)
            {
                int step = ev.SecondaryId - RicardoQ.CuePunchBase;
                switch ((step - 1) & 3)
                {
                    case 0:
                        PlayRicardoClip(e, unit, "attack_2", 1.75f, 0.36f, ignoresStun: false, ignoresInterrupt: true, fade: 0.03f);
                        rv.QAnimHoldRemaining = 0.36f;
                        break;
                    case 1:
                        // attack_1 from 0.14s skips frame-0 step-in and throws a clean forward left punch.
                        PlayRicardoClip(e, unit, "attack_1", 1.75f, 0.36f, ignoresStun: false, ignoresInterrupt: true, startTime: 0.14f, fade: 0.03f);
                        rv.QAnimHoldRemaining = 0.36f;
                        break;
                    case 2:
                        PlayRicardoClip(e, unit, "spell_two", 1.85f, 0.38f, ignoresStun: false, ignoresInterrupt: true, startTime: 0.68f, fade: 0.03f);
                        rv.QAnimHoldRemaining = 0.38f;
                        break;
                    default:
                        PlayRicardoClip(e, unit, "spell_five", 1.85f, 0.36f, ignoresStun: false, ignoresInterrupt: true, startTime: 0.04f, fade: 0.03f);
                        rv.QAnimHoldRemaining = 0.36f;
                        break;
                }
                PlayRicardoQAudio(e, rv, unit, ev.SecondaryId, isKick: false, origin, hidden, posVisible);
                if (!hidden)
                {
                    var hand = (step & 1) == 1 ? rv.LeftHand : rv.RightHand;
                    SpawnRicardoMdx(AbilityVisual.RicardoCharge60Mdx, unit, RicardoBonePos(e, hand), rot, 0.32f, 0.90f, hand);
                    SpawnRicardoQSwing(e, rv, unit, new Vector3(0f, 0.95f, 0.85f), 0.55f, 0.95f + 0.06f * step);
                }
                return;
            }

            if (ev.SecondaryId == RicardoQ.CueKick)
            {
                // spell_slam_one is Ricardo's true spinning high forward kick (LF peaks at y=1.34m, z=+1.54m at t=0.27s).
                PlayRicardoClip(e, unit, "spell_slam_one", 1.25f, 0.50f, ignoresStun: false, ignoresInterrupt: true, startTime: 0.12f, fade: 0.03f);
                rv.QAnimHoldRemaining = 0.50f;
                PlayRicardoQAudio(e, rv, unit, ev.SecondaryId, isKick: true, origin, hidden, posVisible);
                if (!hidden)
                {
                    var front = origin + e.Transform.forward * 1.15f + Vector3.up * 0.85f;
                    var ground = origin + e.Transform.forward * 1.10f + Vector3.up * 0.15f;
                    SpawnRicardoQSwing(e, rv, unit, new Vector3(0f, 0.85f, 1.05f), 0.65f, 1.25f);
                    SpawnRicardoMdx(AbilityVisual.RicardoAcgMdx, unit, front, rot, 0.72f, 0.95f);
                    SpawnRicardoMdx(AbilityVisual.RicardoEnergyBurstMdx, unit, front, Quaternion.identity, 0.72f, 0.85f);
                    SpawnRicardoMdx(AbilityVisual.RicardoCf2Mdx, unit, front, rot, 0.72f, 0.85f);
                    SpawnRicardoMdx(AbilityVisual.RicardoGoldImpactMdx, unit, ground, Quaternion.identity, 0.78f, 0.85f);
                }
                if (own) FollowCamera.Shake(8.0f, 0.20f);
                return;
            }

            if (RicardoQ.TryDecodeHitCue(ev.SecondaryId, out _, out _))
            {
                bool isKick = q != null && q.ChainHitFinal;
                var at = RicardoEventWorldPos(e, ev.Position, 0.95f);
                PlayRicardoQAudio(e, rv, unit, ev.SecondaryId, isKick, at, hidden, posVisible);
                if (!posVisible) return;

                SpawnRicardoMdx(AbilityVisual.RicardoPurpleHitMdx, unit, at, rot, 0.70f, isKick ? 1.40f : 1.05f);
                SpawnRicardoMdx(AbilityVisual.RicardoHitHeavyMdx, unit, at, rot, 0.65f, isKick ? 1.40f : 1.05f);
                SpawnRicardoMdx(AbilityVisual.RicardoBdefMdx, unit, at, rot, 0.60f, isKick ? 1.25f : 0.95f);
                if (isKick)
                {
                    SpawnRicardoMdx(AbilityVisual.RicardoGoldImpactMdx, unit, at - Vector3.up * 0.75f, Quaternion.identity, 0.90f, 1.25f);
                    SpawnRicardoMdx(AbilityVisual.RicardoSlash0718Mdx, unit, at, rot, 0.75f, 1.20f);
                    if (own) FollowCamera.Shake(9.5f, 0.24f);
                }
                else
                {
                    if (own) FollowCamera.Shake(4.2f, 0.12f);
                }
            }
        }

        void HandleRicardoWCue(Entry e, RicardoLoadoutView rv, Unit unit, in SimEvent ev, bool own, bool hidden, bool posVisible, Vector3 origin, Quaternion rot)
        {
            if (ev.SecondaryId == RicardoW.CueDashStart)
            {
                float dashScale = Mathf.Max(0.10f, unit.DashSpeedMultiplier * (unit.Dash?.Clock.Scale ?? 1f));
                PlayRicardoClip(e, unit, "walk", 1.65f * dashScale, 0.25f, ignoresStun: true, ignoresInterrupt: true);
                PlayRicardoWAudio(e, rv, unit, ev.SecondaryId, origin, hidden, posVisible);
                return;
            }

            if (ev.SecondaryId == RicardoW.CueGrab)
            {
                // Hit 1 (0.16s): fast crouch uppercut/hook; UnitViews.Ricardo sequences Hit 2 (attack_1) & Hit 3 (spell_two).
                PlayRicardoClip(e, unit, "attack_2", 2.15f, 0.32f, ignoresStun: false, ignoresInterrupt: true, fade: 0.04f);
                PlayRicardoWAudio(e, rv, unit, ev.SecondaryId, origin, hidden, posVisible);
                return;
            }

            if (ev.SecondaryId == RicardoW.CueEmpoweredFinisher)
            {
                var ground = RicardoEventWorldPos(e, ev.Position, 0.15f);
                PlayRicardoWAudio(e, rv, unit, ev.SecondaryId, ground, hidden, posVisible);
                if (posVisible)
                {
                    SpawnRicardoMdx(AbilityVisual.RicardoCrystalBurstMdx, unit, ground, Quaternion.identity, 0.65f, 0.95f, destroyImmediate: true);
                    SpawnRicardoMdx(AbilityVisual.RicardoPurpleHitMdx, unit, ground + Vector3.up * 0.75f, rot, 0.65f, 1.25f, destroyImmediate: true);
                }
                if (own) FollowCamera.Shake(12.5f, 0.28f);
                return;
            }

            if (RicardoW.TryDecodeHitCue(ev.SecondaryId, out int hitIdx, out _))
            {
                var at = RicardoEventWorldPos(e, ev.Position, 0.95f);
                PlayRicardoWAudio(e, rv, unit, ev.SecondaryId, at, hidden, posVisible);
                if (!posVisible) return;

                // End each early burst at the next strike on the same unit clock.
                float interval = RicardoW.TimeToNextHit(hitIdx);
                if (interval > 0f)
                {
                    SpawnRicardoMdx(AbilityVisual.RicardoHitHeavyMdx, unit, at, rot, interval, 1.05f, destroyImmediate: true);
                    var fateFx = SpawnRicardoMdx(AbilityVisual.RicardoFateT8Mdx, unit, at, rot, interval, destroyImmediate: true);
                    fateFx?.Stop(); // Play the MDX Death burst immediately, skipping its two-second Stand.
                    SpawnRicardoMdx(AbilityVisual.RicardoSlash0718Mdx, unit, at, rot, interval, destroyImmediate: true);
                    SpawnRicardoMdx(AbilityVisual.RicardoStampedeBloodMdx, unit, at, rot, interval, 0.95f, destroyImmediate: true);
                    if (own) FollowCamera.Shake(5.0f, 0.14f);
                }
                else
                {
                    SpawnRicardoMdx(AbilityVisual.RicardoHitHeavyMdx, unit, at, rot, 0.75f, 1.35f, destroyImmediate: true);
                    SpawnRicardoMdx(AbilityVisual.RicardoFireOreHitMdx, unit, at, rot, 0.33f, 1.25f);
                    SpawnRicardoMdx(AbilityVisual.RicardoCrossFlashRedMdx, unit, at, rot, 0.55f, 1.20f, destroyImmediate: true);
                    SpawnRicardoMdx(AbilityVisual.RicardoCf2Mdx, unit, at, rot, 0.50f, 1.15f);
                    SpawnRicardoMdx(AbilityVisual.RicardoBdefMdx, unit, at, rot, 0.55f, 1.20f);
                    if (own) FollowCamera.Shake(10.5f, 0.26f);
                }
            }
        }

        void HandleRicardoECue(Entry e, RicardoLoadoutView rv, Unit unit, in SimEvent ev, bool own, bool hidden, bool posVisible, Vector3 origin, Quaternion rot)
        {
            if (ev.SecondaryId == RicardoE.CuePointDash)
            {
                PlayRicardoClip(e, unit, "walk", 1.85f, 0.35f, ignoresStun: true, ignoresInterrupt: true);
                PlayRicardoEAudio(e, rv, unit, ev.SecondaryId, origin, hidden, posVisible);
                if (!hidden)
                {
                    SpawnRicardoMdx(AbilityVisual.RicardoShikiDashMdx, unit, origin + Vector3.up * 0.60f, rot, 0.65f, 1.15f);
                    SpawnRicardoMdx(AbilityVisual.RicardoBackDashMdx, unit, origin, rot, 0.55f, 1.15f);
                }
                return;
            }

            if (ev.SecondaryId == RicardoE.CueBehindDash)
            {
                PlayRicardoClip(e, unit, "walk", 1.85f, 0.40f, ignoresStun: true, ignoresInterrupt: true);
                var startPos = RicardoEventWorldPos(e, ev.Position, 0.15f);
                PlayRicardoEAudio(e, rv, unit, ev.SecondaryId, startPos, hidden, posVisible);
                if (posVisible)
                {
                    SpawnRicardoMdx(AbilityVisual.RicardoMirrorBlinkMdx, unit, startPos, rot, 0.80f, 1.20f);
                    SpawnRicardoMdx(AbilityVisual.RicardoShikiDashMdx, unit, startPos + Vector3.up * 0.55f, rot, 0.65f, 1.20f);
                    SpawnRicardoMdx(AbilityVisual.RicardoBackDashMdx, unit, startPos, rot, 0.55f, 1.15f);
                }
                return;
            }

            if (ev.SecondaryId == RicardoE.CueStrike2Start)
            {
                PlayRicardoClip(e, unit, "spell_five", 1.85f, 0.45f, ignoresStun: false, ignoresInterrupt: true, startTime: 0.12f, fade: 0.04f);
                PlayRicardoEAudio(e, rv, unit, ev.SecondaryId, origin, hidden, posVisible);
                if (!hidden)
                    SpawnRicardoMdx(AbilityVisual.RicardoChargeMdx, unit, RicardoBonePos(e, rv.RightHand), rot, 0.45f, 1.05f, rv.RightHand);
                return;
            }

            if (RicardoE.TryDecodeHitCue(ev.SecondaryId, out int hitNum, out _))
            {
                var at = RicardoEventWorldPos(e, ev.Position, 0.95f);
                var ground = RicardoEventWorldPos(e, ev.Position, 0.15f);
                if (hitNum == 1)
                {
                    PlayRicardoClip(e, unit, "spell_slam_one", 1.85f, 0.34f, ignoresStun: false, ignoresInterrupt: true, startTime: 0.22f, fade: 0.04f);
                    PlayRicardoEAudio(e, rv, unit, ev.SecondaryId, at, hidden, posVisible);
                    if (posVisible)
                    {
                        SpawnRicardoMdx(AbilityVisual.RicardoPunchSweepMdx, unit, at, rot, 0.70f, 1.20f);
                        SpawnRicardoMdx(AbilityVisual.RicardoHitHeavyMdx, unit, at, rot, 0.70f, 1.20f);
                        SpawnRicardoMdx(AbilityVisual.RicardoPurpleHitMdx, unit, at, rot, 0.75f, 1.15f);
                        SpawnRicardoMdx(AbilityVisual.RicardoDarkSlashMdx, unit, at, rot, 0.65f, 1.10f);
                    }
                    if (own) FollowCamera.Shake(7.0f, 0.18f);
                }
                else
                {
                    PlayRicardoEAudio(e, rv, unit, ev.SecondaryId, at, hidden, posVisible);
                    if (posVisible)
                    {
                        SpawnRicardoMdx(AbilityVisual.RicardoAcgMdx, unit, at, rot, 0.78f, 1.00f);
                        SpawnRicardoMdx(AbilityVisual.RicardoEnergyBurstMdx, unit, at, Quaternion.identity, 0.80f, 0.90f);
                        SpawnRicardoMdx(AbilityVisual.RicardoFireOreHitMdx, unit, at, rot, 0.82f, 0.95f);
                        SpawnRicardoMdx(AbilityVisual.RicardoGoldImpactMdx, unit, ground, Quaternion.identity, 0.85f, 0.90f);
                        SpawnRicardoMdx(AbilityVisual.RicardoHitHeavyMdx, unit, at, rot, 0.72f, 1.20f);
                    }
                    if (own) FollowCamera.Shake(12.0f, 0.28f);
                }
            }
        }

        void HandleRicardoFCue(Entry e, RicardoLoadoutView rv, Unit unit, in SimEvent ev, bool own, bool hidden, bool posVisible, Vector3 origin, Quaternion rot)
        {
            if (ev.SecondaryId == RicardoF.CueGuardStart)
            {
                float guardDur = RicardoF.Of(unit)?.GuardDuration ?? 1.00f;
                PlayRicardoClip(e, unit, "spell", 0.65f, guardDur);
                PlayRicardoFAudio(e, rv, unit, ev.SecondaryId, origin, hidden, posVisible);
                return;
            }

            if (ev.SecondaryId == RicardoF.CueCounterTrigger)
            {
                PlayRicardoClip(e, unit, "walk", 1.75f, 0.55f, ignoresStun: true, ignoresInterrupt: true);
                PlayRicardoFAudio(e, rv, unit, ev.SecondaryId, origin, hidden, posVisible);
                if (!hidden)
                {
                    SpawnRicardoMdx(AbilityVisual.RicardoMirrorBlinkMdx, unit, origin + Vector3.up * 0.2f, rot, 0.85f, 1.25f);
                    SpawnRicardoMdx(AbilityVisual.RicardoBackDashMdx, unit, origin, rot, 0.55f, 1.10f);
                    var eyeAnchor = MakeRicardoEyeAnchor(rv);
                    TriggerHeroEyeLasers(ref rv.EyeLasers, EyeLaserStyle.Purple, e, unit, in eyeAnchor);
                }
                return;
            }

            if (ev.SecondaryId == RicardoF.CueCounterE || ev.SecondaryId == RicardoF.CueCounterT)
            {
                bool isT = ev.SecondaryId == RicardoF.CueCounterT;
                PlayRicardoFAudio(e, rv, unit, ev.SecondaryId, origin, hidden, posVisible);
                if (!hidden)
                {
                    SpawnRicardoMdx(AbilityVisual.RicardoDarkFlashMdx, unit, origin + Vector3.up * 0.65f, Quaternion.identity, 0.95f, isT ? 1.15f : 0.95f);
                    SpawnRicardoMdx(AbilityVisual.RicardoEnergyBurstMdx, unit, origin + Vector3.up * 0.45f, Quaternion.identity, 0.90f, isT ? 1.05f : 0.90f);
                    var eyeAnchor = MakeRicardoEyeAnchor(rv);
                    TriggerHeroEyeLasers(ref rv.EyeLasers, EyeLaserStyle.Purple, e, unit, in eyeAnchor);
                }
                if (own) FollowCamera.Shake(isT ? 12.0f : 9.0f, 0.25f);
                return;
            }

            if (ev.SecondaryId == RicardoF.CueMarkReset)
            {
                PlayRicardoFAudio(e, rv, unit, ev.SecondaryId, origin, hidden, posVisible);
                if (!hidden)
                    SpawnRicardoMdx(AbilityVisual.RicardoCrystalBurstMdx, unit, origin + Vector3.up * 0.55f, Quaternion.identity, 0.95f, 1.15f);
                return;
            }

            if (RicardoF.TryDecodeCounterHitCue(ev.SecondaryId, out _))
            {
                PlayRicardoClip(e, unit, "spell_five", 1.65f, 0.45f, ignoresStun: true, ignoresInterrupt: true, startTime: 0.14f, fade: 0.04f);
                var at = RicardoEventWorldPos(e, ev.Position, 0.95f);
                PlayRicardoFAudio(e, rv, unit, ev.SecondaryId, at, hidden, posVisible);
                if (!posVisible) return;
                SpawnRicardoMdx(AbilityVisual.RicardoHitHeavyMdx, unit, at, rot, 0.80f, 1.40f);
                SpawnRicardoMdx(AbilityVisual.RicardoDajiPurpleMdx, unit, at, rot, 1.00f, 1.30f);
                SpawnRicardoMdx(AbilityVisual.RicardoPurpleHitMdx, unit, at, rot, 0.85f, 1.25f);
                SpawnRicardoMdx(AbilityVisual.RicardoPunchSweepMdx, unit, at, rot, 0.65f, 1.20f);
                if (own) FollowCamera.Shake(11.0f, 0.25f);
            }
        }

        void HandleRicardoRCue(Entry e, RicardoLoadoutView rv, Unit unit, RicardoR r, in SimEvent ev,
            bool own, bool hidden, bool posVisible, Vector3 origin, Quaternion rot)
        {
            switch (ev.SecondaryId)
            {
                case RicardoR.CueDashStart:
                    PlayRicardoClip(e, unit, "walk", 1.75f, 0.50f, ignoresStun: true, ignoresInterrupt: true);
                    PlayRicardoRAudio(e, rv, unit, r, ev.SecondaryId, origin, origin, hidden, posVisible);
                    if (!hidden)
                    {
                        SpawnRicardoMdx(AbilityVisual.RicardoGuardSphereMdx, unit, origin + Vector3.up * 0.9f, rot, 0.55f, 1.20f);
                        SpawnRicardoMdx(AbilityVisual.RicardoShikiDashMdx, unit, origin + Vector3.up * 0.6f, rot, 0.65f, 1.35f);
                        SpawnRicardoMdx(AbilityVisual.RicardoSkyBoltMdx, unit, origin, Quaternion.identity, 0.75f, 1.20f);
                    }
                    break;
                case RicardoR.CueGrab:
                    PlayRicardoClip(e, unit, "spell_four_one", 0.68f, 0.25f, ignoresStun: false, ignoresInterrupt: false, fade: 0.04f);
                    var grabPos = RicardoEventWorldPos(e, ev.Position, 0.95f);
                    PlayRicardoRAudio(e, rv, unit, r, ev.SecondaryId, grabPos, origin, hidden, posVisible);
                    if (posVisible)
                    {
                        SpawnRicardoMdx(AbilityVisual.RicardoHitHeavyMdx, unit, grabPos, rot, 0.80f, 1.30f);
                        SpawnRicardoMdx(AbilityVisual.RicardoDajiPurpleMdx, unit, grabPos, rot, 1.00f, 1.25f);
                        SpawnRicardoMdx(AbilityVisual.RicardoAcgMdx, unit, grabPos, rot, 0.85f, 1.05f);
                        SpawnRicardoMdx(AbilityVisual.RicardoEnergyBurstMdx, unit, grabPos, Quaternion.identity, 0.85f, 0.95f);
                        SpawnRicardoMdx(AbilityVisual.RicardoDarkDustFastMdx, unit, grabPos - Vector3.up * 0.8f, Quaternion.identity, 1.10f, 1.20f);
                        SpawnRicardoMdx(AbilityVisual.RicardoThrowArcMdx, unit, grabPos, rot, 1.00f, 1.15f);
                    }
                    if (own) FollowCamera.Shake(13.0f, 0.30f);
                    break;
                case RicardoR.CueSkyBolt:
                    PlayRicardoRAudio(e, rv, unit, r, ev.SecondaryId, origin, origin, hidden, posVisible);
                    if (!hidden)
                        SpawnRicardoMdx(AbilityVisual.RicardoSkyBoltMdx, unit, origin, Quaternion.identity, 0.70f, 1.15f);
                    break;
                case RicardoR.CueMidVoice:
                    break;
                case RicardoR.CueDiveStart:
                    var diveTarget = RicardoEventWorldPos(e, ev.Position, 0.15f);
                    PlayRicardoRAudio(e, rv, unit, r, ev.SecondaryId, diveTarget, origin, hidden, posVisible);
                    if (posVisible)
                    {
                        SpawnRicardoMdx(AbilityVisual.RicardoDivePillarsMdx, unit, diveTarget, Quaternion.identity, 1.10f, 1.35f);
                        SpawnRicardoMdx(AbilityVisual.RicardoThrowArcMdx, unit, origin, rot, 0.65f, 1.30f);
                    }
                    break;
                case RicardoR.CueImpact:
                    var g = RicardoEventWorldPos(e, ev.Position, 0.10f);
                    PlayRicardoRAudio(e, rv, unit, r, ev.SecondaryId, g, origin, hidden, posVisible);
                    if (posVisible)
                    {
                        if (!hidden)
                            SpawnRicardoMdx(AbilityVisual.RicardoChargeMdx, unit, RicardoBonePos(e, rv.RightFoot, 0.2f), rot, 0.65f, 1.10f, rv.RightFoot);
                        SpawnRicardoMdx(AbilityVisual.RicardoDivePillarsMdx, unit, g, Quaternion.identity, 1.35f, 1.18f);
                        SpawnRicardoMdx(AbilityVisual.RicardoGroundSlamMdx, unit, g, Quaternion.identity, 1.30f, 1.20f);
                        SpawnRicardoMdx(AbilityVisual.RicardoCrystalBurstMdx, unit, g, Quaternion.identity, 1.25f, 1.15f);
                        SpawnRicardoMdx(AbilityVisual.RicardoLightningRadialMdx, unit, g + Vector3.up * 0.20f, Quaternion.identity, 1.20f, 1.15f);
                        SpawnRicardoMdx(AbilityVisual.RicardoZarakiCrackMdx, unit, g, Quaternion.identity, 1.85f, 1.22f);
                        SpawnRicardoMdx(AbilityVisual.RicardoGoldImpactMdx, unit, g, Quaternion.identity, 1.25f, 1.15f);
                        SpawnRicardoMdx(AbilityVisual.RicardoBlackRockCrackMdx, unit, g, Quaternion.identity, 1.70f, 1.18f);
                        SpawnRicardoMdx(AbilityVisual.RicardoKamniLiteMdx, unit, g, Quaternion.identity, 1.30f, 1.15f);
                        SpawnRicardoMdx(AbilityVisual.RicardoDustGaraaMdx, unit, g, Quaternion.identity, 1.40f, 1.20f);
                        SpawnRicardoMdx(AbilityVisual.RicardoShockwaveBMdx, unit, g + Vector3.up * 0.10f, Quaternion.identity, 1.20f, 1.15f);
                    }
                    if (own || posVisible || IsRicardoLocalParticipant(unit, r != null ? r.VictimId : -1))
                        FollowCamera.Shake(own ? 18.0f : 10.0f, 0.45f);
                    break;
            }
        }

        void HandleRicardoTCue(Entry e, RicardoLoadoutView rv, Unit unit, RicardoT t, in SimEvent ev,
            bool own, bool hidden, bool posVisible, Vector3 origin, Quaternion rot)
        {
            switch (ev.SecondaryId)
            {
                case RicardoT.CueWindupStart:
                {
                    float castHold = (t != null ? t.CastTimeFor(unit) : 0.75f) + 0.55f;
                    PlayRicardoClip(e, unit, "spell_three", 0.76f, castHold, ignoresStun: true, ignoresInterrupt: false, fade: 0.05f);
                    PlayRicardoTAudio(e, rv, unit, ev.SecondaryId, origin, hidden, posVisible);
                    if (!hidden)
                        SpawnRicardoMdx(AbilityVisual.RicardoHairChargeMdx, unit, origin + Vector3.up * 0.25f, rot, 0.85f, 1.25f);
                    break;
                }
                case RicardoT.CueCounterSlamStart:
                    PlayRicardoClip(e, unit, "spell_three", 1.45f, RicardoT.CounterSlamDelay + 0.55f,
                        ignoresStun: true, ignoresInterrupt: true, startTime: 0.28f, fade: 0.04f);
                    PlayRicardoTAudio(e, rv, unit, ev.SecondaryId, origin, hidden, posVisible);
                    if (!hidden)
                    {
                        SpawnRicardoMdx(AbilityVisual.RicardoHairChargeMdx, unit, origin + Vector3.up * 0.25f, rot, 0.55f, 1.35f);
                        SpawnRicardoMdx(AbilityVisual.RicardoSkyBoltMdx, unit, origin, Quaternion.identity, 0.60f, 1.25f);
                    }
                    break;
                case RicardoT.CueGather1:
                    PlayRicardoTAudio(e, rv, unit, ev.SecondaryId, origin, hidden, posVisible);
                    if (!hidden)
                    {
                        SpawnRicardoMdx(AbilityVisual.RicardoSkyBoltMdx, unit, origin, Quaternion.identity, 0.85f, 1.15f);
                        SpawnRicardoMdx(AbilityVisual.RicardoLightningRadialMdx, unit, origin + Vector3.up * 0.2f, Quaternion.identity, 0.85f, 1.10f);
                    }
                    break;
                case RicardoT.CueGather2:
                    PlayRicardoTAudio(e, rv, unit, ev.SecondaryId, origin, hidden, posVisible);
                    if (!hidden)
                    {
                        SpawnRicardoMdx(AbilityVisual.RicardoSkyBoltMdx, unit, origin, Quaternion.identity, 0.85f, 1.30f);
                        SpawnRicardoMdx(AbilityVisual.RicardoLightningRadialMdx, unit, origin + Vector3.up * 0.2f, Quaternion.identity, 0.85f, 1.25f);
                    }
                    break;
                case RicardoT.CueImpact:
                {
                    if (e.Animation != null && e.Clip == "spell_three" && e.Animation["spell_three"] is AnimationState tState)
                    {
                        if (tState.time < 0.55f) tState.time = 0.55f;
                        e.ActionBaseRate = 1.35f;
                        e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.52f);
                        tState.speed = 1.35f * unit.TimeScale;
                    }
                    else
                    {
                        PlayRicardoClip(e, unit, "spell_three", 1.35f, 0.52f, ignoresStun: true, ignoresInterrupt: true, startTime: 0.57f, fade: 0.03f);
                    }

                    var g = RicardoEventWorldPos(e, ev.Position, 0.10f);
                    PlayRicardoTAudio(e, rv, unit, ev.SecondaryId, g, hidden, posVisible);
                    if (posVisible)
                    {
                        SpawnRicardoMdx(AbilityVisual.RicardoLightningRadialMdx, unit, g + Vector3.up * 0.20f, Quaternion.identity, 1.50f, 1.45f);
                        SpawnRicardoMdx(AbilityVisual.RicardoCrystalBurstMdx, unit, g, Quaternion.identity, 1.50f, 1.40f);
                        SpawnRicardoMdx(AbilityVisual.RicardoOpmPurpleMdx, unit, g, Quaternion.identity, 1.60f, 1.35f);
                        SpawnRicardoMdx(AbilityVisual.RicardoZarakiCrackMdx, unit, g, Quaternion.identity, 2.20f, 1.50f);
                        SpawnRicardoMdx(AbilityVisual.RicardoKyaruPurpleMdx, unit, g + Vector3.up * 0.30f, Quaternion.identity, 1.50f, 1.45f);
                        SpawnRicardoMdx(AbilityVisual.RicardoT1Mdx, unit, g, Quaternion.identity, 1.80f, 1.40f);
                        SpawnRicardoMdx(AbilityVisual.RicardoKamniLiteMdx, unit, g, Quaternion.identity, 1.50f, 1.35f);
                        SpawnRicardoMdx(AbilityVisual.RicardoDustGaraaMdx, unit, g, Quaternion.identity, 1.60f, 1.40f);
                    }
                    if (own) FollowCamera.Shake(18.0f, 0.45f);
                    else if (posVisible) FollowCamera.Shake(10.0f, 0.45f);
                    break;
                }
            }
        }

        void HandleRicardoComboCue(Entry e, RicardoLoadoutView rv, Unit unit, RicardoCombo combo,
            in SimEvent ev, bool own, bool hidden, bool posVisible, Vector3 origin, Quaternion rot)
        {
            if (RicardoCombo.TryDecodeThrowCollideCue(ev.SecondaryId, out _))
            {
                var at = RicardoEventWorldPos(e, ev.Position, 0.85f);
                PlayRicardoComboAudio(e, rv, unit, combo, ev.SecondaryId, at, origin, hidden, posVisible);
                if (posVisible)
                {
                    SpawnRicardoMdx(AbilityVisual.RicardoGoldImpactMdx, unit, at - Vector3.up * 0.65f, Quaternion.identity, 1.10f, 1.15f);
                    SpawnRicardoMdx(AbilityVisual.RicardoAcgMdx, unit, at, rot, 0.95f, 1.15f);
                    SpawnRicardoMdx(AbilityVisual.RicardoEnergyBurstMdx, unit, at, Quaternion.identity, 0.95f, 1.05f);
                    SpawnRicardoMdx(AbilityVisual.RicardoHitHeavyMdx, unit, at, rot, 0.85f, 1.30f);
                    SpawnRicardoMdx(AbilityVisual.RicardoBlackRockCrackMdx, unit, at - Vector3.up * 0.70f, Quaternion.identity, 1.40f, 1.25f);
                }
                if (own || posVisible || IsRicardoLocalParticipant(unit, combo != null ? combo.VictimId : -1))
                    FollowCamera.Shake(own ? 15.0f : 9.0f, 0.32f);
                return;
            }

            switch (ev.SecondaryId)
            {
                case RicardoCombo.CueDashStart:
                    PlayRicardoClip(e, unit, "walk", 1.85f, 0.55f, ignoresStun: true, ignoresInterrupt: true);
                    PlayRicardoComboAudio(e, rv, unit, combo, ev.SecondaryId, origin, origin, hidden, posVisible);
                    if (!hidden)
                    {
                        SpawnRicardoMdx(AbilityVisual.RicardoGuardSphereMdx, unit, origin + Vector3.up * 0.9f, rot, 0.60f, 1.30f);
                        SpawnRicardoMdx(AbilityVisual.RicardoShikiDashMdx, unit, origin + Vector3.up * 0.6f, rot, 0.70f, 1.40f);
                        SpawnRicardoMdx(AbilityVisual.RicardoSkyBoltMdx, unit, origin, Quaternion.identity, 0.80f, 1.25f);
                        SpawnRicardoMdx(AbilityVisual.RicardoBackDashMdx, unit, origin, rot, 0.55f, 1.25f);
                    }
                    break;
                case RicardoCombo.CueGrab:
                    PlayRicardoClip(e, unit, "spell_slam_three", 0.0f, 0.50f, ignoresStun: true, ignoresInterrupt: true, startTime: 0.14f, fade: 0.04f);
                    var grabPos = RicardoEventWorldPos(e, ev.Position, 0.95f);
                    PlayRicardoComboAudio(e, rv, unit, combo, ev.SecondaryId, grabPos, origin, hidden, posVisible);
                    if (posVisible)
                    {
                        SpawnRicardoMdx(AbilityVisual.RicardoHitHeavyMdx, unit, grabPos, rot, 0.85f, 1.35f);
                        SpawnRicardoMdx(AbilityVisual.RicardoDajiPurpleMdx, unit, grabPos, rot, 1.00f, 1.25f);
                        SpawnRicardoMdx(AbilityVisual.RicardoAcgMdx, unit, grabPos, rot, 0.85f, 1.05f);
                        SpawnRicardoMdx(AbilityVisual.RicardoEnergyBurstMdx, unit, grabPos, Quaternion.identity, 0.85f, 0.95f);
                        SpawnRicardoMdx(AbilityVisual.RicardoDarkDustFastMdx, unit, grabPos - Vector3.up * 0.8f, Quaternion.identity, 1.10f, 1.20f);
                    }
                    if (own) FollowCamera.Shake(12.0f, 0.28f);
                    break;
                case RicardoCombo.CueThrow:
                    // spell_two 0.72..1.25s is a coiled full-body forward heave-throw (spell_throw teleports 4m up).
                    PlayRicardoClip(e, unit, "spell_two", 1.65f, 0.42f, ignoresStun: true, ignoresInterrupt: true, startTime: 0.72f, fade: 0.03f);
                    PlayRicardoComboAudio(e, rv, unit, combo, ev.SecondaryId, origin, origin, hidden, posVisible);
                    if (!hidden)
                    {
                        var throwPos = origin + e.Transform.forward * 0.95f + Vector3.up * 0.95f;
                        SpawnRicardoMdx(AbilityVisual.RicardoThrowArcMdx, unit, throwPos, rot, 1.05f, 1.40f);
                        SpawnRicardoMdx(AbilityVisual.RicardoOpmPurpleMdx, unit, origin + e.Transform.forward * 0.85f + Vector3.up * 0.25f, rot, 1.15f, 1.35f);
                        SpawnRicardoMdx(AbilityVisual.RicardoPunchSweepMdx, unit, throwPos, rot, 0.85f, 1.35f);
                    }
                    if (own) FollowCamera.Shake(13.0f, 0.28f);
                    break;
                case RicardoCombo.CueChargeStart:
                    PlayRicardoClip(e, unit, "spell_one", 1.22f, (combo != null ? combo.ChargeDuration : 0.95f) + 0.20f,
                        ignoresStun: true, ignoresInterrupt: true, startTime: 0.14f, fade: 0.05f);
                    PlayRicardoComboAudio(e, rv, unit, combo, ev.SecondaryId, origin, origin, hidden, posVisible);
                    if (!hidden)
                    {
                        SpawnRicardoMdx(AbilityVisual.RicardoHairChargeMdx, unit, origin + Vector3.up * 0.25f, rot, 1.00f, 1.35f);
                        SpawnRicardoMdx(AbilityVisual.RicardoLightningRadialMdx, unit, origin + Vector3.up * 0.20f, Quaternion.identity, 0.95f, 1.25f);
                        SpawnRicardoMdx(AbilityVisual.RicardoDarkDustFastMdx, unit, origin + Vector3.up * 0.10f, Quaternion.identity, 1.05f, 1.25f);
                    }
                    if (own) FollowCamera.Shake(6.5f, 0.25f);
                    break;
                case RicardoCombo.CueChargePulse:
                    PlayRicardoComboAudio(e, rv, unit, combo, ev.SecondaryId, origin, origin, hidden, posVisible);
                    if (!hidden)
                    {
                        SpawnRicardoMdx(AbilityVisual.RicardoSkyBoltMdx, unit, origin, Quaternion.identity, 0.85f, 1.25f);
                        SpawnRicardoMdx(AbilityVisual.RicardoLightningRadialMdx, unit, origin + Vector3.up * 0.20f, Quaternion.identity, 0.90f, 1.40f);
                        SpawnRicardoMdx(AbilityVisual.RicardoGroundFlashMdx, unit, origin + Vector3.up * 0.10f, Quaternion.identity, 0.85f, 1.15f);
                    }
                    if (own) FollowCamera.Shake(8.5f, 0.22f);
                    break;
                case RicardoCombo.CueSkyLeap:
                    PlayRicardoClip(e, unit, "spell_four_two", 0.85f, 1.85f, ignoresStun: true, ignoresInterrupt: true, fade: 0.04f);
                    PlayRicardoComboAudio(e, rv, unit, combo, ev.SecondaryId, origin, origin, hidden, posVisible);
                    if (!hidden)
                    {
                        SpawnRicardoMdx(AbilityVisual.RicardoSkyBoltMdx, unit, origin, Quaternion.identity, 0.95f, 1.40f);
                        SpawnRicardoMdx(AbilityVisual.RicardoBackDashMdx, unit, origin, rot, 0.75f, 1.35f);
                        SpawnRicardoMdx(AbilityVisual.RicardoChargeMdx, unit, RicardoBonePos(e, rv.RightFoot, 0.2f), rot, 0.85f, 1.25f, rv.RightFoot);
                    }
                    break;
                case RicardoCombo.CueDiveStart:
                    var diveTarget = RicardoEventWorldPos(e, ev.Position, 0.15f);
                    PlayRicardoComboAudio(e, rv, unit, combo, ev.SecondaryId, diveTarget, origin, hidden, posVisible);
                    if (posVisible)
                    {
                        SpawnRicardoMdx(AbilityVisual.RicardoDivePillarsMdx, unit, diveTarget, Quaternion.identity, 1.20f, 1.50f);
                        SpawnRicardoMdx(AbilityVisual.RicardoSkyBoltMdx, unit, diveTarget, Quaternion.identity, 0.95f, 1.45f);
                        SpawnRicardoMdx(AbilityVisual.RicardoThrowArcMdx, unit, origin, rot, 0.70f, 1.35f);
                    }
                    break;
                case RicardoCombo.CueImpact:
                    var g = RicardoEventWorldPos(e, ev.Position, 0.10f);
                    PlayRicardoComboAudio(e, rv, unit, combo, ev.SecondaryId, g, origin, hidden, posVisible);
                    if (posVisible)
                    {
                        if (!hidden)
                            SpawnRicardoMdx(AbilityVisual.RicardoChargeMdx, unit, RicardoBonePos(e, rv.RightFoot, 0.2f), rot, 0.80f, 1.30f, rv.RightFoot);
                        SpawnRicardoMdx(AbilityVisual.RicardoDivePillarsMdx, unit, g, Quaternion.identity, 1.90f, 1.65f);
                        SpawnRicardoMdx(AbilityVisual.RicardoCrystalBurstMdx, unit, g, Quaternion.identity, 1.90f, 1.65f);
                        SpawnRicardoMdx(AbilityVisual.RicardoLightningRadialMdx, unit, g + Vector3.up * 0.20f, Quaternion.identity, 1.80f, 1.65f);
                        SpawnRicardoMdx(AbilityVisual.RicardoSkyBoltMdx, unit, g, Quaternion.identity, 1.60f, 1.60f);
                        SpawnRicardoMdx(AbilityVisual.RicardoSaberPurpleMdx, unit, g, Quaternion.identity, 1.90f, 1.60f);
                        SpawnRicardoMdx(AbilityVisual.RicardoZarakiCrackMdx, unit, g, Quaternion.identity, 2.50f, 1.75f);
                        SpawnRicardoMdx(AbilityVisual.RicardoDarkFlashMdx, unit, g + Vector3.up * 0.40f, Quaternion.identity, 1.60f, 1.60f);
                        SpawnRicardoMdx(AbilityVisual.RicardoKamniLiteMdx, unit, g, Quaternion.identity, 1.90f, 1.60f);
                        SpawnRicardoMdx(AbilityVisual.RicardoDustGaraaMdx, unit, g, Quaternion.identity, 2.00f, 1.65f);
                        SpawnRicardoMdx(AbilityVisual.RicardoKyaruPurpleMdx, unit, g + Vector3.up * 0.30f, Quaternion.identity, 1.80f, 1.70f);
                        SpawnRicardoMdx(AbilityVisual.RicardoT1Mdx, unit, g, Quaternion.identity, 2.20f, 1.70f);
                        SpawnRicardoMdx(AbilityVisual.RicardoOpmPurpleMdx, unit, g, Quaternion.identity, 1.90f, 1.65f);
                        SpawnRicardoMdx(AbilityVisual.RicardoShockwaveBMdx, unit, g + Vector3.up * 0.10f, Quaternion.identity, 1.70f, 1.65f);
                        SpawnRicardoMdx(AbilityVisual.RicardoPurpleWaveMdx, unit, g + Vector3.up * 0.25f, Quaternion.identity, 1.65f, 1.55f);
                    }
                    if (own || posVisible || IsRicardoLocalParticipant(unit, combo != null ? combo.VictimId : -1))
                        FollowCamera.Shake(own ? 24.0f : 14.0f, 0.60f);
                    break;
            }
        }
    }
}
