using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        bool ShowAllZenitsu(Entry e, Simulation drawnWorld, Unit unit, bool rollbackEvents, bool hidden, bool ownHeroUnit, Unit ownUnit)
        {
            bool acting = ShowZenitsuChargeAndDash(e, unit, hidden);
            acting |= ShowZenitsuFinisher(e, unit, rollbackEvents, hidden);
            acting |= ShowZenitsuE(e, unit, rollbackEvents, hidden, ownHeroUnit);
            acting |= ShowZenitsuF(e, drawnWorld, unit, rollbackEvents, hidden, ownHeroUnit, ownUnit);
            ShowZenitsuR(e, unit, rollbackEvents, hidden);
            ShowZenitsuT(e, unit, rollbackEvents, hidden);
            ShowZenitsuEndlessBeacon(e, unit, ownHeroUnit);
            acting |= ShowZenitsuCombo(e, unit, rollbackEvents, hidden, ownHeroUnit);
            return acting;
        }

        sealed class ZenitsuLoadoutView : IUnitLoadoutView
        {
            public string ZenitsuEffectPath;
            public VfxPlayer.Effect ZenitsuEffect;
            public Transform Breath;
            public VfxPlayer.Effect BreathFx;
            public float BreathPulseTimer;
            public long SeenZenitsuFinisher = -1, SeenZenitsuBurst = -1;
            public long SeenEHit = -1, SeenEAir = -1, SeenEDrop = -1, SeenELand = -1;
            public VfxPlayer.Effect ZenitsuRise, ZenitsuFall;
            public long SeenRAir = -1, SeenRRelease = -1;
            public int RHitCount;
            public VfxPlayer.Effect RImpulse;
            public VfxPlayer.Effect TPulse;
            public long SeenDanceRelease = -1, SeenDanceOpening = -1;
            public int DanceHitCount;
            public int SeenComboBlink;
            public long SeenComboBlast = -1, SeenComboLightning = -1, SeenComboCast = -1, LastComboLightningSfxTick = -1;
            public VfxPlayer.Effect ComboPulse;
            public AudioSource ComboSfx;
            public bool ComboMusicStarted;
            public bool IsComboMusicActive => ComboMusicStarted;
            public void OnPauseChanged(UnitViews owner, Entry e, bool paused) => PauseSource(ComboSfx, paused);
            public ThunderComboStage ComboStage;
            public readonly HashSet<int> HeardComboVictims = new HashSet<int>();
            public readonly List<VfxPlayer.Effect> RouteEffects = new List<VfxPlayer.Effect>();
            public readonly HashSet<int> HeardGodspeedVictims = new HashSet<int>();
            public int ShownRouteCount;
            public long SeenFRelease = -1, SeenFStrike = -1;
            public GameObject BeaconRoot;
            public LineRenderer BeaconOuter, BeaconTimerArc, BeaconCore, BeaconRangeRing;
            public Material BeaconMaterial;

            public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
            {
                var d = ZenitsuD.Of(unit);
                SeenZenitsuFinisher = d?.LastFinisherTick ?? -1;
                SeenZenitsuBurst = d?.LastBurstTick ?? -1;

                var air = ZenitsuE.Of(unit);
                SeenEHit = air?.LastHitTick ?? -1;
                SeenEAir = air?.LastAirTick ?? -1;
                SeenEDrop = air?.Falling == true ? air.LastAirTick : -1;
                SeenELand = air?.LastLandTick ?? -1;

                var launch = ZenitsuR.Of(unit);
                SeenRAir = launch?.LastAirTick ?? -1;
                SeenRRelease = unit.LastExecuteTick;
                RHitCount = launch?.HitTargets.Count ?? 0;

                var dance = ZenitsuT.Of(unit);
                SeenDanceRelease = dance?.LastReleaseTick ?? -1;
                SeenDanceOpening = dance?.LastOpeningTick ?? -1;
                DanceHitCount = dance?.HitTargets.Count ?? 0;

                var combo = ZenitsuCombo.Of(unit);
                SeenComboBlink = combo?.BlinkEvent ?? 0;
                SeenComboBlast = combo?.LastBlastTick ?? -1;
                SeenComboLightning = combo?.LastLightningTick ?? -1;
                LastComboLightningSfxTick = SeenComboLightning;
                SeenComboCast = unit.LastCastTick;

                var godspeed = ZenitsuF.Of(unit);
                SeenFRelease = godspeed?.LastReleaseTick ?? -1;
                SeenFStrike = godspeed?.LastStrikeTick ?? -1;
                if (resetActive) HeardGodspeedVictims.Clear();
                if (godspeed != null) HeardGodspeedVictims.UnionWith(godspeed.HitTargets);
            }

            public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
            {
                ComboPulse?.Destroy(); ComboPulse = null;
                if (e.ComboMusic != null) e.ComboMusic.Stop();
                if (ComboSfx != null) ComboSfx.Stop();
                ComboMusicStarted = false;
                LastComboLightningSfxTick = -1;
                ComboStage = ThunderComboStage.None;
                TPulse?.Destroy(); TPulse = null;
                RImpulse?.Destroy(); RImpulse = null;
                foreach (var beam in RouteEffects) beam.Destroy();
                RouteEffects.Clear();
                ShownRouteCount = 0;
                ZenitsuRise?.Destroy(); ZenitsuRise = null;
                ZenitsuFall?.Destroy(); ZenitsuFall = null;
                BreathFx?.Destroy(); BreathFx = null;
                BreathPulseTimer = 0f;
                ZenitsuEffect?.Destroy();
                ZenitsuEffect = null;
                ZenitsuEffectPath = null;
                if (BeaconRoot != null) { Destroy(BeaconRoot); BeaconRoot = null; }
                BeaconOuter = BeaconTimerArc = BeaconCore = BeaconRangeRing = null;
                if (BeaconMaterial != null) { Destroy(BeaconMaterial); BeaconMaterial = null; }
            }

            public void OnAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
            {
                if (ev.AbilityIndex < 0 || ev.AbilityIndex >= unit.Abilities.Count) return;
                if (!(unit.Abilities[ev.AbilityIndex] is ZenitsuD)) return;
                const string root = "particles/main/heroes/zenitsu/";
                if (ev.SecondaryId >= ZenitsuD.CueRetaliationLightningBase
                    && ev.SecondaryId < ZenitsuD.CueRetaliationLightningBase + ZenitsuTalents.RetaliationLightningCount)
                {
                    if (!own && !owner.IsPointVisible(ev.Position)) return;
                    var at = WorldScale.ToWorld(ev.Position);
                    var fx = owner.SpawnTimed(root + "zenitsu_g/zenitsu_lighting_strike.vpcf", unit, -1, null,
                        ComboLightningVisualDuration, at, Quaternion.identity, destroyImmediate: true);
                    if (fx != null)
                    {
                        fx.MuteSounds = true;
                        fx.SetControlPoint(2, at, Quaternion.identity);
                    }
                    if (ev.SecondaryId == ZenitsuD.CueRetaliationLightningBase)
                        owner.PlayLightningSound(at, unit.TimeScale, unit.Id, volumeScale: 0.45f, minDist: 8f, maxDist: 42f);
                }
                else if (ev.SecondaryId == ZenitsuD.CueEndlessTeleportOrigin
                    || ev.SecondaryId == ZenitsuD.CueEndlessTeleportDest
                    || ev.SecondaryId == ZenitsuD.CueRetaliationExecuteOrigin
                    || ev.SecondaryId == ZenitsuD.CueRetaliationExecuteDest
                    || (ev.SecondaryId >= ZenitsuD.CueEndlessMarkLightning && ev.SecondaryId < ZenitsuD.CueEndlessMarkLightning + 64))
                {
                    if (!own && !owner.IsPointVisible(ev.Position)) return;
                    bool isOrigin = ev.SecondaryId == ZenitsuD.CueEndlessTeleportOrigin
                        || ev.SecondaryId == ZenitsuD.CueRetaliationExecuteOrigin;
                    bool isExecuteOrigin = ev.SecondaryId == ZenitsuD.CueRetaliationExecuteOrigin;
                    bool isExecuteDest = ev.SecondaryId == ZenitsuD.CueRetaliationExecuteDest;
                    bool isDest = ev.SecondaryId == ZenitsuD.CueEndlessTeleportDest || isExecuteDest;
                    var at = WorldScale.ToWorld(ev.Position);
                    var origin = at + Vector3.up * 0.5f;
                    if (isExecuteOrigin)
                    {
                        owner.SpawnTimed(root + "zenitsu_g/zen_blinkv2.vpcf", unit, -1, null, 2f, at, Quaternion.identity);
                    }
                    var bolt = owner.SpawnTimed(root + "zenitsu_g/zenitsu_lighting_strike.vpcf", unit, -1, null,
                        ComboLightningVisualDuration, at, Quaternion.identity, destroyImmediate: true);
                    if (bolt != null)
                    {
                        bolt.MuteSounds = true;
                        bolt.SetControlPoint(2, at, Quaternion.identity);
                    }
                    if (!isExecuteOrigin)
                    {
                        var strike = owner.SpawnTimed(root + "zenitsu_f/zenitsu_strike.vpcf", unit, -1, null, 2.4f, origin, Quaternion.identity);
                        strike?.SetControlPoint(1, origin + Vector3.up * 14f, Quaternion.identity);
                        owner.SpawnTimed(root + "zenitsu_f/impact_circle_version/zenitsu_strike_impact.vpcf", unit, -1, null, 1.2f, at + Vector3.up * 0.15f, Quaternion.identity);
                    }
                    if (!isOrigin)
                    {
                        owner.PlayPositionalSound("Zenitsu/zenitsu_F_vfx", at, unit.TimeScale, unit.Id, volumeScale: 1.0f);
                        owner.PlayLightningSound(at, unit.TimeScale, unit.Id, volumeScale: 0.9f, minDist: 10f, maxDist: 65f);
                        if (own)
                            FollowCamera.Shake(isExecuteDest ? 14f : isDest ? 12f : 10f, isExecuteDest ? 0.40f : isDest ? 0.38f : 0.30f);
                    }
                }
            }

            public bool SnapsTurn(Unit unit) =>
                (unit.Dash is DashState dash && dash.AbilityIndex >= 0 && dash.AbilityIndex < unit.Abilities.Count
                    && (unit.Abilities[dash.AbilityIndex] is ZenitsuW
                        || (dash.IsRouted && unit.Abilities[dash.AbilityIndex] is ZenitsuChargedDash)))
                || ZenitsuR.Of(unit)?.Sequencing == true
                || ZenitsuT.Of(unit)?.Sequencing == true;
        }

        static ZenitsuLoadoutView EnsureZenitsu(Entry e)
        {
            if (e.LoadoutView is ZenitsuLoadoutView zk) return zk;
            zk = new ZenitsuLoadoutView();
            e.LoadoutView = zk;
            return zk;
        }

        static readonly string[] LightningSfxClips =
        {
            "Zenitsu/harpystorm_transfer_01", "Zenitsu/harpystorm_transfer_02",
            "Zenitsu/harpystorm_transfer_03", "Zenitsu/harpystorm_transfer_04",
        };

        void PrewarmZenitsuComboAudioAndVoices()
        {
            string[] clips =
            {
                "Zenitsu/harpystorm_transfer_01", "Zenitsu/harpystorm_transfer_02",
                "Zenitsu/harpystorm_transfer_03", "Zenitsu/harpystorm_transfer_04",
                "Zenitsu/zenitsu_combo", "Zenitsu/zenitsu_G_ost", "Zenitsu/zenitsu_G_ost2",
                "Zenitsu/zenitsu_G_q", "Zenitsu/zenitsu_G_q2", "Zenitsu/zenitsu_G_q3",
            };
            for (int i = 0; i < clips.Length; i++) LoadClip(clips[i]);
            while (lightningPool.Count < MaxLightningVoices) CreateLightningVoice();
        }

        void PlayLightningSound(Vector3 position, float unitTimeScale, int unitId = -1, float volumeScale = 1f, float minDist = 12f, float maxDist = 95f) =>
            PlayPositionalSound(LightningSfxClips[Random.Range(0, LightningSfxClips.Length)], position, unitTimeScale, unitId, volumeScale, minDist, maxDist);

        void PlayImpact(int victimId)
        {
            if (victimId >= 0 && victimId < entries.Count && !entries[victimId].HiddenByFog)
                PlaySound(entries[victimId], "YH-hit");
        }

        const string ZenitsuBreath = "particles/main/heroes/zenitsu/zenitsu_d/zen_breath.vpcf";
        const string ZenitsuBurst = "particles/main/heroes/zenitsu/zenitsu_d/zenitsu_burst_futurework.vpcf";

        static bool NewZenitsuEvent(long tick, bool usePredicted, ref long seen, int shiftWindowTicks = 6) =>
            ConsumePredictedTick(tick, usePredicted, ref seen, shiftWindowTicks);

        bool ShowZenitsuFinisher(Entry e, Unit unit, bool usePredicted, bool hidden)
        {
            var d = ZenitsuD.Of(unit);
            if (d == null) return false;
            var zk = EnsureZenitsu(e);
            if (NewZenitsuEvent(d.LastFinisherTick, usePredicted, ref zk.SeenZenitsuFinisher) && !hidden && d.FinishDuration == ZenitsuD.FinisherDelay)
                PlaySound(e, Random.Range(0, 2) == 0 ? "Zenitsu/zenitsu_d_clear" : "Zenitsu/zenitsu_d_clear2");
            if (NewZenitsuEvent(d.LastBurstTick, usePredicted, ref zk.SeenZenitsuBurst))
            {
                var burstTargets = d.BurstTargets;
                for (int i = 0; i < burstTargets.Count; i++)
                {
                    int id = burstTargets[i];
                    if (id < 0 || id >= entries.Count) continue;
                    var target = entries[id];
                    if (target.HiddenByFog || !target.Transform.gameObject.activeSelf) continue;
                    PlaySound(target, Random.Range(0, 2) == 0 ? "Zenitsu/zenitsu_d_mark" : "Zenitsu/zenitsu_d_mark2");
                    SpawnTimed(ZenitsuBurst, unit, id, target.HitLocation, 0.75f, target.Transform.position, target.Transform.rotation, boneAttachment: target.HitLocation != null);
                }
            }
            if (!d.Finishing || d.FinishDuration != ZenitsuD.FinisherDelay) return false;
            const string clip = "spell17";
            float rate = ZenitsuD.FinisherRate * unit.TimeScale;
            if (e.Animation != null && e.Animation[clip] is AnimationState state)
            {
                if (e.Clip != clip && PlayFromStart(e, clip, rate, unit.TimeScale))
                    state.time = (ZenitsuD.FinisherDelay - unit.LockRemaining) * ZenitsuD.FinisherRate;
                state.speed = rate;
            }
            return true;
        }

        bool ShowZenitsuE(Entry e, Unit unit, bool usePredicted, bool hidden, bool own)
        {
            var air = ZenitsuE.Of(unit);
            if (air == null) return false;
            var zk = EnsureZenitsu(e);
            const string root = "particles/main/heroes/zenitsu/";
            var at = e.Transform;
            var ground = new Vector3(at.position.x, WorldScale.GroundY(at.position.x, at.position.z), at.position.z);
            if (hidden || !air.Airborne || air.Interrupted || ZenitsuE.AirDuration - air.AirRemaining >= ZenitsuE.RiseDuration)
            {
                if (zk.ZenitsuRise != null)
                {
                    if (hidden) zk.ZenitsuRise.Destroy();
                    else zk.ZenitsuRise.Stop();
                    zk.ZenitsuRise = null;
                }
            }
            if (hidden || !air.Airborne)
            {
                if (zk.ZenitsuFall != null)
                {
                    if (hidden) zk.ZenitsuFall.Destroy();
                    else zk.ZenitsuFall.Stop();
                    zk.ZenitsuFall = null;
                }
            }
            if (NewZenitsuEvent(air.LastHitTick, usePredicted, ref zk.SeenEHit) && air.TargetId >= 0 && air.TargetId < entries.Count)
            {
                var victim = entries[air.TargetId];
                if (!victim.HiddenByFog) PlaySound(victim, "Zenitsu/zenitsu_e_hit");
            }
            if (NewZenitsuEvent(air.LastAirTick, usePredicted, ref zk.SeenEAir) && !hidden && air.Airborne)
            {
                PlaySound(e, "Zenitsu/zenitsu_e_lift");
                var rise = SpawnTimed(root + "zenitsu_e/kez_katana_impale.vpcf", unit, unit.Id, null,
                    ZenitsuE.RiseDuration, at.position + Vector3.up * 2f, at.rotation);
                zk.ZenitsuRise = rise;
                rise?.SetControlPoint(3, ground + Vector3.up * ((air.AirHeight + ZenitsuE.CasterHeightOffset) * WorldScale.MetersPerUnit), at.rotation);
            }
            if (air.Airborne && (air.Interrupted || air.AirRemaining <= ZenitsuE.FallDuration + ZenitsuE.FallEffectLead)
                && NewZenitsuEvent(air.LastAirTick, usePredicted, ref zk.SeenEDrop) && !hidden)
            {
                PlaySound(e, "Zenitsu/zenitsu_e_drop");
                var fall = SpawnTimed(root + "zenitsu_dash/zen_lighting_impale_strike.vpcf", unit, unit.Id, null,
                    ZenitsuE.FallDuration + ZenitsuE.FallEffectLead, at.position + Vector3.up * 2.56f, at.rotation);
                zk.ZenitsuFall = fall;
                fall?.SetControlPoint(3, at.position - Vector3.up * 7.68f, at.rotation);
            }
            if (NewZenitsuEvent(air.LastLandTick, usePredicted, ref zk.SeenELand) && !hidden)
            {
                SpawnTimed(root + "zenitsu_e/zen_e_dust.vpcf", unit, -1, null, 1.6f, ground, at.rotation);
                // shortcut: stock projected decals, deferred light and inherited flecks are skipped by the VFX runtime; add them when this landing needs full Source parity.
                var crack = SpawnTimed(root + "zenitsu_dash/zen_aftershock_crack.vpcf", unit, -1, null, 1.5f, ground, at.rotation);
                VfxPlayer.SetControlPointValue(crack, 1, Vector3.one * 300f);
                crack?.SetControlPoint(3, ground, at.rotation);
                if (own) FollowCamera.Shake(22f, 0.4f);
            }
            if (!air.Airborne) return false;
            const string clip = "1";
            float baseRate = 0.7f * (1.35f / ZenitsuE.AirDuration);
            float rate = baseRate * unit.TimeScale;
            if (e.Animation != null && e.Animation[clip] is AnimationState state)
            {
                if (e.Clip != clip && PlayFromStart(e, clip, rate, unit.TimeScale))
                    state.time = (ZenitsuE.AirDuration - air.AirRemaining) * baseRate;
                state.speed = rate;
            }
            return true;
        }

        bool ShowZenitsuF(Entry e, Simulation drawnWorld, Unit unit, bool usePredicted, bool hidden, bool own, Unit viewer)
        {
            var f = ZenitsuF.Of(unit);
            if (own) RouteCamera = null;
            if (f == null) return false;
            var zk = EnsureZenitsu(e);
            const string root = "particles/main/heroes/zenitsu/";
            bool planning = unit.IsAlive && unit.Casting == f;
            bool lenStealth = drawnWorld != null && drawnWorld.HasLenStealth(unit);
            int shown = planning && !hidden && (own || (viewer != null && unit.Team != viewer.Team && !lenStealth)) ? f.Points.Count : 0;
            if (shown != zk.ShownRouteCount)
            {
                if (shown < zk.ShownRouteCount)
                {
                    foreach (var beam in zk.RouteEffects) beam.Destroy();
                    zk.RouteEffects.Clear();
                    zk.ShownRouteCount = 0;
                }
                var start = WorldScale.ToWorld(zk.ShownRouteCount > 0 ? f.Points[zk.ShownRouteCount - 1] : f.Origin);
                for (int i = zk.ShownRouteCount; i < shown; i++)
                {
                    var end = WorldScale.ToWorld(f.Points[i]);
                    var beam = VfxPlayer.Play(own ? root + "zenitsu_f/zenitsu_range.vpcf" : "particles/main/vfx/warning/zenitsu_f.vpcf", start, Quaternion.identity);
                    if (beam != null)
                    {
                        beam.BindClock(unit.Id);
                        beam.SetControlPoint(2, own ? start : end, Quaternion.identity);
                        if (own)
                        {
                            beam.SetControlPoint(1, end, Quaternion.identity);
                            VfxPlayer.SetControlPointValue(beam, 4, Vector3.one * 255f);
                            VfxPlayer.SetControlPointValue(beam, 6, Vector3.right);
                        }
                        zk.RouteEffects.Add(beam);
                    }
                    if (own)
                    {
                        var precast = VfxPlayer.Play(root + "zenitsu_f/zenitsu_precast_a.vpcf", start, Quaternion.identity);
                        if (precast != null)
                        {
                            precast.BindClock(unit.Id);
                            precast.SetControlPoint(2, end, Quaternion.identity);
                            zk.RouteEffects.Add(precast);
                        }
                    }
                    start = end;
                }
                zk.ShownRouteCount = shown;
            }
            if (own && planning && f.Points.Count > 0) RouteCamera = WorldScale.ToWorld(f.Points[f.Points.Count - 1]);
            if (NewZenitsuEvent(f.LastReleaseTick, usePredicted, ref zk.SeenFRelease))
            {
                zk.HeardGodspeedVictims.Clear();
                if (!hidden)
                {
                    SpawnTimed(root + "zenitsu_g/zenitsu_g_release.vpcf", unit, -1, null, 3.5f, e.Transform.position, e.Transform.rotation);
                    PlaySound(e, "Zenitsu/zenitsu_combo");
                }
            }
            if (NewZenitsuEvent(f.LastStrikeTick, usePredicted, ref zk.SeenFStrike))
            {
                if (IsPointVisible(f.StrikeOrigin))
                {
                    var origin = WorldScale.ToWorld(f.StrikeOrigin) + Vector3.up * 0.5f;
                    var strike = SpawnTimed(root + "zenitsu_f/zenitsu_strike.vpcf", unit, -1, null, 3f, origin, Quaternion.identity);
                    strike?.SetControlPoint(1, origin + Vector3.up * 14f, Quaternion.identity);
                    PlayPositionalSound("Zenitsu/zenitsu_F_vfx", origin, unit.TimeScale, unit.Id);
                    if (own || (viewer != null && !lenStealth && System.Numerics.Vector2.Distance(viewer.Position, f.StrikeOrigin) <= 1200f))
                        FollowCamera.Shake(12f, 1f);
                }
            }
            var hitTargets = f.HitTargets;
            for (int i = 0; i < hitTargets.Count; i++)
            {
                int id = hitTargets[i];
                if (zk.HeardGodspeedVictims.Add(id) && id >= 0 && id < entries.Count && !entries[id].HiddenByFog)
                    PlaySound(entries[id], "Zenitsu/zenitsu_e_drop");
            }
            if (!f.Releasing || !unit.IsAlive) return false;
            const string clip = "spell8";
            var fState = e.Animation != null ? e.Animation[clip] : null;
            if (fState != null)
            {
                if (e.Clip != clip && PlayFromStart(e, clip, unit.TimeScale, unit.TimeScale)) fState.time = ZenitsuF.ReleaseDuration - f.ReleaseRemaining;
                fState.speed = unit.TimeScale;
            }
            return true;
        }

        void ShowZenitsuR(Entry e, Unit unit, bool usePredicted, bool hidden)
        {
            var r = ZenitsuR.Of(unit);
            if (r == null) return;
            var zk = EnsureZenitsu(e);
            if (!r.OwnTarget || hidden) { zk.RImpulse?.Destroy(); zk.RImpulse = null; }
            if (NewZenitsuEvent(r.LastAirTick, usePredicted, ref zk.SeenRAir) && !hidden && r.OwnTarget && r.TargetId >= 0 && r.TargetId < entries.Count)
            {
                var victim = entries[r.TargetId];
                if (!victim.HiddenByFog)
                    zk.RImpulse = SpawnTimed("particles/main/vfx/vfx_hit_impulse.vpcf", unit, r.TargetId, victim.Transform,
                        r.AirRemaining, victim.Transform.position, victim.Transform.rotation);
            }
            if (r.HitTargets.Count < zk.RHitCount) zk.RHitCount = r.HitTargets.Count;
            if (unit.LastExecuteAbility == 7 && NewZenitsuEvent(unit.LastExecuteTick, usePredicted, ref zk.SeenRRelease)) zk.RHitCount = 0;
            while (zk.RHitCount < r.HitTargets.Count)
            {
                int id = r.HitTargets[zk.RHitCount++];
                if (id >= 0 && id < entries.Count && !entries[id].HiddenByFog)
                    PlaySound(entries[id], "Zenitsu/zenitsu_e_drop");
            }
        }

        void ShowZenitsuT(Entry e, Unit unit, bool usePredicted, bool hidden)
        {
            var t = ZenitsuT.Of(unit);
            if (t == null) return;
            var zk = EnsureZenitsu(e);
            if (NewZenitsuEvent(t.LastReleaseTick, usePredicted, ref zk.SeenDanceRelease))
            {
                zk.DanceHitCount = 0;
                if (!hidden) PlaySound(e, "Zenitsu/zenitsu_t_normal");
            }
            if (NewZenitsuEvent(t.LastOpeningTick, usePredicted, ref zk.SeenDanceOpening) && IsPointVisible(t.OpeningPosition))
            {
                var ground = WorldScale.ToWorld(t.OpeningPosition);
                var shock = SpawnTimed("particles/main/heroes/zenitsu/zenitsu_r/earthshaker_arcana_aftershock_v2.vpcf",
                    unit, -1, null, 1.5f, ground, Quaternion.identity);
                if (shock != null)
                {
                    VfxPlayer.SetControlPointValue(shock, 1, Vector3.one * t.AftershockRadius);
                    shock.SetControlPoint(3, ground, Quaternion.identity);
                }
            }
            bool pulsing = !hidden && unit.IsAlive && unit.Casting == t && t.LastPulseTick >= 0;
            SyncLoopEffect(ref zk.TPulse, pulsing, "particles/main/heroes/zenitsu/zenitsu_shared/4261000_seal.vpcf",
                unit.Id, e.Transform.position, e.Transform.rotation);
            if (t.HitTargets.Count < zk.DanceHitCount) zk.DanceHitCount = t.HitTargets.Count;
            while (zk.DanceHitCount < t.HitTargets.Count)
            {
                int id = t.HitTargets[zk.DanceHitCount++];
                if (id >= 0 && id < entries.Count && !entries[id].HiddenByFog)
                    PlaySound(entries[id], "Zenitsu/zenitsu_e_drop");
            }
        }

        bool ShowZenitsuCombo(Entry e, Unit unit, bool usePredicted, bool hidden, bool own)
        {
            var g = ZenitsuCombo.Of(unit);
            if (g == null) return false;
            var zk = EnsureZenitsu(e);
            for (int i = 0; i < lightningPool.Count; i++)
                if ((lightningOwners[i] == unit.Id || lightningOwners[i] < 0) && lightningPool[i] != null && lightningPool[i].isPlaying)
                {
                    bool bypass = i < lightningBypassMuffle.Count && lightningBypassMuffle[i];
                    ViewClock.ApplyBulletTimeAudio(lightningPool[i], null, lightningLowPassPool[i], unit.TimeScale, allowEnvironmentMuffle: !bypass);
                }
            const string root = "particles/main/heroes/zenitsu/";
            bool pulsing = !hidden && unit.IsAlive && unit.Casting == g && g.LastPulseTick >= 0;
            SyncLoopEffect(ref zk.ComboPulse, pulsing, root + "zenitsu_shared/4261000_seal.vpcf",
                unit.Id, e.Transform.position, e.Transform.rotation);

            if (g.BlinkEvent < zk.SeenComboBlink) zk.SeenComboBlink = g.BlinkEvent;
            if (NewZenitsuEvent(g.LastBlastTick, usePredicted, ref zk.SeenComboBlast, shiftWindowTicks: 12))
            {
                if (IsPointVisible(g.LaunchOrigin))
                {
                    SpawnTimed(root + "zenitsu_g/zenitsu_g_release.vpcf", unit, -1, null, 3.5f,
                        WorldScale.ToWorld(g.LaunchOrigin), e.Transform.rotation);
                    PlaySound(e, "Zenitsu/zenitsu_combo", 0.50f);
                }
            }
            if (g.BlinkEvent > zk.SeenComboBlink)
            {
                zk.SeenComboBlink = g.BlinkEvent;
                if (IsPointVisible(g.BlinkPosition))
                    SpawnTimed(root + "zenitsu_g/zen_blinkv2.vpcf", unit, -1, null, 2f,
                        WorldScale.ToWorld(g.BlinkPosition) + Vector3.up * (g.BlinkHeight * WorldScale.MetersPerUnit), Quaternion.identity);
            }
            if (NewZenitsuEvent(g.LastLightningTick, usePredicted, ref zk.SeenComboLightning, shiftWindowTicks: 4))
            {
                const float MaxComboLightningHearRadius = 22f;
                Vector3 soundAt = default;
                float bestHorizDistSq = float.PositiveInfinity;
                bool hasSound = false;
                var cam = Camera.main;
                var camPos = cam != null ? cam.transform.position : Vector3.zero;
                var camFwd = cam != null ? cam.transform.forward : Vector3.down;
                var lightningPositions = g.LightningPositions;
                for (int i = 0; i < lightningPositions.Count; i++)
                {
                    var position = lightningPositions[i];
                    if (!own && !IsPointVisible(position)) continue;
                    var at = WorldScale.ToWorld(position);
                    var fx = SpawnTimed(root + "zenitsu_g/zenitsu_lighting_strike.vpcf", unit, -1, null, ComboLightningVisualDuration, at, Quaternion.identity, destroyImmediate: true);
                    if (fx != null)
                    {
                        fx.MuteSounds = true;
                        fx.SetControlPoint(2, at, Quaternion.identity);
                    }
                    if (cam == null) continue;
                    float focusX = camPos.x, focusZ = camPos.z;
                    if (camFwd.y < -0.05f)
                    {
                        float tGround = (at.y - camPos.y) / camFwd.y;
                        if (tGround > 0f && tGround < 160f)
                        {
                            focusX = camPos.x + camFwd.x * tGround;
                            focusZ = camPos.z + camFwd.z * tGround;
                        }
                    }
                    float dx = at.x - focusX, dz = at.z - focusZ;
                    float horizDistSq = dx * dx + dz * dz;
                    if (horizDistSq <= MaxComboLightningHearRadius * MaxComboLightningHearRadius && (!hasSound || horizDistSq < bestHorizDistSq))
                    {
                        bestHorizDistSq = horizDistSq;
                        soundAt = at;
                        hasSound = true;
                    }
                }
                if (hasSound)
                {
                    if (g.LastLightningTick < zk.LastComboLightningSfxTick) zk.LastComboLightningSfxTick = -1;
                    if (zk.LastComboLightningSfxTick < 0 || g.LastLightningTick - zk.LastComboLightningSfxTick >= 42)
                    {
                        zk.LastComboLightningSfxTick = g.LastLightningTick;
                        float camHeight = Mathf.Max(0f, camPos.y - soundAt.y);
                        bool highFlight = own && g.Stage >= ThunderComboStage.Cinematic && camHeight > 24f;
                        float maxDist = highFlight ? Mathf.Max(34f, camHeight + 16f) : 34f;
                        float vol = highFlight ? 0.12f : 0.18f;
                        PlayLightningSound(soundAt, unit.TimeScale, unit.Id, volumeScale: vol, minDist: 6f, maxDist: maxDist);
                    }
                }
            }
            bool music = GameSettings.Current.MusicEnabled && own && unit.IsAlive && g.Stage >= ThunderComboStage.Cinematic;
            if (e.ComboMusic == null && music)
                e.ComboMusic = AddAudioSource(e.Transform.gameObject, spatial: false);
            if (zk.ComboSfx == null && music)
                zk.ComboSfx = AddAudioSource(e.Transform.gameObject, spatial: false);
            if (e.ComboMusic != null) e.ComboMusic.volume = GameSettings.Current.MusicVolume * 0.65f;
            if (!music)
            {
                if (e.ComboMusic != null) e.ComboMusic.Stop();
                if (zk.ComboSfx != null) zk.ComboSfx.Stop();
                zk.ComboMusicStarted = false;
            }
            else if (!zk.ComboMusicStarted)
            {
                zk.ComboMusicStarted = true;
                var ostClip = LoadClip("Zenitsu/zenitsu_G_ost" + (Random.Range(0, 2) == 0 ? "" : "2"));
                if (ostClip != null)
                {
                    e.ComboMusic.clip = ostClip;
                    e.ComboMusic.Play();
                    if (wasWorldPaused) e.ComboMusic.Pause();
                }
            }
            if (NewZenitsuEvent(unit.LastCastTick, usePredicted, ref zk.SeenComboCast))
            {
                if (unit.LastCastAbility == 9 && own) FollowCamera.Shake(10f, 5f);
                if (unit.LastCastAbility == 10)
                {
                    zk.HeardComboVictims.Clear();
                    if (own && zk.ComboSfx != null)
                    {
                        int sample = Random.Range(0, 3);
                        var clip = LoadClip("Zenitsu/zenitsu_G_q" + (sample == 0 ? "" : (sample + 1).ToString()));
                        if (clip != null) zk.ComboSfx.PlayOneShot(clip, GameSettings.Current.SfxVolume * 0.45f);
                    }
                }
            }
            if ((g.InFlight || zk.ComboStage >= ThunderComboStage.Flight) && ZenitsuD.Of(unit) is ZenitsuD zd)
            {
                var markedTargets = zd.MarkedTargets;
                for (int i = 0; i < markedTargets.Count; i++)
                {
                    int id = markedTargets[i];
                    if (zk.HeardComboVictims.Add(id) && id >= 0 && id < entries.Count && !entries[id].HiddenByFog)
                        PlaySound(entries[id], "Zenitsu/zenitsu_e_drop", 0.55f);
                }
            }
            string pose = g.Stage == ThunderComboStage.Overcharge ? "spell8"
                : g.Stage == ThunderComboStage.DashPrecast ? "spell8_reserve"
                : g.Stage == ThunderComboStage.Flight || g.Stage == ThunderComboStage.Blink ? "spell9_reserve" : null;
            var poseState = pose != null && e.Animation != null ? e.Animation[pose] : null;
            if (poseState != null && ZenitsuD.Of(unit)?.Finishing != true)
            {
                float rate = (g.Stage == ThunderComboStage.DashPrecast ? 1.2f : 1f) * unit.TimeScale;
                if (zk.ComboStage != g.Stage || e.Clip != pose) PlayFromStart(e, pose, rate, unit.TimeScale);
                poseState.speed = rate;
            }
            zk.ComboStage = g.Stage;
            return g.Active;
        }

        static bool ShowZenitsuChargeAndDash(Entry e, Unit unit, bool hidden)
        {
            if (unit.Loadout != Loadouts.Zenitsu && ZenitsuD.Of(unit) == null) return false;
            var zk = EnsureZenitsu(e);
            SyncZenitsuBreath(e, zk, unit, hidden);
            bool charging = unit.IsAlive && !unit.IsStunned && (unit.Casting is ZenitsuChargedDash || unit.Casting is ZenitsuF || unit.Casting is ZenitsuCombo);
            var dance = ZenitsuT.Of(unit);
            bool preparing = unit.IsAlive && !unit.IsStunned && (ZenitsuR.Of(unit)?.Stage == ThunderLaunchStage.Windup || dance?.Preparing == true);
            var dash = unit.Dash;
            bool routeDash = dash != null && dash.AbilityIndex >= 0 && unit.Abilities[dash.AbilityIndex] is ZenitsuF;
            bool comboDash = dash != null && dash.AbilityIndex >= 0 && unit.Abilities[dash.AbilityIndex] is ZenitsuComboDash;
            bool dashing = unit.IsAlive && dash != null && dash.AbilityIndex >= 0 && (unit.Abilities[dash.AbilityIndex] is ZenitsuChargedDash || routeDash || comboDash);
            bool falling = ZenitsuE.Of(unit)?.Falling == true;
            const string root = "particles/main/heroes/zenitsu/";
            const string chargePath = root + "zenitsu_shared/zenitsu_charge.vpcf";
            string path = hidden ? null : charging ? chargePath
                : comboDash ? root + "zenitsu_dash/stormspirit_orchid_ball_lightning_big.vpcf"
                : dashing && dance?.Stage == ThunderDanceStage.Passes ? root + "zenitsu_r/zen_dash_lightning.vpcf"
                : routeDash ? root + "zenitsu_f/stormspirit_orchid_ball_lightning_withtrails.vpcf"
                : dashing || falling ? root + (falling || ZenitsuChargedDash.IsFullDash(unit) ? "zenitsu_dash/stormspirit_orchid_ball_lightning.vpcf"
                    : "zenitsu_shared/stormspirit_orchid_ball_lightning_simple.vpcf") : null;

            var at = e.Transform;
            if (zk.ZenitsuEffectPath != path)
            {
                if (zk.ZenitsuEffect is VfxPlayer.Effect previous)
                {
                    if (hidden) previous.Destroy();
                    else
                    {
                        if (zk.ZenitsuEffectPath == chargePath)
                            previous.ClockMultiplier = 1f;
                        else
                            previous.SetControlPoint(2, at.position, at.rotation);
                        previous.Stop();
                    }
                }
                zk.ZenitsuEffectPath = path;
                zk.ZenitsuEffect = path != null ? VfxPlayer.Play(path, at.position, at.rotation) : null;
                zk.ZenitsuEffect?.BindClock(unit.Id);
                BindParticleModel(zk.ZenitsuEffect, e);
            }

            if (!charging && !dashing && !preparing)
            {
                if (zk.ZenitsuEffect != null)
                {
                    zk.ZenitsuEffect.ClockMultiplier = 1f;
                    zk.ZenitsuEffect.SetControlPoint(2, at.position, at.rotation);
                }
                return false;
            }
            string clip = charging || preparing ? "spell9" : routeDash ? "walk" : "spell15";
            float clockMultiplier = charging && (unit.Casting is ZenitsuChargedDash || unit.Casting is ZenitsuF)
                ? unit.ResourceGainMultiplier
                : dashing ? dash.Clock.Scale : 1f;
            float rate = unit.TimeScale * clockMultiplier;
            var clipState = e.Animation != null ? e.Animation[clip] : null;
            float poseScale = charging && unit.Casting is ZenitsuF f && clipState != null
                ? clipState.length / Mathf.Max(0.01f, f.ChargeCastDuration)
                : charging && unit.Casting is ZenitsuT t && clipState != null ? clipState.length / Mathf.Max(0.01f, t.CastTimeFor(unit)) : 1f;
            if (charging && unit.Casting is ZenitsuCombo g && clipState != null) poseScale = clipState.length / g.CastTime;
            if (clipState != null)
            {
                if (e.Clip != clip && PlayFromStart(e, clip, rate * poseScale, unit.TimeScale))
                {
                    float elapsed = charging ? unit.Casting is ZenitsuF godspeed ? godspeed.ChargeCastDuration - unit.CastRemaining
                        : unit.Casting.CastTimeFor(unit) - unit.CastRemaining
                        : preparing ? dance?.Preparing == true
                            ? (dance.Stage == ThunderDanceStage.CloseWindup ? ZenitsuT.CloseWindupDuration : ZenitsuT.DistantWindupDuration) - dance.StageRemaining
                            : ZenitsuR.WindupDuration - ZenitsuR.Of(unit).StageRemaining : dash.Elapsed;
                    clipState.time = charging || preparing ? elapsed * poseScale : elapsed % clipState.length;
                }
                clipState.speed = rate * poseScale;
            }
            if (zk.ZenitsuEffect != null)
            {
                zk.ZenitsuEffect.ClockMultiplier = clockMultiplier;
                zk.ZenitsuEffect.SetControlPoint(charging ? 0 : 2, at.position, at.rotation);
            }
            return true;
        }

        static void SyncZenitsuBreath(Entry e, ZenitsuLoadoutView zk, Unit unit, bool hidden)
        {
            const float BreathRestartInterval = 0.24f;
            bool breathing = !hidden && unit.IsAlive && !unit.IsStunned && unit.Casting is ZenitsuD;
            if (breathing && unit.Casting is ZenitsuD zd)
            {
                bool talented = ZenitsuTalents.HasThunderBreathing(unit);
                if (zk.BreathFx == null || !zk.BreathFx.IsAlive)
                {
                    var bone = zk.Breath;
                    var pos = bone != null ? bone.position : e.Transform.position;
                    var rot = bone != null ? bone.rotation : e.Transform.rotation;
                    var fx = VfxPlayer.Play(ZenitsuBreath, pos, rot);
                    if (fx != null)
                    {
                        if (talented) fx.System?.SuppressInstantaneousEmitters();
                        fx.BindClock(unit.Id);
                        fx.Attachment = bone;
                        fx.AttachmentIsBone = bone != null;
                        if (bone != null) fx.SetBoneAttachmentControlPoint(0, pos, rot);
                        zk.BreathFx = fx;
                        zk.BreathPulseTimer = BreathRestartInterval;
                    }
                }
                else if (!VfxPlayer.Paused && zd.CastTimeFor(unit) > zd.CastTime + 0.05f)
                {
                    zk.BreathPulseTimer -= Time.deltaTime * unit.TimeScale * ViewClock.GlobalTimeScale;
                    if (zk.BreathPulseTimer <= 0f && unit.CastRemaining > 0.08f)
                    {
                        if (talented) zk.BreathFx.System?.RestartContinuousEmitters();
                        else zk.BreathFx.System?.Restart();
                        zk.BreathPulseTimer = BreathRestartInterval;
                    }
                }
            }
            else
            {
                if (zk.BreathFx != null)
                {
                    if (hidden) zk.BreathFx.Destroy();
                    else if (zk.BreathFx.IsAlive) zk.BreathFx.Stop();
                    zk.BreathFx = null;
                    zk.BreathPulseTimer = 0f;
                }
                if (e.Clip == "spell7" && e.ActionRemaining > 0f && unit.Casting == null)
                {
                    e.ActionRemaining = 0f;
                    e.PlayOutRate = -1f;
                }
            }
        }

        void ShowZenitsuEndlessBeacon(Entry e, Unit unit, bool own)
        {
            var d = ZenitsuD.Of(unit);
            if (d == null)
            {
                if (e.LoadoutView is ZenitsuLoadoutView stale && stale.BeaconRoot != null && stale.BeaconRoot.activeSelf)
                    stale.BeaconRoot.SetActive(false);
                return;
            }
            var zk = EnsureZenitsu(e);
            bool visible = own && unit.IsAlive && d.BeaconActive && ZenitsuTalents.HasEndlessThunder(unit);
            if (!visible)
            {
                if (zk.BeaconRoot != null && zk.BeaconRoot.activeSelf) zk.BeaconRoot.SetActive(false);
                return;
            }
            if (zk.BeaconRoot == null)
            {
                zk.BeaconRoot = new GameObject("ZenitsuEndlessBeacon");
                var shader = Shader.Find("Sprites/Default");
                zk.BeaconMaterial = shader != null ? new Material(shader) { name = "ZenitsuBeaconMat" } : null;
                zk.BeaconOuter = CreateBeaconLine(zk.BeaconRoot.transform, "Outer", zk.BeaconMaterial, 0.14f, loop: true);
                zk.BeaconTimerArc = CreateBeaconLine(zk.BeaconRoot.transform, "TimerArc", zk.BeaconMaterial, 0.09f, loop: false);
                zk.BeaconCore = CreateBeaconLine(zk.BeaconRoot.transform, "Core", zk.BeaconMaterial, 0.08f, loop: true);
                zk.BeaconRangeRing = CreateBeaconLine(zk.BeaconRoot.transform, "ClickRange", zk.BeaconMaterial, 0.08f, loop: true);
            }
            if (!zk.BeaconRoot.activeSelf) zk.BeaconRoot.SetActive(true);

            var center = WorldScale.ToWorld(d.BeaconPosition);
            var heroCenter = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(unit.Position);
            float frac = Mathf.Clamp01(d.BeaconRemaining / Mathf.Max(0.01f, ZenitsuTalents.EndlessBeaconDuration));
            float fade = d.BeaconRemaining < 1.2f ? Mathf.Clamp01(d.BeaconRemaining / 1.2f) : 1f;
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 7.5f);
            float outerR = ZenitsuTalents.EndlessBeaconRadius * WorldScale.MetersPerUnit;
            float clickR = ZenitsuTalents.EndlessBeaconInteractRange * WorldScale.MetersPerUnit;
            float distToBeacon = System.Numerics.Vector2.Distance(unit.Position, d.BeaconPosition);
            bool anyReachable = distToBeacon <= ZenitsuTalents.EndlessBeaconInteractRange + ZenitsuTalents.EndlessBeaconRadius;
            float reachDim = anyReachable ? 1f : 0.45f;

            var outerCol = anyReachable
                ? new Color(1.00f, 0.88f, 0.24f, 0.88f * pulse * fade)
                : new Color(0.75f, 0.72f, 0.56f, 0.50f * fade);
            var arcCol = new Color(0.42f, 0.90f, 1.00f, 0.92f * fade * reachDim);
            var coreCol = new Color(1.00f, 0.96f, 0.62f, 0.80f * pulse * fade * reachDim);
            var rangeCol = anyReachable
                ? new Color(0.95f, 0.86f, 0.35f, 0.48f * fade)
                : new Color(0.85f, 0.55f, 0.35f, 0.36f * fade);

            UpdateBeaconRing(zk.BeaconOuter, center, outerR, 48, 1f, 0.09f, outerCol);
            UpdateBeaconRing(zk.BeaconTimerArc, center, outerR * 0.90f, 48, frac, 0.11f, arcCol);
            UpdateBeaconRing(zk.BeaconCore, center, 0.55f * (0.90f + 0.14f * pulse), 24, 1f, 0.12f, coreCol);
            UpdateBeaconRing(zk.BeaconRangeRing, heroCenter, clickR, 72, 1f, 0.07f, rangeCol);
        }

        static LineRenderer CreateBeaconLine(Transform parent, string name, Material mat, float width, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = loop;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.numCornerVertices = 2;
            lr.numCapVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            if (mat != null) lr.sharedMaterial = mat;
            return lr;
        }

        static void UpdateBeaconRing(LineRenderer lr, Vector3 center, float radius, int segments, float fraction, float yOffset, Color color)
        {
            if (lr == null) return;
            lr.startColor = color;
            lr.endColor = color;
            if (fraction <= 0.005f) { lr.positionCount = 0; return; }
            int count = lr.loop ? segments : Mathf.Max(2, Mathf.CeilToInt(segments * fraction) + 1);
            lr.positionCount = count;
            float maxAngle = Mathf.PI * 2f * (lr.loop ? 1f : fraction);
            float denom = lr.loop ? count : (count - 1);
            for (int i = 0; i < count; i++)
            {
                float a = (i / denom) * maxAngle;
                float x = center.x + Mathf.Cos(a) * radius;
                float z = center.z + Mathf.Sin(a) * radius;
                lr.SetPosition(i, new Vector3(x, WorldScale.GroundY(x, z) + yOffset, z));
            }
        }
    }
}
