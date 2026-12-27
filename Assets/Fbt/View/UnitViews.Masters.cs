using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed partial class MasterLoadoutView : IUnitLoadoutView
        {
            public Transform Gun, HandHit, Gems, LeftHand;
            public VfxPlayer.Effect SealQPreview, IlyaCastFx, HeraclesAppearFx, HeraclesRoarFx, LenCastVortexFx;
            public int SeenSealQPreview, SeenSealQArrival, SeenSealD;
            public int SeenKiritsuguDash, SeenKiritsuguShot, SeenKiritsuguHit;
            public float KiritsuguHideRemaining;
            public bool RinCastAnimActive;
            public bool DarkSakuraCastAnimActive;
            public string DarkSakuraCastClip;
            public bool LenOrbCastAnimActive;
            public long LastStormExitOwnTick = -1;
            public int SeenIlyaStart, SeenIlyaComplete;
            public int SeenHeraclesSummon, SeenHeraclesRoar, SeenHeraclesCharge, SeenHeraclesGrab, SeenHeraclesFollowup, SeenHeraclesSlam;
            public HeraclesStage SeenHeraclesStage;
            public bool HeraclesFollowupRingSpawned;
            public float HeraclesDragDustAccum;
            public int SeenLenSummon, SeenLenCatDash, SeenLenCatHit, SeenLenPause, SeenLenCarry, SeenLenTrapHit;

            public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
            {
                SeenSealQPreview = SealDelayedTeleport.Of(unit)?.PreviewEvent ?? 0;
                SeenSealQArrival = SealDelayedTeleport.Of(unit)?.ArrivalEvent ?? 0;
                SeenSealD = SealProtection.Of(unit)?.ProtectEvent ?? 0;

                var ks = KiritsuguShot.Of(unit);
                SeenKiritsuguDash = ks?.DashEvent ?? 0;
                SeenKiritsuguShot = ks?.ShotEvent ?? 0;
                SeenKiritsuguHit = ks?.HitEvent ?? 0;
                if (resetActive) { KiritsuguHideRemaining = 0f; RinCastAnimActive = false; DarkSakuraCastAnimActive = false; DarkSakuraCastClip = null; LenOrbCastAnimActive = false; LastStormExitOwnTick = -1; }

                var ib = IlyasvielBlessing.Of(unit);
                SeenIlyaStart = ib?.CastStartEvent ?? 0;
                SeenIlyaComplete = ib?.CompleteEvent ?? 0;

                var hc = HeraclesCharge.Of(unit) ?? HeraclesCharge.Of(drawnWorld?.GetUnit(unit.OwnerUnitId));
                SeenHeraclesSummon = hc?.SummonEvent ?? 0;
                SeenHeraclesRoar = hc?.RoarEvent ?? 0;
                SeenHeraclesCharge = hc?.ChargeEvent ?? 0;
                SeenHeraclesGrab = hc?.GrabEvent ?? 0;
                SeenHeraclesFollowup = hc?.FollowupStartEvent ?? 0;
                SeenHeraclesSlam = hc?.SlamEvent ?? 0;
                SeenHeraclesStage = hc?.Stage ?? HeraclesStage.None;
                if (resetActive)
                {
                    HeraclesFollowupRingSpawned = hc != null && hc.Stage == HeraclesStage.FollowupSlam
                        && hc.StageElapsed >= HeraclesCharge.FollowupRingTime;
                    HeraclesDragDustAccum = 0f;
                }

                var ld = LenDream.Of(unit);
                var lcd = LenCatDash.Of(unit);
                SeenLenSummon = ld?.SummonEvent ?? 0;
                SeenLenCatDash = lcd?.CatDashEvent ?? 0;
                SeenLenCatHit = lcd?.CatHitEvent ?? 0;
                SeenLenPause = lcd?.PauseEvent ?? 0;
                SeenLenCarry = lcd?.CarryDashEvent ?? 0;
                SeenLenTrapHit = lcd?.TrapHitEvent ?? 0;
            }

            public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
            {
                SealQPreview?.Destroy(); SealQPreview = null;
                IlyaCastFx?.Destroy(); IlyaCastFx = null;
                HeraclesAppearFx?.Destroy(); HeraclesAppearFx = null;
                HeraclesRoarFx?.Destroy(); HeraclesRoarFx = null;
                LenCastVortexFx?.Destroy(); LenCastVortexFx = null;
                HeraclesFollowupRingSpawned = false; HeraclesDragDustAccum = 0f;
                KiritsuguHideRemaining = 0f;
                RinCastAnimActive = false;
                DarkSakuraCastAnimActive = false;
                DarkSakuraCastClip = null;
                LenOrbCastAnimActive = false;
                CleanupShiro();
            }

            static void HandleDarkSakuraGiantCue(
                UnitViews owner, Entry e, Unit unit,
                DarkSakuraShadowGiant dsg, in SimEvent ev, bool own, bool hidden)
            {
                bool posVisible = own || ev.Position == default || owner.IsPointVisible(ev.Position);
                var worldPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                var ownUnit = owner.boundClient?.World?.GetUnit(owner.boundClient.OwnUnitId);
                HudChrome.ResolveTeamRelation(unit, ownUnit, out bool friendly, out _);
                if (own) friendly = true;

                switch (ev.SecondaryId)
                {
                    case DarkSakuraShadowGiant.CueCastStart:
                    {
                        if (!hidden)
                        {
                            var world = owner.boundClient?.World;
                            bool sakuraModel = world == null || world.Rounds.AngraMainyu.IsDarkSakuraModelUnlocked;
                            PlaySound(e, sakuraModel ? "Masters/sakura_f_voice" : "Masters/sakura_stage_shadow");
                        }
                        break;
                    }
                    case DarkSakuraShadowGiant.CueGiantSummon:
                    {
                        if (posVisible)
                            owner.PlayPositionalSound("Masters/sakura_f_summon", worldPos, unit.TimeScale, unit.Id, volumeScale: 1.0f, minDist: 24f, maxDist: 115f);
                        break;
                    }
                    case DarkSakuraShadowGiant.CueGiantSlam:
                    {
                        if (posVisible)
                        {
                            owner.PlayPositionalSound("Masters/sakura_f_slam", worldPos, unit.TimeScale, unit.Id, volumeScale: 1.15f, minDist: 30f, maxDist: 130f);
                            DarkSakuraShadowGiantView.SpawnSlamImpact(owner.boundClient?.World, ev.Position, dsg.AoeRadius, friendly);

                            bool nearViewer = own || (ownUnit != null && ev.Position != default
                                && System.Numerics.Vector2.DistanceSquared(ownUnit.Position, ev.Position) <= 1150f * 1150f);
                            if (nearViewer)
                                FollowCamera.Shake(16f, 0.42f);
                        }
                        break;
                    }
                }
            }

            static void HandleDarkSakuraCorruptionCue(
                UnitViews owner, Entry e, Unit unit,
                DarkSakuraCorruption dsc, in SimEvent ev, bool own, bool hidden)
            {
                var world = owner.boundClient?.World;
                bool posVisible = own || ev.Position == default || owner.IsPointVisible(ev.Position);
                var worldPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                var ownUnit = world?.GetUnit(owner.boundClient.OwnUnitId);
                int ownTeam = ownUnit != null ? ownUnit.Team : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : 0);
                bool friendly = own || (ownUnit != null ? ownUnit.IsAlly(unit) : unit.Team == ownTeam);

                switch (ev.SecondaryId)
                {
                    case DarkSakuraCorruption.CueCastStart:
                    {
                        if (!hidden)
                            PlaySound(e, "Masters/sakura_r_voice");
                        if (posVisible)
                            DarkSakuraCorruptionView.SpawnCastPool(world, unit.Id, ev.Position, Mathf.Max(0.25f, dsc.CastTimeFor(unit)), friendly);
                        break;
                    }
                    case DarkSakuraCorruption.CueCorruptSummon:
                    {
                        if (posVisible)
                        {
                            DarkSakuraCorruptionView.SpawnSummonPortal(world, unit.Id, ev.Position, friendly);
                            owner.PlayPositionalSound("Masters/sakura_r_summon", worldPos, unit.TimeScale, unit.Id,
                                volumeScale: 1.0f, minDist: 26f, maxDist: 120f);

                            bool nearViewer = own || (ownUnit != null && ev.Position != default
                                && System.Numerics.Vector2.DistanceSquared(ownUnit.Position, ev.Position) <= 1000f * 1000f);
                            if (nearViewer)
                                FollowCamera.Shake(10f, 0.28f);
                        }
                        break;
                    }
                    case DarkSakuraCorruption.CueCorruptDied:
                    {
                        if (posVisible)
                        {
                            DarkSakuraCorruptionView.SpawnDeathDissolve(world, ev.Position, friendly);
                            owner.PlayPositionalSound("Masters/sakura_r_death", worldPos, unit.TimeScale, unit.Id,
                                volumeScale: 0.85f, minDist: 22f, maxDist: 95f);
                        }
                        break;
                    }
                    case DarkSakuraCorruption.CueGrailDevoured:
                    {
                        if (posVisible)
                        {
                            DarkSakuraCorruptionView.SpawnGrailDevour(world, ev.Position, friendly);
                            owner.PlayPositionalSound("Masters/sakura_r_capture", worldPos, unit.TimeScale, unit.Id,
                                volumeScale: own ? 1.0f : 0.75f, minDist: 26f, maxDist: 110f);
                        }
                        break;
                    }
                }
            }

            static void HandleDarkSakuraDevourCue(
                UnitViews owner, Entry e, Unit unit,
                DarkSakuraDevourCorpse dsd, in SimEvent ev, bool own, bool hidden)
            {
                var world = owner.boundClient?.World;
                bool posVisible = own || ev.Position == default || owner.IsPointVisible(ev.Position);
                var worldPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                var ownUnit = world?.GetUnit(owner.boundClient.OwnUnitId);
                int ownTeam = ownUnit != null ? ownUnit.Team : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : 0);
                bool friendly = own || (ownUnit != null ? ownUnit.IsAlly(unit) : unit.Team == ownTeam);

                switch (ev.SecondaryId)
                {
                    case DarkSakuraDevourCorpse.CueCastStart:
                    {
                        // Pure abyssal shadow-pull SFX (no Sakura speech!)
                        if (posVisible)
                            owner.PlayPositionalSound("Masters/sakura_devour_pull", worldPos, unit.TimeScale, unit.Id,
                                volumeScale: own ? 1.0f : 0.78f, minDist: 24f, maxDist: 110f);
                        break;
                    }
                    case DarkSakuraDevourCorpse.CueDevourComplete:
                    {
                        if (posVisible)
                        {
                            int targetHeroId = world?.GetMasterTargetHero(unit)?.Id ?? -1;
                            DarkSakuraDevourView.SpawnDevourComplete(world, unit.Id, ev.Position, targetHeroId, friendly);
                            owner.PlayPositionalSound("Masters/sakura_devour_gulp", worldPos, unit.TimeScale, unit.Id,
                                volumeScale: own ? 1.0f : 0.80f, minDist: 26f, maxDist: 115f);
                            bool nearViewer = own || (ownUnit != null && ev.Position != default
                                && System.Numerics.Vector2.DistanceSquared(ownUnit.Position, ev.Position) <= 950f * 950f);
                            if (nearViewer)
                                FollowCamera.Shake(7f, 0.22f);
                        }
                        break;
                    }
                    case DarkSakuraDevourCorpse.CueGrailDevoured:
                    {
                        if (posVisible)
                        {
                            DarkSakuraCorruptionView.SpawnGrailDevour(world, ev.Position, friendly);
                            owner.PlayPositionalSound("Masters/sakura_devour_gulp", worldPos, unit.TimeScale, unit.Id,
                                volumeScale: own ? 0.95f : 0.72f, minDist: 26f, maxDist: 110f);
                        }
                        break;
                    }
                }
            }

            static void HandleDarkSakuraPassiveCue(
                UnitViews owner, Entry e, Unit unit,
                DarkSakuraProvisionPassive dsp, in SimEvent ev, bool own, bool hidden)
            {
                var world = owner.boundClient?.World;
                bool posVisible = own || ev.Position == default || owner.IsPointVisible(ev.Position);
                if (!posVisible) return;

                var worldPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                var ownUnit = world?.GetUnit(owner.boundClient.OwnUnitId);
                int ownTeam = ownUnit != null ? ownUnit.Team : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : 0);
                bool friendly = own || (ownUnit != null ? ownUnit.IsAlly(unit) : unit.Team == ownTeam);

                switch (ev.SecondaryId)
                {
                    case DarkSakuraProvisionPassive.CueWormStart:
                    {
                        DarkSakuraWormView.SpawnTransformStart(world, ev.Position, friendly);
                        owner.PlayPositionalSound("Masters/sakura_devour_gulp", worldPos, unit.TimeScale, unit.Id,
                            volumeScale: own ? 1.0f : 0.85f, minDist: 26f, maxDist: 115f);
                        bool nearViewer = own || (ownUnit != null && ev.Position != default
                            && System.Numerics.Vector2.DistanceSquared(ownUnit.Position, ev.Position) <= 950f * 950f);
                        if (nearViewer)
                            FollowCamera.Shake(6.5f, 0.22f);
                        break;
                    }
                    case DarkSakuraProvisionPassive.CueWormEnd:
                    {
                        DarkSakuraWormView.SpawnReformBurst(world, ev.Position, friendly);
                        owner.PlayPositionalSound("Masters/sakura_r_summon", worldPos, unit.TimeScale, unit.Id,
                            volumeScale: own ? 0.78f : 0.60f, minDist: 22f, maxDist: 95f);
                        break;
                    }
                }
            }

            static void HandleRinFieldCue(
                UnitViews owner, MasterLoadoutView mv, Entry e, Unit unit,
                RinBoundedField rf, in SimEvent ev, bool own, bool hidden)
            {
                bool posVisible = own || ev.Position == default || owner.IsPointVisible(ev.Position);
                var worldPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                var ownUnit = owner.boundClient?.World?.GetUnit(owner.boundClient.OwnUnitId);
                HudChrome.ResolveTeamRelation(unit, ownUnit, out bool friendly, out _);
                if (own) friendly = true;

                switch (ev.SecondaryId)
                {
                    case RinBoundedField.CueCastStart:
                    {
                        if (!hidden)
                            PlaySound(e, "Masters/rin_f_gem_voice");
                        if (posVisible)
                        {
                            owner.SpawnTimedAoeRingFlash(
                                unit.Id, worldPos, rf.FieldRadius, Mathf.Max(0.25f, rf.CastTimeFor(unit)),
                                friendly ? new Color(0.18f, 0.76f, 1.00f, 0.48f) : new Color(0.98f, 0.16f, 0.22f, 0.48f),
                                friendly ? new Color(0.42f, 0.96f, 0.88f, 0.84f) : new Color(1.00f, 0.54f, 0.22f, 0.84f),
                                dashed: true, endScale: 1.0f);
                        }
                        break;
                    }
                    case RinBoundedField.CueFieldDeploy:
                    {
                        if (!hidden)
                        {
                            var hand = mv.Gems != null ? mv.Gems : (mv.Gun != null ? mv.Gun : e.Transform);
                            bool isBone = mv.Gems != null || mv.Gun != null;
                            var flash = owner.SpawnTimed(AbilityVisual.RinShotStartEffect, unit, unit.Id, hand, 0.45f, hand.position, e.Transform.rotation, boneAttachment: isBone);
                            flash?.SetControlPoint(1, e.Transform.position, e.Transform.rotation);
                        }
                        if (posVisible)
                        {
                            owner.PlayPositionalSound("Masters/rin_f_gem", worldPos, unit.TimeScale, unit.Id, volumeScale: 1.0f, minDist: 22f, maxDist: 105f);
                            owner.SpawnTimedAoeRingFlash(
                                unit.Id, worldPos, rf.FieldRadius, 0.42f,
                                friendly ? new Color(0.18f, 0.76f, 1.00f, 0.62f) : new Color(0.98f, 0.14f, 0.18f, 0.62f),
                                friendly ? new Color(0.98f, 0.88f, 0.44f, 0.92f) : new Color(1.00f, 0.56f, 0.24f, 0.92f),
                                dashed: false, endScale: 1.08f);
                        }
                        break;
                    }
                    case RinBoundedField.CueBoundaryBlast:
                    {
                        RinBoundedFieldView.NotifyImpact(unit.Id, worldPos);
                        if (posVisible)
                        {
                            owner.PlayPositionalSound("Masters/rin_f_hit", worldPos, unit.TimeScale, unit.Id, volumeScale: 1.0f, minDist: 20f, maxDist: 95f);
                            SpawnRinGemExplosion(owner, unit, worldPos + Vector3.up * 0.85f);
                            owner.SpawnTimedAoeRingFlash(
                                unit.Id, worldPos, 115f, 0.36f,
                                friendly ? new Color(0.22f, 0.82f, 1.00f, 0.70f) : new Color(1.00f, 0.18f, 0.22f, 0.70f),
                                friendly ? new Color(0.96f, 0.92f, 0.54f, 0.96f) : new Color(1.00f, 0.62f, 0.26f, 0.96f),
                                dashed: false, endScale: 1.45f);
                        }
                        break;
                    }
                    case RinBoundedField.CueBoundaryBreak:
                    {
                        RinBoundedFieldView.NotifyImpact(unit.Id, worldPos);
                        if (posVisible)
                        {
                            owner.PlayPositionalSound("Masters/rin_f_hit", worldPos, unit.TimeScale * 1.15f, unit.Id, volumeScale: 0.92f, minDist: 20f, maxDist: 95f);
                            owner.SpawnTimed(AbilityVisual.RinShotStartEffect, unit, -1, null, 0.45f, worldPos + Vector3.up * 1.10f, Quaternion.identity, destroyImmediate: false);
                            owner.SpawnTimedAoeRingFlash(
                                unit.Id, worldPos, 110f, 0.36f,
                                new Color(1.00f, 0.84f, 0.44f, 0.58f),
                                new Color(1.00f, 0.96f, 0.78f, 0.94f),
                                dashed: true, endScale: 1.60f);
                        }
                        break;
                    }
                    case RinBoundedField.CueProjectileBlocked:
                    {
                        RinBoundedFieldView.NotifyImpact(unit.Id, worldPos);
                        if (posVisible)
                        {
                            owner.PlayPositionalSound("Masters/rin_f_hit", worldPos, unit.TimeScale, unit.Id, volumeScale: 0.62f, minDist: 16f, maxDist: 80f);
                            owner.SpawnTimed(AbilityVisual.RinShotStartEffect, unit, -1, null, 0.40f, worldPos + Vector3.up * 1.15f, Quaternion.identity, destroyImmediate: false);
                            owner.SpawnTimedAoeRingFlash(
                                unit.Id, worldPos, 72f, 0.26f,
                                friendly ? new Color(0.24f, 0.90f, 0.94f, 0.55f) : new Color(0.98f, 0.14f, 0.28f, 0.55f),
                                friendly ? new Color(0.86f, 0.98f, 1.00f, 0.90f) : new Color(1.00f, 0.60f, 0.30f, 0.90f),
                                dashed: false, endScale: 1.35f);
                        }
                        break;
                    }
                }
            }

            // RinStoneEffect's root particle is the intact flying gem model (lifespan 99s), while all 7 shatter/fire
            // explosion children live on EndCap. Trigger EndCap immediately and clear the root gem so only the burst plays.
            static void SpawnRinGemExplosion(UnitViews owner, Unit unit, Vector3 worldPos)
            {
                var fx = owner.SpawnTimed(AbilityVisual.RinStoneEffect, unit, -1, null, 1.5f, worldPos, Quaternion.identity, destroyImmediate: true);
                if (fx != null)
                {
                    fx.Stop();
                    fx.System?.Particles.Clear();
                }
            }
            static void HandleLenOrbCue(
                UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
            {
                bool posVisible = own || ev.Position == default || owner.IsPointVisible(ev.Position);
                var worldPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                var ownUnit = owner.boundClient?.World?.GetUnit(owner.boundClient.OwnUnitId);

                switch (ev.SecondaryId)
                {
                    case LenSleepOrb.CueCastStart:
                    {
                        if (!hidden) PlaySound(e, "Masters/len_r_cast");
                        var mv = EnsureMaster(e);
                        mv.LenCastVortexFx?.Destroy();
                        mv.LenCastVortexFx = null;
                        if (posVisible)
                        {
                            var orbCast = LenSleepOrb.Of(unit);
                            float castDur = orbCast != null ? Mathf.Max(0.2f, orbCast.CastTimeFor(unit)) : LenSleepOrb.DefaultCastTime;
                            var handBone = mv.LeftHand;
                            var handPos = handBone != null
                                ? handBone.position
                                : e.Transform.position + e.Transform.forward * 0.45f + Vector3.up * 1.05f;
                            // tx_paomo2213.mdx has a 2 s Death sequence that leaves a glowing purple star floating in midair;
                            // destroyImmediate ensures it vanishes cleanly on orb launch / cast end.
                            var castFx = owner.SpawnTimed(
                                AbilityVisual.LenSleepCastEffect, unit, unit.Id,
                                handBone, castDur, handPos, e.Transform.rotation,
                                boneAttachment: handBone != null, destroyImmediate: true);
                            castFx?.SetUniformScale(0.78f);
                            mv.LenCastVortexFx = castFx;
                            owner.SpawnTimedAoeRingFlash(
                                unit.Id, worldPos, 175f, castDur * 0.92f,
                                new Color(0.68f, 0.34f, 0.98f, 0.58f),
                                new Color(0.92f, 0.78f, 1.00f, 0.90f),
                                dashed: true, endScale: 0.45f);
                        }
                        break;
                    }
                    case LenSleepOrb.CueOrbLaunch:
                    {
                        if (e.LoadoutView is MasterLoadoutView mvLaunch)
                        {
                            mvLaunch.LenCastVortexFx?.Destroy();
                            mvLaunch.LenCastVortexFx = null;
                        }
                        if (posVisible)
                        {
                            owner.PlayPositionalSound("Masters/len_r_orb", worldPos, unit.TimeScale, unit.Id, volumeScale: 1.0f, minDist: 22f, maxDist: 105f);
                            owner.SpawnTimedAoeRingFlash(
                                unit.Id, worldPos, 150f, 0.34f,
                                new Color(0.70f, 0.36f, 0.98f, 0.68f),
                                new Color(0.95f, 0.84f, 1.00f, 0.95f),
                                dashed: false, endScale: 1.45f);
                        }
                        break;
                    }
                    case LenSleepOrb.CueMarkApplied:
                    {
                        if (posVisible)
                        {
                            owner.PlayPositionalSound("Masters/len_r_freeze", worldPos, unit.TimeScale, unit.Id, volumeScale: 0.95f, minDist: 22f, maxDist: 105f);
                            owner.SpawnTimed(AbilityVisual.LenSleepHitEffect, unit, -1, null, 1.40f, worldPos + Vector3.up * 0.95f, Quaternion.identity, destroyImmediate: false);
                            var burst = owner.SpawnTimed(AbilityVisual.LenSleepBubbleEffect, unit, -1, null, 0.55f, worldPos + Vector3.up * 0.95f, Quaternion.identity, destroyImmediate: false);
                            burst?.SetUniformScale(0.62f);
                            owner.SpawnTimedAoeRingFlash(
                                unit.Id, worldPos, 125f, 0.42f,
                                new Color(0.68f, 0.32f, 0.98f, 0.72f),
                                new Color(0.94f, 0.82f, 1.00f, 0.96f),
                                dashed: false, endScale: 1.55f);
                        }
                        break;
                    }
                    case LenSleepOrb.CueStormIntro:
                    {
                        var storm = LenSnowstorm.Of(unit);
                        var world = owner.boundClient?.World;
                        bool isParticipant = ownUnit != null && storm != null
                            && (ownUnit.Id == storm.HeroId || ownUnit.Id == storm.EnemyId);
                        float introDur = storm != null ? Mathf.Max(0.4f, storm.IntroDuration) : LenSnowstorm.DefaultIntroDuration;
                        float buildupDur = Mathf.Max(0.25f, introDur - LenSnowstorm.IntroShatterLeadTime);

                        if (isParticipant)
                        {
                            GameHud.TriggerScreenFlash(
                                new Color(0.76f, 0.72f, 0.98f, 0.24f),
                                new Color(0.88f, 0.93f, 1.00f, 0.08f),
                                buildupDur);
                            // 2D unmuffled cinematic transition audio so Len's spoken line (1.67 s) and ice buildup
                            // finish cleanly across the 1.25 s teleport into ZoneSnow without 3D rolloff or blizzard muffle.
                            owner.PlayPositionalSound("Masters/len_r_cast", worldPos, unit.TimeScale, unit.Id, volumeScale: 1.0f, spatial: false, bypassEnvironmentMuffle: true);
                            owner.PlayPositionalSound("Masters/len_r_freeze", worldPos, unit.TimeScale, unit.Id, volumeScale: 0.85f, spatial: false, bypassEnvironmentMuffle: true);
                        }
                        var mvIntro = EnsureMaster(e);
                        mvIntro.LenCastVortexFx?.Destroy();
                        mvIntro.LenCastVortexFx = null;
                        if (posVisible || isParticipant)
                        {
                            var fwd = storm != null && storm.LenIntroFacing.LengthSquared() > 1e-4f
                                ? new Vector3(storm.LenIntroFacing.X, 0f, storm.LenIntroFacing.Y).normalized
                                : e.Transform.forward;
                            // Gather purple dream-light right between Len's clasped hands (spell5) and destroy cleanly at shatter.
                            var vortexPos = worldPos + fwd * 0.30f + Vector3.up * 1.12f;
                            var vortex = owner.SpawnTimed(AbilityVisual.LenSleepCastEffect, unit, unit.Id, null, buildupDur, vortexPos, Quaternion.LookRotation(fwd), destroyImmediate: true);
                            vortex?.SetUniformScale(0.72f);
                            mvIntro.LenCastVortexFx = vortex;
                        }
                        var heroUnit = storm != null && storm.HeroId >= 0 ? world?.GetUnit(storm.HeroId) : null;
                        if (heroUnit != null && (isParticipant || owner.IsPointVisible(heroUnit.Position)))
                        {
                            var heroWorld = WorldScale.ToWorld(heroUnit.Position);
                            owner.SpawnTimedAoeRingFlash(
                                unit.Id, heroWorld, 140f, introDur,
                                new Color(0.66f, 0.54f, 0.98f, 0.48f),
                                new Color(0.92f, 0.97f, 1.00f, 0.88f),
                                dashed: true, endScale: 0.16f);
                        }
                        var enemyUnit = storm != null && storm.EnemyId >= 0 ? world?.GetUnit(storm.EnemyId) : null;
                        if (enemyUnit != null && (isParticipant || owner.IsPointVisible(enemyUnit.Position)))
                        {
                            var enemyWorld = WorldScale.ToWorld(enemyUnit.Position);
                            owner.SpawnTimedAoeRingFlash(
                                unit.Id, enemyWorld, 140f, introDur,
                                new Color(0.66f, 0.54f, 0.98f, 0.48f),
                                new Color(0.92f, 0.97f, 1.00f, 0.88f),
                                dashed: true, endScale: 0.16f);
                        }
                        break;
                    }
                    case LenSleepOrb.CueStormIntroShatter:
                    {
                        if (e.LoadoutView is MasterLoadoutView mvShatter)
                        {
                            mvShatter.LenCastVortexFx?.Destroy();
                            mvShatter.LenCastVortexFx = null;
                        }
                        var storm = LenSnowstorm.Of(unit);
                        bool isParticipant = ownUnit != null && storm != null
                            && (ownUnit.Id == storm.HeroId || ownUnit.Id == storm.EnemyId);
                        if (isParticipant)
                        {
                            GameHud.TriggerGlassShatter(0.56f);
                            GameHud.TriggerScreenFlash(
                                new Color(0.90f, 0.96f, 1.00f, 0.24f),
                                new Color(0.97f, 0.99f, 1.00f, 0.90f),
                                LenSnowstorm.IntroShatterLeadTime + 0.04f);
                            owner.PlayPositionalSound("Masters/len_r_mirror_shatter", worldPos, unit.TimeScale, unit.Id, volumeScale: 1.0f, spatial: false, bypassEnvironmentMuffle: true);
                            owner.PlayPositionalSound("Masters/len_r_shatter", worldPos, unit.TimeScale, unit.Id, volumeScale: 0.92f, spatial: false, bypassEnvironmentMuffle: true);
                            FollowCamera.Shake(14f, 0.36f);
                        }
                        else if (posVisible)
                        {
                            // Bystanders get the crisp visual shatter snap 0.26 s later on CueStormEnterOrigin (exact vanish tick).
                            owner.PlayPositionalSound("Masters/len_r_freeze", worldPos, unit.TimeScale, unit.Id, volumeScale: 0.55f, minDist: 22f, maxDist: 90f);
                        }
                        break;
                    }
                    case LenSleepOrb.CueStormEnterOrigin:
                    {
                        var storm = LenSnowstorm.Of(unit);
                        bool isParticipant = ownUnit != null && storm != null
                            && (ownUnit.Id == storm.HeroId || ownUnit.Id == storm.EnemyId);
                        if (!isParticipant && posVisible)
                        {
                            owner.PlayPositionalSound("Masters/len_r_mirror_shatter", worldPos, unit.TimeScale, unit.Id, volumeScale: 0.90f, minDist: 26f, maxDist: 105f);
                            LenSnowTransitionFx.SpawnShatterSnap(worldPos + Vector3.up * 1.10f, scale: 1.02f);
                            owner.SpawnTimedAoeRingFlash(
                                unit.Id, worldPos, 138f, 0.20f,
                                new Color(0.74f, 0.90f, 1.00f, 0.70f),
                                new Color(0.98f, 0.99f, 1.00f, 0.95f),
                                dashed: false, endScale: 1.44f);
                        }
                        break;
                    }
                    case LenSleepOrb.CueStormEnter:
                    {
                        var storm = LenSnowstorm.Of(unit);
                        var world = owner.boundClient?.World;
                        bool isParticipant = ownUnit != null && storm != null
                            && (ownUnit.Id == storm.HeroId || ownUnit.Id == storm.EnemyId);
                        if (isParticipant)
                        {
                            GameHud.TriggerScreenFlash(
                                new Color(0.95f, 0.98f, 1.00f, 0.92f),
                                new Color(0.84f, 0.93f, 1.00f, 0.0f),
                                0.48f);
                            owner.PlayPositionalSound("Masters/len_r_freeze", worldPos, unit.TimeScale, unit.Id, volumeScale: 0.95f, spatial: false, bypassEnvironmentMuffle: true);
                            FollowCamera.Shake(10f, 0.28f);
                        }
                        if (posVisible || isParticipant)
                        {
                            var hUnit = storm != null && storm.HeroId >= 0 ? world?.GetUnit(storm.HeroId) : null;
                            var eUnit = storm != null && storm.EnemyId >= 0 ? world?.GetUnit(storm.EnemyId) : null;
                            if (hUnit != null)
                                LenSnowTransitionFx.SpawnShatterSnap(WorldScale.ToWorld(hUnit.Position) + Vector3.up * 1.15f, scale: 0.95f);
                            if (eUnit != null)
                                LenSnowTransitionFx.SpawnShatterSnap(WorldScale.ToWorld(eUnit.Position) + Vector3.up * 1.15f, scale: 0.95f);
                        }
                        break;
                    }
                    case LenSleepOrb.CueStormExit:
                    {
                        bool nearOwn = ownUnit != null
                            && Vector3.Distance(WorldScale.ToWorld(ownUnit.Position), worldPos) < 3.0f;
                        if (nearOwn)
                        {
                            var mvExit = EnsureMaster(e);
                            if (mvExit.LastStormExitOwnTick != ev.Tick)
                            {
                                mvExit.LastStormExitOwnTick = ev.Tick;
                                GameHud.TriggerGlassShatter(0.36f);
                                GameHud.TriggerScreenFlash(
                                    new Color(0.92f, 0.97f, 1.00f, 0.78f),
                                    new Color(0.86f, 0.94f, 1.00f, 0.0f),
                                    0.42f);
                                FollowCamera.Shake(8f, 0.24f);
                                owner.PlayPositionalSound("Masters/len_r_mirror_shatter", worldPos, unit.TimeScale, unit.Id, volumeScale: 0.88f, spatial: false, bypassEnvironmentMuffle: true);
                            }
                        }
                        if (posVisible || nearOwn)
                        {
                            if (!nearOwn)
                                owner.PlayPositionalSound("Masters/len_r_mirror_shatter", worldPos, unit.TimeScale, unit.Id, volumeScale: 0.85f, minDist: 26f, maxDist: 105f);
                            LenSnowTransitionFx.SpawnShatterSnap(worldPos + Vector3.up * 1.10f, scale: 0.90f);
                            owner.SpawnTimedAoeRingFlash(
                                unit.Id, worldPos, 130f, 0.20f,
                                new Color(0.74f, 0.90f, 1.00f, 0.68f),
                                new Color(0.98f, 0.99f, 1.00f, 0.94f),
                                dashed: false, endScale: 1.40f);
                        }
                        break;
                    }
                }
            }
        }

        static MasterLoadoutView EnsureMaster(Entry e)
        {
            if (e.LoadoutView is MasterLoadoutView mv) return mv;
            mv = new MasterLoadoutView();
            e.LoadoutView = mv;
            return mv;
        }

        static void CopyMasterCounters(Entry from, Entry to)
        {
            to.SeenEventId = from.SeenEventId;
            to.SeenCastSeq = from.SeenCastSeq;
            to.SeenExecuteSeq = from.SeenExecuteSeq;
            to.SeenDashEndSeq = from.SeenDashEndSeq;
            if (from.LoadoutView is MasterLoadoutView src)
            {
                var dst = EnsureMaster(to);
                dst.SeenSealQPreview = src.SeenSealQPreview;
                dst.SeenSealQArrival = src.SeenSealQArrival;
                dst.SeenSealD = src.SeenSealD;
                dst.SeenLenSummon = src.SeenLenSummon;
                dst.SeenLenCatDash = src.SeenLenCatDash;
                dst.SeenLenCatHit = src.SeenLenCatHit;
                dst.SeenLenPause = src.SeenLenPause;
                dst.SeenLenCarry = src.SeenLenCarry;
                dst.SeenLenTrapHit = src.SeenLenTrapHit;
            }
            to.Resync = false;
        }

        void ShowKiritsuguMark(Entry e, Unit unit, bool hidden)
        {
            bool marked = !hidden && unit.IsTargetable && KiritsuguBulletModifier.Of(unit) != null;
            var overhead = e.Transform.position + Vector3.up * (e.HeadHeight + 0.35f);
            SyncLoopEffect(ref e.KiritsuguMark, marked, AbilityVisual.KiritsuguMarkEffect, unit.Id,
                overhead, Quaternion.identity, destroyOnEnd: hidden || !unit.IsAlive);
        }

        void ShowLenSleepMark(Entry e, Unit unit, bool hidden)
        {
            bool marked = !hidden && unit.IsTargetable && LenSleepMarkModifier.Of(unit) != null;
            // HeadHeight includes +0.35 m bar clearance, and sleeptarget.mdx vertices start at Z=+15..+51 WC3 u above origin.
            var overhead = e.Transform.position + Vector3.up * (e.HeadHeight - 0.42f);
            SyncLoopEffect(ref e.LenSleepMark, marked, AbilityVisual.LenSleepMarkEffect, unit.Id,
                overhead, Quaternion.identity, destroyOnEnd: hidden || !unit.IsAlive);
            if (e.LenSleepMark != null) e.LenSleepMark.SetUniformScale(1.65f);
        }

        void ShowShiroAvalonAura(Entry e, Unit unit, bool hidden)
        {
            // Avalon sanctuary renders via our custom 3D golden Fresnel dome shader in UnitViews.Shiro.cs;
            // keep legacy particle slot cleanly destroyed so no red/blue Linken's sphere overlaps it.
            if (e.ShiroAvalonFx != null) { e.ShiroAvalonFx.Destroy(); e.ShiroAvalonFx = null; }
        }

        void QueueLenSnowstormIntroCamera(Simulation drawnWorld, Unit lenMaster, LenSnowstorm storm, Unit viewer)
        {
            if (viewer == null || storm == null || storm.Stage != LenSnowstormStage.Intro) return;
            bool isLenPlayer = viewer.Id == storm.HeroId;
            bool isEnemyTarget = viewer.Id == storm.EnemyId;
            if (!isLenPlayer && !isEnemyTarget) return;

            float t = Mathf.Clamp01(storm.IntroElapsed / Mathf.Max(0.1f, storm.IntroDuration));
            float ease = t * t * (3f - 2f * t);

            // Both Len's player AND the marked enemy target push in on Master Len's front 3/4 portrait.
            var anchorSim = storm.LenIntroPos;
            var f = storm.LenIntroFacing.LengthSquared() > 1e-4f
                ? new Vector3(storm.LenIntroFacing.X, 0f, storm.LenIntroFacing.Y).normalized
                : Vector3.forward;
            float sideAngle = isLenPlayer ? 18f : -16f;
            var lookForward = Quaternion.Euler(0f, sideAngle, 0f) * f;
            const float distStart = 4.80f;
            const float distEnd = 2.40f;
            const float heightStart = 1.82f;
            const float heightEnd = 1.42f;
            const float lookHeight = 1.15f;
            const float fovStart = 74f;
            const float fovEnd = 52f;
            float rollStart = isLenPlayer ? 8f : -7f;

            Vector3 anchorWorld = WorldScale.ToWorld(anchorSim);
            float desiredDist = Mathf.Lerp(distStart, distEnd, ease);
            float clearance = MeasureSideCameraNavClearance(drawnWorld?.Nav, anchorSim, lookForward, desiredDist);
            float dist = Mathf.Max(1.65f, clearance);
            float camHeight = Mathf.Lerp(heightStart, heightEnd, ease);

            Vector3 camPos = anchorWorld + lookForward * dist + Vector3.up * camHeight;
            Vector3 lookTarget = anchorWorld + Vector3.up * lookHeight;

            QueueSideComboCamera(new SideComboCamera
            {
                Active = true,
                Position = camPos,
                LookTarget = lookTarget,
                SmoothRate = 18f,
                SnapOnEnter = true,
                SnapImmediate = false,
                Fov = Mathf.Lerp(fovStart, fovEnd, ease),
                Roll = Mathf.Lerp(rollStart, 0f, ease),
                ExitRevealZoom = 0.66f,
                ExitRevealFov = 70f,
            });
        }

        bool ShowMasterAndCompanions(Entry e, Simulation drawnWorld, Unit unit, bool localOwned, bool hidden, Unit viewer, float unitSpeed)
        {
            if (unit.Kind == UnitKind.Summon && unit.Loadout == Loadouts.HeraclesSummon)
                return ShowHeraclesSummon(e, drawnWorld, unit, localOwned, hidden, viewer);
            if (unit.Kind == UnitKind.Decoy && unit.Loadout == Loadouts.HeroDecoy)
                return ShowHeroDecoy(e, drawnWorld, unit, hidden, unitSpeed);
            if (unit.Kind != UnitKind.Master) return false;

            var mv = EnsureMaster(e);
            var hero = drawnWorld.GetMasterTargetHero(unit);
            var heroEntry = hero != null && hero.Id >= 0 && hero.Id < entries.Count ? entries[hero.Id] : null;
            bool heroVisible = heroEntry != null && !heroEntry.HiddenByFog && heroEntry.Transform.gameObject.activeSelf;

            if (SealDelayedTeleport.Of(unit) is SealDelayedTeleport sq)
            {
                if (sq.PreviewEvent < mv.SeenSealQPreview) mv.SeenSealQPreview = sq.PreviewEvent;
                if (sq.ArrivalEvent < mv.SeenSealQArrival) mv.SeenSealQArrival = sq.ArrivalEvent;
                bool allyView = viewer != null && unit.IsAlly(viewer);
                if (sq.PreviewEvent > mv.SeenSealQPreview)
                {
                    mv.SeenSealQPreview = sq.PreviewEvent;
                    mv.SealQPreview?.Destroy();
                    mv.SealQPreview = null;
                    if (allyView && sq.PendingRemaining > 0f && heroEntry != null)
                    {
                        var dest = WorldScale.ToWorld(sq.Destination);
                        var fwd = new Vector3(sq.PreviewFacing.X, 0f, sq.PreviewFacing.Y);
                        var rot = fwd.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(fwd) : Quaternion.identity;
                        var fx = VfxPlayer.Play(AbilityVisual.SealQPreviewEffect, dest, rot);
                        if (fx != null)
                        {
                            fx.BindClock(hero.Id);
                            BindParticleModel(fx, heroEntry);
                            fx.SetControlPoint(0, dest, rot);
                            fx.SetControlPoint(1, dest, rot);
                            VfxPlayer.SetControlPointValue(fx, 2, Vector3.one * 255f);
                            VfxPlayer.SetControlPointValue(fx, 4, new Vector3(1f, 0f, 0f));
                            fx.SetControlPoint(5, dest, rot);
                            mv.SealQPreview = fx;
                        }
                    }
                }
                if (sq.PendingRemaining <= 0f && mv.SealQPreview != null)
                {
                    mv.SealQPreview.Stop();
                    mv.SealQPreview = null;
                }
                if (sq.ArrivalEvent > mv.SeenSealQArrival)
                {
                    mv.SeenSealQArrival = sq.ArrivalEvent;
                    if (heroVisible)
                        SpawnTimed(AbilityVisual.SealQWEffect, hero, hero.Id, heroEntry.Transform, 3f, heroEntry.Transform.position, heroEntry.Transform.rotation);
                }
            }

            if (SealProtection.Of(unit) is SealProtection sd)
            {
                if (sd.ProtectEvent < mv.SeenSealD) mv.SeenSealD = sd.ProtectEvent;
                if (sd.ProtectEvent > mv.SeenSealD)
                {
                    mv.SeenSealD = sd.ProtectEvent;
                    if (heroVisible)
                    {
                        var hitAt = heroEntry.HitLocation != null ? heroEntry.HitLocation : heroEntry.Transform;
                        var fx = SpawnTimed(AbilityVisual.SealDEffect, hero, hero.Id, hitAt, 2f, hitAt.position, hitAt.rotation, boneAttachment: heroEntry.HitLocation != null);
                        fx?.SetControlPoint(1, hitAt.position, hitAt.rotation);
                    }
                }
            }

            if (KiritsuguShot.Of(unit) is KiritsuguShot ks)
            {
                if (ks.DashEvent < mv.SeenKiritsuguDash) mv.SeenKiritsuguDash = ks.DashEvent;
                if (ks.ShotEvent < mv.SeenKiritsuguShot) mv.SeenKiritsuguShot = ks.ShotEvent;
                if (ks.HitEvent < mv.SeenKiritsuguHit) mv.SeenKiritsuguHit = ks.HitEvent;

                if (ks.DashEvent > mv.SeenKiritsuguDash)
                {
                    mv.SeenKiritsuguDash = ks.DashEvent;
                    if (!hidden)
                    {
                        mv.KiritsuguHideRemaining = 0.03f;
                        PlaySound(e, "Masters/kiritsugu_f");
                        var dashFx = SpawnTimed(AbilityVisual.KiritsuguDashEffect, unit, unit.Id, e.Transform, 1.0f, e.Transform.position, e.Transform.rotation, followDashClock: true);
                        if (dashFx != null)
                        {
                            BindParticleModel(dashFx, e);
                            dashFx.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
                            dashFx.SetControlPoint(1, e.Transform.position, e.Transform.rotation);
                        }
                        if (!ks.IsAmbush) PlayFromStart(e, "spell_5", (1.33f / 1.1f) * unit.TimeScale, unit.TimeScale);
                        else PlayFromStart(e, "spell_7", 0f, unit.TimeScale);
                    }
                }
                if (ks.ShotEvent > mv.SeenKiritsuguShot)
                {
                    mv.SeenKiritsuguShot = ks.ShotEvent;
                    if (!hidden)
                    {
                        var gun = mv.Gun != null ? mv.Gun : e.Transform;
                        var flash = SpawnTimed(AbilityVisual.KiritsuguBulletStartEffect, unit, unit.Id, gun, 0.8f, gun.position, e.Transform.rotation, boneAttachment: mv.Gun != null);
                        flash?.SetControlPoint(1, e.Transform.position, e.Transform.rotation);
                        if (e.Clip == "spell_7" && e.Animation != null && e.Animation["spell_7"] != null) e.Animation["spell_7"].speed = unit.TimeScale;
                    }
                }
                if (ks.HitEvent > mv.SeenKiritsuguHit)
                {
                    mv.SeenKiritsuguHit = ks.HitEvent;
                    if (ks.LastHitUnitId >= 0 && ks.LastHitUnitId < entries.Count)
                    {
                        var vic = entries[ks.LastHitUnitId];
                        if (!vic.HiddenByFog && vic.Transform.gameObject.activeSelf)
                        {
                            var hitPos = HitPos(vic, 1.1f);
                            var back = new Vector3(-ks.LastHitDirection.X, 0f, -ks.LastHitDirection.Y);
                            var hitRot = back.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(back) : Quaternion.identity;
                            var blood = SpawnTimed(AbilityVisual.KiritsuguHitEffect, unit, -1, null, 2f, hitPos, hitRot);
                            blood?.SetControlPoint(1, hitPos, hitRot);
                        }
                    }
                }
                if (unit.MasterState == MasterState.Active && !unit.IsStunned
                    && (unit.Casting == ks || MasterCoreAbility.Of(unit)?.HasReturnTimer == true))
                {
                    if (unit.Casting == ks && ks.IsAmbush)
                    {
                        if (e.Clip != "spell_7") PlayFromStart(e, "spell_7", 0f, unit.TimeScale);
                        if (e.Animation != null && e.Animation["spell_7"] != null) { e.Animation["spell_7"].time = 0f; e.Animation["spell_7"].speed = 0f; }
                        return true;
                    }
                    string kClip = e.Clip == "spell_7" ? "spell_7" : "spell_5";
                    float kRate = (kClip == "spell_5" ? 1.33f / 1.1f : 1f) * unit.TimeScale;
                    if (e.Animation != null && e.Animation[kClip] != null)
                    {
                        if (e.Clip != kClip) PlayFromStart(e, kClip, kRate, unit.TimeScale);
                        e.Animation[kClip].speed = kRate;
                        return true;
                    }
                }
            }

            if (RinBoundedField.Of(unit) is RinBoundedField rf)
            {
                bool activeStanding = unit.MasterState == MasterState.Active && !unit.IsStunned;
                bool casting = activeStanding && unit.Casting == rf;
                bool lingering = activeStanding && mv.RinCastAnimActive && MasterCoreAbility.Of(unit)?.HasReturnTimer == true;
                if (casting || lingering)
                {
                    float castDur = Mathf.Max(0.05f, rf.CastTimeFor(unit));
                    float rate = (casting ? 0.34f / castDur : 1.0f) * unit.TimeScale;
                    if (!mv.RinCastAnimActive || e.Clip != "rin_stones")
                    {
                        mv.RinCastAnimActive = true;
                        if (PlayFromStart(e, "rin_stones", rate, unit.TimeScale, fadeOverride: 0f)
                            && e.Animation != null && e.Animation["rin_stones"] is AnimationState st)
                            st.wrapMode = WrapMode.ClampForever;
                    }
                    else if (e.Animation != null && e.Animation["rin_stones"] is AnimationState st)
                    {
                        st.wrapMode = WrapMode.ClampForever;
                        st.speed = rate;
                    }
                    return true;
                }
                mv.RinCastAnimActive = false;
            }

            if (unit.Loadout == Loadouts.DarkSakura)
            {
                var dsg = DarkSakuraShadowGiant.Of(unit);
                var dsc = DarkSakuraCorruption.Of(unit);
                var dsd = DarkSakuraDevourCorpse.Of(unit);
                bool activeStanding = unit.MasterState == MasterState.Active && !unit.IsStunned;
                Ability sakuraCast = activeStanding && (unit.Casting == dsg || unit.Casting == dsc || unit.Casting == dsd) ? unit.Casting : null;
                bool casting = sakuraCast != null;
                bool lingering = activeStanding && mv.DarkSakuraCastAnimActive && MasterCoreAbility.Of(unit)?.HasReturnTimer == true;
                if (casting || lingering)
                {
                    string desiredClip = casting
                        ? ((sakuraCast == dsc || sakuraCast == dsd) ? "spell_r" : "spell_f")
                        : (!string.IsNullOrEmpty(mv.DarkSakuraCastClip) ? mv.DarkSakuraCastClip : "spell_r");
                    if (e.Animation != null && e.Animation[desiredClip] == null && e.Animation["spell_r"] != null)
                        desiredClip = "spell_r";
                    bool isR = desiredClip == "spell_r";
                    float clipLen = e.Animation != null && e.Animation[desiredClip] != null
                        ? Mathf.Max(0.1f, e.Animation[desiredClip].length)
                        : 0.483f;
                    float rate;
                    if (casting)
                    {
                        float castDur = Mathf.Max(0.05f, sakuraCast.CastTimeFor(unit));
                        float peakFrac = isR ? 0.74f : 0.72f;
                        rate = (clipLen * peakFrac / castDur) * unit.TimeScale;
                    }
                    else
                    {
                        float lingerDur = isR ? (dsd?.LingerDuration ?? dsc?.LingerDuration ?? 0.45f) : (dsg?.LingerDuration ?? 0.40f);
                        float tailFrac = isR ? 0.28f : 0.30f;
                        rate = (clipLen * tailFrac / Mathf.Max(0.1f, lingerDur)) * unit.TimeScale;
                    }
                    if (!mv.DarkSakuraCastAnimActive || mv.DarkSakuraCastClip != desiredClip || e.Clip != desiredClip)
                    {
                        mv.DarkSakuraCastAnimActive = true;
                        mv.DarkSakuraCastClip = desiredClip;
                        if (PlayFromStart(e, desiredClip, rate, unit.TimeScale, fadeOverride: 0f)
                            && e.Animation != null && e.Animation[desiredClip] is AnimationState st)
                            st.wrapMode = WrapMode.ClampForever;
                    }
                    else if (e.Animation != null && e.Animation[desiredClip] is AnimationState st)
                    {
                        st.wrapMode = WrapMode.ClampForever;
                        st.speed = rate;
                    }
                    return true;
                }
                mv.DarkSakuraCastAnimActive = false;
                mv.DarkSakuraCastClip = null;
            }

            if (IlyasvielBlessing.Of(unit) is IlyasvielBlessing ib)
            {
                if (ib.CastStartEvent < mv.SeenIlyaStart) mv.SeenIlyaStart = ib.CastStartEvent;
                if (ib.CompleteEvent < mv.SeenIlyaComplete) mv.SeenIlyaComplete = ib.CompleteEvent;
                float clipLen = e.Animation != null && e.Animation["iliya_spell"] != null ? e.Animation["iliya_spell"].length : 0.7f;
                float ilyaRate = Mathf.Max(0.1f, clipLen / Mathf.Max(0.1f, ib.CastTime) - 0.15f) * unit.TimeScale;

                if (ib.CastStartEvent > mv.SeenIlyaStart)
                {
                    mv.SeenIlyaStart = ib.CastStartEvent;
                    if (!hidden) PlayFromStart(e, "iliya_spell", ilyaRate, unit.TimeScale);
                }
                bool fxOn = ib.CastFxActive && heroVisible;
                SyncLoopEffect(ref mv.IlyaCastFx, fxOn, AbilityVisual.IlyaCastEffect, unit.Id,
                    heroEntry != null ? heroEntry.Transform.position : e.Transform.position,
                    heroEntry != null ? heroEntry.Transform.rotation : e.Transform.rotation,
                    destroyOnEnd: ib.CompleteEvent <= mv.SeenIlyaComplete);
                if (ib.CompleteEvent > mv.SeenIlyaComplete)
                {
                    mv.SeenIlyaComplete = ib.CompleteEvent;
                    if (heroVisible)
                        SpawnTimed(AbilityVisual.IlyaCompleteEffect, hero, hero.Id, heroEntry.Transform, 3f, heroEntry.Transform.position, heroEntry.Transform.rotation);
                }
                if (unit.MasterState == MasterState.Active && unit.Casting == ib)
                {
                    Play(e, "iliya_spell", ilyaRate, unit.TimeScale);
                    return true;
                }
            }

            if (HeraclesCharge.Of(unit) is HeraclesCharge hc)
            {
                if (hc.SummonEvent < mv.SeenHeraclesSummon) mv.SeenHeraclesSummon = hc.SummonEvent;
                if (hc.SummonEvent > mv.SeenHeraclesSummon)
                {
                    mv.SeenHeraclesSummon = hc.SummonEvent;
                    if (!hidden) PlaySound(e, "Masters/iliya_q");
                }
            }

            if (unit.Loadout == Loadouts.Len)
            {
                if (LenDream.Of(unit) is LenDream ld)
                {
                    if (ld.SummonEvent < mv.SeenLenSummon) mv.SeenLenSummon = ld.SummonEvent;
                    if (ld.SummonEvent > mv.SeenLenSummon)
                    {
                        mv.SeenLenSummon = ld.SummonEvent;
                        if (!hidden) PlaySound(e, "Masters/len_f");
                    }
                }
                if (unit.MasterState == MasterState.LenLastStand)
                {
                    Play(e, "spell14", MasterCore.LenLastStandRate * unit.TimeScale, unit.TimeScale);
                    return true;
                }
                if (LenSnowstorm.Of(unit) is LenSnowstorm storm && storm.Stage == LenSnowstormStage.Intro)
                {
                    // Mirror-shatter cinematic push-in (adapted from WC3 jo_fbt Trig_BL_G / Trig_BL_G2).
                    QueueLenSnowstormIntroCamera(drawnWorld, unit, storm, viewer);
                    if (unit.MasterState == MasterState.Active && !unit.MasterIsLenCat)
                    {
                        // spell5 [325..345] (0.667 s): faces straight into the portrait camera the entire time:
                        //   0.00..0.78*shatterAt -> f=325..331 (0.00..0.20 s): serene chest-clasp buildup
                        //   0.78*shatterAt..shatterAt -> f=331..335.5 (0.20..0.35 s): explosive arms-wide domain release
                        //   shatterAt..introDur -> f=335.5..344.5 (0.35..0.65 s): regal head-back sweep during shatter
                        const string introClip = "spell5";
                        const float claspEndClip = 0.20f;
                        const float releaseClip = 0.35f;
                        const float finishClip = 0.65f;
                        float introDur = Mathf.Max(0.40f, storm.IntroDuration);
                        float shatterAt = Mathf.Max(0.25f, introDur - LenSnowstorm.IntroShatterLeadTime);
                        float pivotAt = shatterAt * 0.78f;
                        float elapsed = Mathf.Clamp(storm.IntroElapsed, 0f, introDur);

                        float targetTime, segRate;
                        if (elapsed <= pivotAt)
                        {
                            segRate = claspEndClip / Mathf.Max(0.05f, pivotAt);
                            targetTime = elapsed * segRate;
                        }
                        else if (elapsed <= shatterAt)
                        {
                            segRate = (releaseClip - claspEndClip) / Mathf.Max(0.05f, shatterAt - pivotAt);
                            targetTime = claspEndClip + (elapsed - pivotAt) * segRate;
                        }
                        else
                        {
                            segRate = (finishClip - releaseClip) / Mathf.Max(0.05f, introDur - shatterAt);
                            targetTime = releaseClip + (elapsed - shatterAt) * segRate;
                        }
                        float speed = segRate * unit.TimeScale;
                        if (!mv.LenOrbCastAnimActive || e.Clip != introClip)
                        {
                            mv.LenOrbCastAnimActive = true;
                            if (PlayFromStart(e, introClip, speed, unit.TimeScale, fadeOverride: 0f)
                                && e.Animation != null && e.Animation[introClip] is AnimationState st)
                            {
                                st.wrapMode = WrapMode.ClampForever;
                                st.time = targetTime;
                            }
                        }
                        else if (e.Animation != null && e.Animation[introClip] is AnimationState st)
                        {
                            st.wrapMode = WrapMode.ClampForever;
                            st.speed = speed;
                            if (Mathf.Abs(st.time - targetTime) > 0.018f) st.time = targetTime;
                        }
                        return true;
                    }
                }
                if (LenSleepOrb.Of(unit) is LenSleepOrb orb)
                {
                    bool activeStanding = unit.MasterState == MasterState.Active && !unit.MasterIsLenCat && !unit.IsStunned;
                    bool castingOrb = activeStanding && unit.Casting == orb;
                    bool lingeringOrb = activeStanding && mv.LenOrbCastAnimActive && MasterCoreAbility.Of(unit)?.HasReturnTimer == true;
                    if (!castingOrb && mv.LenCastVortexFx != null)
                    {
                        mv.LenCastVortexFx.Destroy();
                        mv.LenCastVortexFx = null;
                    }
                    if (castingOrb || lingeringOrb)
                    {
                        // spell8 [430..460] (1.0 s): pirouette f=430..438 -> exact peak forward left-hand thrust at f=439 (0.30 s)
                        // -> follow-through & graceful stand recovery f=439..460 (0.30..1.00 s).
                        const string orbClip = "spell8";
                        const float releaseClipTime = 0.30f;
                        const float followRate = 1.22f;
                        float castDur = Mathf.Max(0.1f, orb.CastTimeFor(unit));
                        float castRate = releaseClipTime / castDur;
                        float speed = (castingOrb ? castRate : followRate) * unit.TimeScale;
                        float castElapsed = castingOrb ? Mathf.Clamp(castDur - unit.CastRemaining, 0f, castDur) : castDur;
                        float castTargetTime = castElapsed * castRate;
                        if (!mv.LenOrbCastAnimActive || e.Clip != orbClip)
                        {
                            mv.LenOrbCastAnimActive = true;
                            if (PlayFromStart(e, orbClip, speed, unit.TimeScale, fadeOverride: 0f)
                                && e.Animation != null && e.Animation[orbClip] is AnimationState st)
                            {
                                st.wrapMode = WrapMode.ClampForever;
                                st.time = castingOrb ? castTargetTime : releaseClipTime;
                            }
                        }
                        else if (e.Animation != null && e.Animation[orbClip] is AnimationState st)
                        {
                            st.wrapMode = WrapMode.ClampForever;
                            st.speed = speed;
                            if (castingOrb)
                            {
                                if (Mathf.Abs(st.time - castTargetTime) > 0.018f)
                                    st.time = castTargetTime;
                            }
                            else if (st.time < releaseClipTime)
                            {
                                st.time = releaseClipTime;
                            }
                        }
                        return true;
                    }
                    mv.LenOrbCastAnimActive = false;
                }
                if (LenCatDash.Of(unit) is LenCatDash lcd)
                {
                    if (lcd.CatDashEvent < mv.SeenLenCatDash) mv.SeenLenCatDash = lcd.CatDashEvent;
                    if (lcd.CatHitEvent < mv.SeenLenCatHit) mv.SeenLenCatHit = lcd.CatHitEvent;
                    if (lcd.PauseEvent < mv.SeenLenPause) mv.SeenLenPause = lcd.PauseEvent;
                    if (lcd.CarryDashEvent < mv.SeenLenCarry) mv.SeenLenCarry = lcd.CarryDashEvent;
                    if (lcd.TrapHitEvent < mv.SeenLenTrapHit) mv.SeenLenTrapHit = lcd.TrapHitEvent;

                    if (lcd.CatDashEvent > mv.SeenLenCatDash)
                    {
                        mv.SeenLenCatDash = lcd.CatDashEvent;
                        if (IsPointVisible(lcd.DashStartPosition))
                        {
                            var startPos = WorldScale.ToWorld(lcd.DashStartPosition);
                            var dir = new Vector3(lcd.Direction.X, 0f, lcd.Direction.Y);
                            var rot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : e.Transform.rotation;
                            SpawnTimed(AbilityVisual.LenDashEffect, unit, -1, null, 2f, startPos, rot, followDashClock: true);
                        }
                    }
                    if (lcd.CatHitEvent > mv.SeenLenCatHit)
                    {
                        mv.SeenLenCatHit = lcd.CatHitEvent;
                        if (!hidden)
                        {
                            PlaySound(e, "Masters/len_f_attack_6");
                            PlaySound(e, "Masters/len_f_attack_7");
                        }
                    }
                    if (lcd.PauseEvent > mv.SeenLenPause)
                    {
                        mv.SeenLenPause = lcd.PauseEvent;
                        if (!hidden)
                        {
                            PlayFromStart(e, "spell1", unit.TimeScale, unit.TimeScale);
                            SpawnTimed(AbilityVisual.LenSweepEffect, unit, unit.Id, e.Transform, 1.5f, e.Transform.position, e.Transform.rotation);
                        }
                    }
                    if (lcd.CarryDashEvent > mv.SeenLenCarry)
                    {
                        mv.SeenLenCarry = lcd.CarryDashEvent;
                        if (!hidden)
                        {
                            PlaySound(e, Random.Range(0, 2) == 0 ? "Masters/len_f_attack_1" : "Masters/len_f_attack_2");
                            PlaySound(e, "Masters/len_f_attack_3");
                            PlayFromStart(e, "spell14", 0.5f * unit.TimeScale, unit.TimeScale);
                        }
                    }
                    if (lcd.TrapHitEvent > mv.SeenLenTrapHit)
                    {
                        mv.SeenLenTrapHit = lcd.TrapHitEvent;
                        if (lcd.LastTrapHitUnitId >= 0 && lcd.LastTrapHitUnitId < entries.Count)
                        {
                            var vic = entries[lcd.LastTrapHitUnitId];
                            if (!vic.HiddenByFog && vic.Transform.gameObject.activeSelf)
                            {
                                PlaySound(vic, "Masters/len_f_attack_clones");
                                var at = vic.HitLocation != null ? vic.HitLocation : vic.Transform;
                                SpawnTimed(AbilityVisual.LenHitImpulseEffect, unit, lcd.LastTrapHitUnitId, at, 2f, at.position, at.rotation, boneAttachment: vic.HitLocation != null);
                            }
                        }
                    }
                    if (unit.MasterState == MasterState.Active && lcd.Stage != LenDashStage.None)
                    {
                        float dashScale = unit.Dash?.Clock.Scale ?? 1f;
                        if (lcd.Stage == LenDashStage.CatDash) Play(e, "walk", 0.5f * unit.TimeScale * dashScale, unit.TimeScale);
                        else if (lcd.Stage == LenDashStage.Pause) Play(e, "spell1", unit.TimeScale, unit.TimeScale);
                        else Play(e, "spell14", 0.5f * unit.TimeScale * dashScale, unit.TimeScale);
                        return true;
                    }
                }
            }
            if (ShowShiroMaster(e, mv, drawnWorld, unit, hidden)) return true;
            return false;
        }

        const float HeraclesDragDustInterval = 0.04f;
        const float HeraclesGroundVfxLift = 0.08f;

        void SpawnHeraclesChargeStartFx(Entry e, Unit heracles)
        {
            float wc3Meters = VfxPlayer.Wc3UnitScale * WorldScale.MetersPerUnit;
            var pos = e.Transform.position;
            var rot = e.Transform.rotation;
            var fwd = rot * Vector3.forward;

            PlaySound(e, "Masters/Heracles/LTL-SC");
            PlaySound(e, "Masters/Heracles/YR-E");

            var dust = SpawnTimed(AbilityVisual.HeraclesDashDustEffect, heracles, -1, null, 1.55f, pos, rot);
            if (dust != null) { dust.Scale = 1.10f; dust.SetSequence(0); }

            var backPos = pos - fwd * (200f * wc3Meters);
            backPos.y = WorldScale.GroundY(backPos.x, backPos.z) + HeraclesGroundVfxLift;

            var cf = SpawnTimed(AbilityVisual.HeraclesDashBurstEffect, heracles, -1, null, 1.00f, backPos, rot);
            if (cf != null) { cf.Scale = 0.80f; cf.SetSequence(0); }

            var wave = SpawnTimed(AbilityVisual.HeraclesDashWaveEffect, heracles, -1, null, 3.00f, backPos, rot);
            if (wave != null) { wave.Scale = 0.80f; wave.SetSequence(0); }

            var ringPos = pos + Vector3.up * (85f * wc3Meters);
            // WC3 e01F (dummy2.mdx Stand - 63, index R2I(90 * 0.69) = 62) pitches Origin Ref 89.57° around -Y (= Unity -90° X).
            var ring = SpawnTimed(AbilityVisual.HeraclesDashRingEffect, heracles, -1, null, 0.65f, ringPos, rot * Quaternion.Euler(-90f, 0f, 0f));
            if (ring != null) { ring.Scale = 1.15f; ring.SetSequence(0); }
        }

        void SpawnHeraclesChestHit(Unit heracles, int targetId)
        {
            Entry victim = (uint)targetId < (uint)entries.Count ? entries[targetId] : null;
            if (victim != null && !victim.HiddenByFog && victim.Transform != null && victim.Transform.gameObject.activeSelf)
                SpawnWc3ChestEffect(AbilityVisual.HeraclesHitChestEffect, heracles, targetId, victim, 1.20f);
        }

        void SpawnHeraclesSlamChestHits(Simulation drawnWorld, Unit heracles, HeraclesCharge hc)
        {
            if (drawnWorld == null || hc == null) return;
            var master = drawnWorld.GetUnit(heracles.OwnerUnitId);
            var hero = drawnWorld.GetMasterTargetHero(master) ?? heracles;
            float r2 = hc.AoeRadius * hc.AoeRadius;
            var units = drawnWorld.Units;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (!drawnWorld.CanHitEnemy(hero, u, isDirect: false)) continue;
                if (System.Numerics.Vector2.DistanceSquared(u.Position, hc.HitPosition) > r2) continue;
                SpawnHeraclesChestHit(heracles, u.Id);
            }
        }

        void SpawnHeraclesFollowupSlamFx(Entry e, Simulation drawnWorld, Unit heracles, HeraclesCharge hc, Vector3 hitWorld, Quaternion rot)
        {
            PlaySound(e, "Masters/Heracles/YR-Hit4");
            var groundPos = hitWorld + Vector3.up * HeraclesGroundVfxLift;
            var crack = SpawnTimed(AbilityVisual.HeraclesSlamCrackEffect, heracles, -1, null, 3.55f, groundPos, rot);
            if (crack != null) { crack.Scale = 2.23f; crack.SetSequence(0); }

            var crater = SpawnTimed(AbilityVisual.HeraclesFollowupCraterEffect, heracles, -1, null, 5.50f, groundPos, rot);
            if (crater != null) { crater.Scale = 1.55f; crater.SetSequence(0); }

            SpawnHeraclesSlamChestHits(drawnWorld, heracles, hc);
        }

        void SpawnHeraclesRSlamFx(Entry e, Simulation drawnWorld, Unit heracles, HeraclesCharge hc, Vector3 hitWorld, Quaternion rot)
        {
            PlaySound(e, "Masters/Heracles/YR-Hit4");
            var groundPos = hitWorld + Vector3.up * HeraclesGroundVfxLift;
            var crack = SpawnTimed(AbilityVisual.HeraclesSlamCrackEffect, heracles, -1, null, 3.55f, groundPos, rot);
            if (crack != null) { crack.Scale = 2.30f; crack.SetSequence(0); }

            var sandy = SpawnTimed(AbilityVisual.HeraclesSlamSandyCrackEffect, heracles, -1, null, 5.10f, groundPos, rot);
            if (sandy != null) { sandy.Scale = 1.65f; sandy.SetSequence(0); }

            var crater = SpawnTimed(AbilityVisual.HeraclesFollowupCraterEffect, heracles, -1, null, 5.50f, groundPos, rot);
            if (crater != null) { crater.Scale = 1.65f; crater.SetSequence(0); }

            SpawnHeraclesSlamChestHits(drawnWorld, heracles, hc);
        }

        static Quaternion HeraclesFacingRot(System.Numerics.Vector2 facing, Quaternion fallback) =>
            WorldScale.ToRotation(facing, fallback);

        bool ShowHeraclesSummon(Entry e, Simulation drawnWorld, Unit heracles, bool localOwned, bool hidden, Unit viewer)
        {
            var mv = EnsureMaster(e);
            var master = drawnWorld.GetUnit(heracles.OwnerUnitId);
            var hc = HeraclesCharge.Of(master);
            if (hc != null)
            {
                if (hc.RoarEvent < mv.SeenHeraclesRoar) mv.SeenHeraclesRoar = hc.RoarEvent;
                if (hc.ChargeEvent < mv.SeenHeraclesCharge) mv.SeenHeraclesCharge = hc.ChargeEvent;
                if (hc.GrabEvent < mv.SeenHeraclesGrab) mv.SeenHeraclesGrab = hc.GrabEvent;
                if (hc.FollowupStartEvent < mv.SeenHeraclesFollowup) mv.SeenHeraclesFollowup = hc.FollowupStartEvent;
                if (hc.SlamEvent < mv.SeenHeraclesSlam) mv.SeenHeraclesSlam = hc.SlamEvent;
            }
            if (hc == null || !heracles.IsAlive || hc.Stage == HeraclesStage.None)
            {
                mv.HeraclesAppearFx?.Destroy(); mv.HeraclesAppearFx = null;
                mv.HeraclesRoarFx?.Destroy(); mv.HeraclesRoarFx = null;
                mv.SeenHeraclesStage = HeraclesStage.None;
                mv.HeraclesFollowupRingSpawned = false;
                mv.HeraclesDragDustAccum = 0f;
                return false;
            }

            if (hc.Stage == HeraclesStage.Appear)
            {
                if (SyncLoopEffect(ref mv.HeraclesAppearFx, !hidden, AbilityVisual.HeraclesAppearEffect, heracles.Id,
                    e.Transform.position, e.Transform.rotation, destroyOnEnd: hidden))
                    BindParticleModel(mv.HeraclesAppearFx, e);
                Play(e, "stand", heracles.TimeScale, heracles.TimeScale);
                mv.SeenHeraclesStage = hc.Stage;
                return true;
            }

            if (mv.HeraclesAppearFx != null)
            {
                if (hidden) mv.HeraclesAppearFx.Destroy();
                else mv.HeraclesAppearFx.Stop();
                mv.HeraclesAppearFx = null;
            }

            if (hc.RoarEvent > mv.SeenHeraclesRoar)
            {
                mv.SeenHeraclesRoar = hc.RoarEvent;
                if (!hidden)
                {
                    PlaySound(e, Random.Range(0, 2) == 0 ? "Masters/pupugus_rage_1" : "Masters/pupugus_rage_2");
                    PlayFromStart(e, "spell_four", HeraclesCharge.RoarAnimRate * heracles.TimeScale, heracles.TimeScale);
                    if (localOwned) FollowCamera.Shake(16f, 0.8f);
                }
            }
            if (hc.Stage == HeraclesStage.Roar)
            {
                SyncLoopEffect(ref mv.HeraclesRoarFx, !hidden, AbilityVisual.HeraclesRoarEffect, heracles.Id,
                    e.Transform.position, e.Transform.rotation, destroyOnEnd: hidden);
                Play(e, "spell_four", HeraclesCharge.RoarAnimRate * heracles.TimeScale, heracles.TimeScale);
                mv.SeenHeraclesStage = hc.Stage;
                return true;
            }
            if (mv.HeraclesRoarFx != null)
            {
                if (hidden) mv.HeraclesRoarFx.Destroy();
                else mv.HeraclesRoarFx.Stop();
                mv.HeraclesRoarFx = null;
            }

            if (hc.ChargeEvent > mv.SeenHeraclesCharge)
            {
                mv.SeenHeraclesCharge = hc.ChargeEvent;
                if (!hidden)
                {
                    SpawnHeraclesChargeStartFx(e, heracles);
                    PlayFromStart(e, "spell_two", heracles.TimeScale * (heracles.Dash?.Clock.Scale ?? 1f), heracles.TimeScale);
                    if (localOwned) FollowCamera.Shake(6f, 0.35f);
                }
            }
            if (hc.Stage == HeraclesStage.Charge)
            {
                Play(e, "spell_two", heracles.TimeScale * (heracles.Dash?.Clock.Scale ?? 1f), heracles.TimeScale);
                mv.SeenHeraclesStage = hc.Stage;
                return true;
            }

            if (hc.GrabEvent > mv.SeenHeraclesGrab)
            {
                mv.SeenHeraclesGrab = hc.GrabEvent;
                mv.HeraclesDragDustAccum = 0f;
                if (!hidden)
                {
                    PlaySound(e, "Masters/Heracles/YR-W3");
                    PlaySound(e, "Items/Strashilka/K-UW-W2ZQ");
                    SpawnHeraclesChestHit(heracles, hc.GrabbedUnitId);
                    PlayFromStart(e, "spell_two", heracles.TimeScale, heracles.TimeScale);
                }
            }
            if (hc.Stage == HeraclesStage.GrabDrag)
            {
                if (!hidden && hc.StageElapsed <= HeraclesCharge.GrabDragMoveDuration)
                {
                    mv.HeraclesDragDustAccum += frameDt * heracles.TimeScale;
                    if (mv.HeraclesDragDustAccum >= HeraclesDragDustInterval)
                    {
                        mv.HeraclesDragDustAccum %= HeraclesDragDustInterval;
                        Entry victim = hc.GrabOwned && (uint)hc.GrabbedUnitId < (uint)entries.Count ? entries[hc.GrabbedUnitId] : null;
                        var dustPos = victim != null && victim.Transform != null
                            ? victim.Transform.position
                            : e.Transform.position + e.Transform.forward * (HeraclesCharge.GrabCarryOffset * WorldScale.MetersPerUnit);
                        dustPos.y = WorldScale.GroundY(dustPos.x, dustPos.z);
                        var dust = SpawnTimed(AbilityVisual.HeraclesDragDustEffect, heracles, -1, null, 2.10f, dustPos,
                            Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                        if (dust != null) dust.Stop();
                    }
                }

                Play(e, "spell_two", heracles.TimeScale, heracles.TimeScale);
                mv.SeenHeraclesStage = hc.Stage;
                return true;
            }

            if (hc.FollowupStartEvent > mv.SeenHeraclesFollowup)
            {
                mv.SeenHeraclesFollowup = hc.FollowupStartEvent;
                mv.HeraclesFollowupRingSpawned = false;
                if (!hidden)
                {
                    PlaySound(e, "Masters/Heracles/YR-W3");
                    PlayFromStart(e, "spell_five", heracles.TimeScale, heracles.TimeScale);
                }
            }
            if (hc.Stage == HeraclesStage.FollowupSlam)
            {
                if (!mv.HeraclesFollowupRingSpawned && hc.StageElapsed >= HeraclesCharge.FollowupRingTime)
                {
                    mv.HeraclesFollowupRingSpawned = true;
                    if (!hidden)
                    {
                        float wc3Meters = VfxPlayer.Wc3UnitScale * WorldScale.MetersPerUnit;
                        var rot = HeraclesFacingRot(hc.EndFacing, e.Transform.rotation);
                        var ringPos = e.Transform.position + Vector3.up * (10f * wc3Meters);
                        var ring = SpawnTimed(AbilityVisual.HeraclesFollowupRingEffect, heracles, -1, null, 0.50f, ringPos, rot);
                        if (ring != null) { ring.Scale = 4.10f; ring.SetSequence(0); }
                    }
                }

                if (hc.SlamEvent > mv.SeenHeraclesSlam)
                {
                    mv.SeenHeraclesSlam = hc.SlamEvent;
                    if (!hidden)
                    {
                        var hitWorld = WorldScale.ToWorld(hc.HitPosition);
                        var rot = HeraclesFacingRot(hc.EndFacing, e.Transform.rotation);
                        SpawnHeraclesFollowupSlamFx(e, drawnWorld, heracles, hc, hitWorld, rot);
                        if (localOwned || (viewer != null && hc.GrabbedUnitId == viewer.Id))
                            FollowCamera.Shake(24f, 0.55f);
                    }
                }

                float ewRate = hc.StageElapsed >= HeraclesCharge.FollowupSlamTime
                    ? HeraclesCharge.GrabHitstopRate
                    : hc.StageElapsed >= HeraclesCharge.FollowupFreezeStart && hc.StageElapsed < HeraclesCharge.FollowupFreezeEnd
                        ? HeraclesCharge.FollowupFreezeRate
                        : 1.0f;
                float ewSpeed = ewRate * heracles.TimeScale;
                if (e.Animation != null && e.Animation["spell_five"] != null)
                {
                    if (e.Clip != "spell_five") Play(e, "spell_five", ewSpeed, heracles.TimeScale);
                    e.Animation["spell_five"].speed = ewSpeed;
                }
                mv.SeenHeraclesStage = hc.Stage;
                return true;
            }

            const string plainSlamClip = "spell_three";
            if (mv.SeenHeraclesStage != hc.Stage && hc.Stage == HeraclesStage.StrikeWindup)
                PlayFromStart(e, plainSlamClip, HeraclesCharge.StrikeAnimRate * heracles.TimeScale, heracles.TimeScale);

            if (hc.SlamEvent > mv.SeenHeraclesSlam)
            {
                mv.SeenHeraclesSlam = hc.SlamEvent;
                if (!hidden)
                {
                    var hitWorld = WorldScale.ToWorld(hc.HitPosition);
                    var rot = HeraclesFacingRot(hc.EndFacing, e.Transform.rotation);
                    SpawnHeraclesRSlamFx(e, drawnWorld, heracles, hc, hitWorld, rot);
                    if (localOwned) FollowCamera.Shake(20f, 0.50f);
                }
            }

            float plainSpeed = (hc.Stage == HeraclesStage.Linger ? HeraclesCharge.GrabHitstopRate : HeraclesCharge.StrikeAnimRate) * heracles.TimeScale;
            if (e.Animation != null && e.Animation[plainSlamClip] != null)
            {
                if (e.Clip != plainSlamClip) Play(e, plainSlamClip, plainSpeed, heracles.TimeScale);
                e.Animation[plainSlamClip].speed = plainSpeed;
            }
            mv.SeenHeraclesStage = hc.Stage;
            return true;
        }

        bool ShowHeroDecoy(Entry e, Simulation drawnWorld, Unit decoy, bool hidden, float unitSpeed)
        {
            if (!decoy.IsAlive || hidden) return false;
            var master = drawnWorld.GetUnit(decoy.OwnerUnitId);
            var hero = drawnWorld.GetMasterTargetHero(decoy);
            var swap = LenSwap.Of(master);
            if (swap != null && hero != null && swap.DecoyCastAbilityIndex >= 0 && swap.DecoyCastAbilityIndex < hero.Abilities.Count)
            {
                var ability = hero.Abilities[swap.DecoyCastAbilityIndex];
                bool boosted = CombatBoostModifier.Of(hero) != null;
                var vis = AbilityVisual.For(ability, boosted);
                string clip = ability is ZenitsuChargedDash || ability is ZenitsuF ? "spell9" : vis?.Clip;
                var st = clip != null && e.Animation != null ? e.Animation[clip] : null;
                if (st != null)
                {
                    float poseScale = ability is ZenitsuF f && f.ChargeCastDuration > 0.01f ? st.length / f.ChargeCastDuration
                        : ability is ZenitsuT zt && zt.CastTime > 0.01f ? st.length / zt.CastTime
                        : ability is ZenitsuCombo zg && zg.CastTime > 0.01f ? st.length / zg.CastTime
                        : vis?.Rate ?? 1f;
                    float rate = poseScale * decoy.TimeScale;
                    if (e.Clip != clip && PlayFromStart(e, clip, rate, decoy.TimeScale))
                    {
                        float elapsed = swap.DecoyCastElapsed + Mathf.Max(0f, swap.DecoyDuration - swap.DecoyRemaining);
                        st.time = Mathf.Min(elapsed * poseScale, Mathf.Max(0f, st.length - 0.01f));
                        if (e.Bodygroups != null) e.Bodygroups.ApplyAt(st.clip, st.time);
                    }
                    st.speed = rate;
                    return true;
                }
            }
            Play(e, unitSpeed > RunThreshold ? "walk" : "stand", decoy.TimeScale, decoy.TimeScale);
            return true;
        }
    }
}
