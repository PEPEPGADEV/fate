using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class LeiHengComboFxState
        {
            public LeiHengComboStage LastStage = LeiHengComboStage.None;
            public int LastPassIndex = -1;
            public float WindupAccum;
            public float RushTrailAccum;
            public float ReIgniteAccum;
            public bool ReIgniteSecondPulse;
            public bool Coin5PointPrimed;
            public bool Coin5BlastFired;
            public bool AerialApexFlared;
            public bool AerialDiveStarted;
            public float FinisherSmokeAccum;

            public void Reset(LeiHengComboStage stage = LeiHengComboStage.None, int passIndex = -1)
            {
                LastStage = stage;
                LastPassIndex = passIndex;
                WindupAccum = RushTrailAccum = ReIgniteAccum = FinisherSmokeAccum = 0f;
                ReIgniteSecondPulse = Coin5PointPrimed = Coin5BlastFired = AerialApexFlared = AerialDiveStarted = false;
            }
        }

        static readonly Vector3 BodyCenterOffset = new Vector3(0f, 1.05f, 0f);

        static LeiHengComboFxState EnsureLeiHengComboFx(LeiHengLoadoutView lv) => lv.ComboFx ??= new LeiHengComboFxState();

        static void MarkLeiHengComboFxSeen(LeiHengLoadoutView lv, Unit unit)
        {
            if (lv == null) return;
            var st = EnsureLeiHengComboFx(lv);
            var gc = LeiHengCombo.Of(unit);
            if (gc == null || !gc.Active) { st.Reset(); return; }
            st.Reset(gc.Stage, gc.PassIndex);
            float p = gc.StageProgress;
            st.ReIgniteSecondPulse = gc.Stage == LeiHengComboStage.ReIgnite && p >= 0.55f;
            st.Coin5PointPrimed = gc.Stage == LeiHengComboStage.FlurryPass && gc.PassIndex >= 4 && p >= 0.16f;
            st.Coin5BlastFired = gc.Stage == LeiHengComboStage.FlurryPass && gc.PassIndex >= 4 && p >= 0.42f;
            st.AerialApexFlared = gc.Stage == LeiHengComboStage.AerialBlitz && p >= 0.44f;
            st.AerialDiveStarted = gc.Stage == LeiHengComboStage.AerialBlitz && p >= 0.62f;
        }

        static void CleanupLeiHengComboFx(LeiHengLoadoutView lv) => lv?.ComboFx?.Reset();

        void OnLeiHengComboCastStart(Entry e, LeiHengLoadoutView lv, Unit unit, bool hidden)
        {
            if (lv != null) EnsureLeiHengComboFx(lv).Reset();
            if (hidden || e?.Transform == null || unit == null) return;

            Vector3 pos = e.Transform.position;
            SpawnLeiHengChargeRing(unit.Id, e.Transform, BodyCenterOffset, pos + BodyCenterOffset, savage: true, radius: 1.75f, duration: 0.42f, contract: true);
            SpawnLeiHengInwardWind(unit.Id, pos, radius: 1.90f, scale: 0.95f, spokes: 4);
            SpawnLeiHengFlashLight(unit.Id, pos + Vector3.up * 1.15f, new Color(1.0f, 0.36f, 0.22f), 6.5f, 6.8f, 0.34f);
        }

        void OnLeiHengComboExecute(Entry e, LeiHengLoadoutView lv, Unit unit, bool hidden)
        {
            if (lv != null) EnsureLeiHengComboFx(lv).Reset(LeiHengComboStage.Rush, 0);
            if (hidden || e?.Transform == null || unit == null) return;
            FireLeiHengComboRushLaunch(e, unit, LeiHengCombo.Of(unit));
        }

        void OnLeiHengComboDashHit(Entry e, LeiHengLoadoutView lv, Unit unit, in SimEvent ev, bool hidden)
        {
            if (hidden || unit == null) return;

            Vector3 hitCenter = ev.Position.LengthSquared() > 1e-4f
                ? WorldScale.ToWorld(ev.Position) + Vector3.up * 1.05f
                : (e?.Transform != null ? e.Transform.position + Vector3.up * 1.05f : Vector3.zero);
            Vector3 hitDir = e?.Transform != null ? FlatForward(e.Transform, default) : Vector3.forward;

            SpawnLeiHengImpactSparks(unit.Id, hitCenter, hitDir, LeiHengAmmoKind.Savage, scale: 1.65f, lanceFlash: true);
            SpawnLeiHengChargeRing(unit.Id, null, Vector3.zero, hitCenter, savage: true, radius: 1.85f, duration: 0.36f, contract: false);
            SpawnLeiHengFlashLight(unit.Id, hitCenter, new Color(1.0f, 0.16f, 0.42f), 9.5f, 8.0f, 0.28f);
        }

        void StepLeiHengComboFx(Entry e, int entryIndex, Simulation drawnWorld, Unit unit, LeiHengLoadoutView lv, LeiHengCombo gc, bool localOwned, bool isComboParticipant, bool hidden)
        {
            if (lv == null) return;
            var st = EnsureLeiHengComboFx(lv);
            if (e?.Transform == null || unit == null || !unit.IsAlive || gc == null) { st.Reset(); return; }

            float dt = wasWorldPaused ? 0f : frameDt * ResolveUnitClock(entryIndex);
            Vector3 pos = e.Transform.position;

            // Cast Windup: pulsing crimson-magenta SKL5_Charge ring + inward ground wind vortex every 0.22s.
            if (unit.Casting == gc)
            {
                st.LastStage = LeiHengComboStage.None;
                st.LastPassIndex = -1;
                if (!hidden && dt > 0f && (st.WindupAccum += dt) >= 0.22f)
                {
                    st.WindupAccum = 0f;
                    SpawnLeiHengChargeRing(unit.Id, e.Transform, BodyCenterOffset, pos + BodyCenterOffset, savage: true, radius: 1.55f, duration: 0.34f, contract: true);
                    SpawnLeiHengInwardWind(unit.Id, pos, radius: 1.75f, scale: 0.85f, spokes: 4);
                    SpawnLeiHengComboEmbers(unit.Id, pos + Vector3.up * 0.55f, Vector3.up * 3.0f, 2, 0.75f, 1.0f);
                }
                return;
            }

            if (!gc.Active)
            {
                if (st.LastStage != LeiHengComboStage.None || st.LastPassIndex != -1 || st.WindupAccum > 0f) st.Reset();
                return;
            }

            Vector3 fwd = FlatForward(e.Transform, gc.RushDirection);
            bool stageChanged = gc.Stage != st.LastStage;
            bool beatChanged = stageChanged || gc.PassIndex != st.LastPassIndex;
            float p = gc.StageProgress;

            switch (gc.Stage)
            {
                case LeiHengComboStage.Rush:
                    if (stageChanged)
                    {
                        st.RushTrailAccum = 0f;
                        if (!hidden) FireLeiHengComboRushLaunch(e, unit, gc);
                    }
                    if (!hidden && dt > 0f && (st.RushTrailAccum += dt) >= 0.045f)
                    {
                        st.RushTrailAccum = 0f;
                        SpawnLeiHengWindStreaks(unit.Id, pos, -fwd, LeiHengAmmoKind.Savage, count: 2, scale: 1.15f);
                        SpawnLeiHengComboEmbers(unit.Id, pos + Vector3.up * 0.85f, -fwd * 5.2f + Vector3.up * 1.4f, 3, 0.55f, 1.15f);
                    }
                    break;

                case LeiHengComboStage.FlurryPause:
                    if (beatChanged && !hidden) FireLeiHengComboPauseCue(e, lv, unit, gc.PassIndex, pos, fwd);
                    break;

                case LeiHengComboStage.FlurryPass:
                    if (beatChanged)
                    {
                        st.Coin5PointPrimed = st.Coin5BlastFired = false;
                        st.RushTrailAccum = 0f;
                        if (!hidden)
                        {
                            bool isJetPass = gc.PassIndex == 1 || gc.PassIndex == 3 || gc.PassIndex >= 4;
                            SpawnLeiHengDashLaunch(unit.Id, pos, fwd, LeiHengAmmoKind.Savage, scale: isJetPass ? 1.25f : 0.95f);
                            Vector3 breechPos = WeaponWorldPos(e, lv, new Vector3(0f, 0.28f, 0f), new Vector3(0f, 0.95f, -0.25f));
                            SpawnLeiHengGunBurst(unit.Id, breechPos, -fwd, LeiHengAmmoKind.Savage, isJetPass ? 1.18f : 0.85f, gc.PassIndex == 1 || gc.PassIndex == 3);
                        }
                    }
                    // Coin 5 deep lunging point prime flare (p=0.16) -> cataclysmic cannon-blast cleave pass-through (p=0.42..0.68)!
                    if (gc.PassIndex >= 4 && p >= 0.16f && !st.Coin5PointPrimed)
                    {
                        st.Coin5PointPrimed = true;
                        if (!hidden)
                        {
                            Vector3 tipPos = WeaponWorldPos(e, lv, new Vector3(0f, 1.15f, 0f), new Vector3(0f, 1.05f, 1.35f));
                            SpawnLeiHengChargeRing(unit.Id, lv.WeaponBone != null ? lv.WeaponBone : e.Transform,
                                lv.WeaponBone != null ? new Vector3(0f, 1.05f, 0f) : new Vector3(0f, 1.05f, 1.25f),
                                tipPos, savage: true, radius: 1.45f, duration: 0.28f, contract: true);
                            SpawnLeiHengImpactSparks(unit.Id, tipPos, fwd, LeiHengAmmoKind.Savage, scale: 1.25f, lanceFlash: true);
                        }
                    }
                    if (gc.PassIndex >= 4 && p >= 0.42f && !st.Coin5BlastFired)
                    {
                        st.Coin5BlastFired = true;
                        if (localOwned || isComboParticipant) FollowCamera.Shake(13.5f, 0.28f);
                        if (!hidden)
                        {
                            Vector3 muzzlePos = WeaponWorldPos(e, lv, new Vector3(0f, 0.72f, 0f), new Vector3(0f, 1.02f, 0.85f));
                            Vector3 blastDir = WorldScale.ToWorld(gc.VictimAnchor) - muzzlePos;
                            blastDir.y = 0f;
                            Vector3 dirN = blastDir.sqrMagnitude > 1e-4f ? blastDir.normalized : fwd;
                            SpawnLeiHengGunBurst(unit.Id, muzzlePos, dirN, LeiHengAmmoKind.Savage, 2.35f, true);
                            SpawnLeiHengChargeRing(unit.Id, null, Vector3.zero, muzzlePos + dirN * 0.6f, savage: true, radius: 2.65f, duration: 0.34f, contract: false);
                            SpawnLeiHengDashLaunch(unit.Id, pos, dirN, LeiHengAmmoKind.Savage, scale: 1.65f);
                        }
                    }
                    if (gc.PassIndex >= 4 && !hidden && dt > 0f && p >= 0.42f && p <= 0.68f && (st.RushTrailAccum += dt) >= 0.032f)
                    {
                        st.RushTrailAccum = 0f;
                        SpawnLeiHengWindStreaks(unit.Id, pos, -fwd, LeiHengAmmoKind.Savage, count: 3, scale: 1.40f);
                        SpawnLeiHengComboEmbers(unit.Id, pos + Vector3.up * 0.75f, -fwd * 7.5f + Vector3.up * 1.2f, 4, 0.60f, 1.35f);
                    }
                    break;

                case LeiHengComboStage.ReIgnite:
                    if (stageChanged) { st.ReIgniteAccum = 0f; st.ReIgniteSecondPulse = false; }
                    if (p >= 0.55f && !st.ReIgniteSecondPulse)
                    {
                        st.ReIgniteSecondPulse = true;
                        if (!hidden)
                        {
                            SpawnLeiHengChargeRing(unit.Id, e.Transform, BodyCenterOffset, pos + BodyCenterOffset, savage: true, radius: 2.35f, duration: 0.34f, contract: false);
                            Vector3 breechPos = WeaponWorldPos(e, lv, new Vector3(0f, 0.28f, 0f), new Vector3(0f, 0.95f, -0.25f));
                            SpawnLeiHengGunBurst(unit.Id, breechPos, (-fwd + Vector3.up * 0.25f).normalized, LeiHengAmmoKind.Savage, 1.25f, false);
                        }
                    }
                    if (!hidden && dt > 0f && (st.ReIgniteAccum += dt) >= 0.16f)
                    {
                        st.ReIgniteAccum = 0f;
                        SpawnLeiHengComboEmbers(unit.Id, pos + Vector3.up * 0.45f, Vector3.up * 3.4f, 2, 0.65f, 1.05f);
                    }
                    break;

                case LeiHengComboStage.AerialBlitz:
                    if (stageChanged)
                    {
                        st.RushTrailAccum = 0f;
                        st.AerialApexFlared = st.AerialDiveStarted = false;
                        if (!hidden)
                        {
                            // Diagonal backward-downward jet blast launches Lei Heng forward along the sweeping ~38-deg leap arc!
                            SpawnLeiHengGunBurst(unit.Id, pos + Vector3.up * 0.65f, (-fwd * 0.85f + Vector3.down * 0.52f).normalized, LeiHengAmmoKind.Savage, 2.05f, true);
                            SpawnLeiHengGroundEruption(unit.Id, pos, 2.40f, LeiHengAmmoKind.Savage, heavy: false);
                        }
                    }
                    if (p >= 0.44f && !st.AerialApexFlared)
                    {
                        st.AerialApexFlared = true;
                        if (!hidden)
                        {
                            Vector3 apexPos = pos + BodyCenterOffset;
                            SpawnLeiHengChargeRing(unit.Id, e.Transform, BodyCenterOffset, apexPos, savage: false, radius: 1.55f, duration: 0.32f);
                            SpawnLeiHengChargeRing(unit.Id, e.Transform, BodyCenterOffset, apexPos, savage: true, radius: 2.15f, duration: 0.36f);
                            SpawnLeiHengFlashLight(unit.Id, apexPos, new Color(1.0f, 0.42f, 0.22f), 9.0f, 8.5f, 0.30f);
                        }
                    }
                    if (p >= 0.62f && !st.AerialDiveStarted)
                    {
                        st.AerialDiveStarted = true;
                        if (!hidden)
                        {
                            Vector3 diveDir = WorldScale.ToWorld(gc.VictimAnchor) - pos;
                            diveDir = diveDir.sqrMagnitude > 1e-4f ? diveDir.normalized : (Vector3.down + fwd * 0.55f).normalized;
                            SpawnLeiHengGunBurst(unit.Id, pos + Vector3.up * 0.90f, (Vector3.up - fwd * 0.45f).normalized, LeiHengAmmoKind.Savage, 1.45f, true);
                            SpawnLeiHengDiveStreaks(unit.Id, pos + Vector3.up * 0.65f, diveDir, count: 6);
                        }
                    }
                    if (!hidden && dt > 0f && (st.RushTrailAccum += dt) >= 0.036f)
                    {
                        st.RushTrailAccum = 0f;
                        Vector3 vel = p < 0.44f ? Vector3.down * 4.2f - fwd * 4.5f : Vector3.up * 5.2f - fwd * 3.8f;
                        SpawnLeiHengComboEmbers(unit.Id, pos + Vector3.up * 0.60f, vel, 3, 0.50f, 1.20f);
                    }
                    break;

                case LeiHengComboStage.FinisherHold:
                    if (stageChanged) st.FinisherSmokeAccum = 0f;
                    if (!hidden && dt > 0f && p < 0.75f && (st.FinisherSmokeAccum += dt) >= 0.14f)
                    {
                        st.FinisherSmokeAccum = 0f;
                        SpawnLeiHengCraterSmolder(unit.Id, WorldScale.ToWorld(gc.LastFinisherPos), radius: 1.95f);
                    }
                    break;
            }

            st.LastStage = gc.Stage;
            st.LastPassIndex = gc.PassIndex;
        }

        void TriggerLeiHengComboPassFx(Entry e, LeiHengLoadoutView lv, Unit unit, LeiHengCombo gc, bool localOwned, bool isComboParticipant, bool hidden)
        {
            if (gc == null) return;
            int cIdx = Mathf.Clamp(gc.PassIndex, 0, 4);
            if (localOwned || isComboParticipant) FollowCamera.Shake(7.5f + cIdx * 1.1f, 0.20f);
            if (hidden || e?.Transform == null || unit == null) return;

            Vector3 casterPos = e.Transform.position;
            Vector3 victimGround = WorldScale.ToWorld(gc.VictimAnchor);
            Vector3 victimCenter = victimGround + Vector3.up * 1.12f;
            Vector3 fwd = FlatForward(e.Transform, gc.RushDirection);
            Quaternion casterRot = Quaternion.LookRotation(fwd, Vector3.up);
            Vector3 midOrigin = Vector3.Lerp(casterPos, victimGround, 0.38f) + Vector3.up * 1.12f;

            switch (cIdx)
            {
                case 0: // Coin 1: grounded overhead downward chop (Top -> Ground: roll=-82 deg)
                    SpawnLeiHengSlashArc(unit.Id, midOrigin + Vector3.up * 0.22f, casterRot, 2.95f, 185f, false, LeiHengAmmoKind.Savage, 0.30f, -82f, 12f, true, 1.55f);
                    SpawnLeiHengGroundEruption(unit.Id, victimGround, 1.85f, LeiHengAmmoKind.Savage, heavy: false);
                    break;
                case 1: // Coin 2: horizontal spinning pass-through cleave (skill_3 f60..67)
                    SpawnLeiHengSlashArc(unit.Id, victimCenter, casterRot, 3.25f, 210f, true, LeiHengAmmoKind.Savage, 0.30f, 8f, 0f, true, 1.55f);
                    SpawnLeiHengWindStreaks(unit.Id, victimGround, fwd, LeiHengAmmoKind.Savage, count: 5, scale: 1.35f);
                    break;
                case 2: // Coin 3: colossal 45° overhead-to-low crescent pass-through (High-Right -> Low-Left: flip=true, roll=+42 deg)
                    SpawnLeiHengSlashArc(unit.Id, victimCenter + Vector3.up * 0.14f, casterRot, 3.65f, 215f, true, LeiHengAmmoKind.Savage, 0.34f, 42f, 0f, true, 1.75f);
                    SpawnLeiHengGlyphBurst(unit.Id, victimGround, LeiHengAmmoKind.Savage, count: 4, radius: 1.45f);
                    SpawnLeiHengGroundEruption(unit.Id, victimGround, 2.15f, LeiHengAmmoKind.Savage, heavy: false);
                    break;
                case 3: // Coin 4: low-right -> high-left rising jet pass-through (flip=true, roll=-34 deg)
                    SpawnLeiHengSlashArc(unit.Id, victimCenter - Vector3.up * 0.08f, casterRot, 3.35f, 210f, true, LeiHengAmmoKind.Savage, 0.32f, -34f, -10f, true, 1.65f);
                    SpawnLeiHengGunBurst(unit.Id, casterPos + Vector3.up * 0.85f - fwd * 0.30f, -fwd, LeiHengAmmoKind.Savage, scale: 1.15f, heavy: false);
                    break;
                default: // Coin 5: cataclysmic double-crescent cannon blast pass-through
                    SpawnLeiHengSlashArc(unit.Id, victimCenter, casterRot, 4.35f, 225f, true, LeiHengAmmoKind.Savage, 0.38f, 18f, 0f, true, 2.15f);
                    SpawnLeiHengSlashArc(unit.Id, victimCenter + Vector3.up * 0.14f, casterRot, 4.10f, 215f, false, LeiHengAmmoKind.Savage, 0.36f, -24f, 0f, true, 1.95f);
                    SpawnLeiHengGroundEruption(unit.Id, victimGround, 2.75f, LeiHengAmmoKind.Savage, heavy: true);
                    SpawnLeiHengGlyphBurst(unit.Id, victimGround, LeiHengAmmoKind.Savage, count: 5, radius: 1.85f);
                    break;
            }

            SpawnLeiHengImpactSparks(unit.Id, victimCenter, fwd, LeiHengAmmoKind.Savage, scale: 1.45f, lanceFlash: true);
        }

        void TriggerLeiHengComboReIgniteFx(Entry e, LeiHengLoadoutView lv, Unit unit, LeiHengCombo gc, bool hidden)
        {
            if (lv != null)
            {
                var st = EnsureLeiHengComboFx(lv);
                st.ReIgniteAccum = 0f;
                st.ReIgniteSecondPulse = false;
            }
            if (hidden || e?.Transform == null || unit == null) return;

            Vector3 pos = e.Transform.position;
            Vector3 fwd = FlatForward(e.Transform, gc?.RushDirection ?? default);
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            Vector3 chamberPos = WeaponWorldPos(e, lv, new Vector3(0f, 0.30f, 0f), new Vector3(0.22f, 1.05f, 0.35f));

            SpawnLeiHengShellEject(unit.Id, chamberPos, (right * 0.85f - fwd * 0.45f).normalized, Vector3.up, count: 6, savage: true);
            SpawnLeiHengChargeRing(unit.Id, e.Transform, BodyCenterOffset, pos + BodyCenterOffset, savage: true, radius: 1.95f, duration: 0.42f, contract: true);
            SpawnLeiHengInwardWind(unit.Id, pos, radius: 2.00f, scale: 1.10f, spokes: 4);
            SpawnLeiHengFlashLight(unit.Id, pos + BodyCenterOffset, new Color(1.0f, 0.14f, 0.34f), 8.5f, 7.5f, 0.38f);
        }

        void TriggerLeiHengComboFinisherFx(Entry e, LeiHengLoadoutView lv, Unit unit, LeiHengCombo gc, bool localOwned, bool isComboParticipant, bool hidden)
        {
            if (localOwned || isComboParticipant) FollowCamera.Shake(18.5f, 0.45f);
            if (hidden || e?.Transform == null || unit == null || gc == null) return;

            Vector3 fPos = WorldScale.ToWorld(gc.LastFinisherPos);
            Vector3 fwd = FlatForward(e.Transform, gc.RushDirection);
            Quaternion casterRot = Quaternion.LookRotation(fwd, Vector3.up);

            // Towering vertical 3D guillotine crescent (Top -> Ground: roll=-88 deg) + secondary crossed horizontal 360° shock-crescent!
            SpawnLeiHengSlashArc(unit.Id, fPos + Vector3.up * 1.45f, casterRot, 3.85f, 205f, false, LeiHengAmmoKind.Savage, 0.44f, -88f, 10f, true, 2.25f);
            SpawnLeiHengSlashArc(unit.Id, fPos + Vector3.up * 0.95f, casterRot, 3.45f, 360f, true, LeiHengAmmoKind.Savage, 0.36f, 0f, 0f, true, 1.85f);
            if (gc.LastFinisherLethal)
                SpawnLeiHengSlashArc(unit.Id, fPos + Vector3.up * 1.35f, casterRot, 4.15f, 200f, false, LeiHengAmmoKind.Savage, 0.50f, -90f, 0f, true, 2.55f);

            // Massive crimson-magenta ground crater + upward propellant pillar + oracle glyphs + impact starburst!
            SpawnLeiHengGroundEruption(unit.Id, fPos, radiusMeters: 3.85f, ammo: LeiHengAmmoKind.Savage, heavy: true, outerWaveRadiusMeters: 5.4f);
            SpawnLeiHengGunBurst(unit.Id, fPos + Vector3.up * 0.40f, (Vector3.up + fwd * 0.05f).normalized, LeiHengAmmoKind.Savage, scale: 2.0f, heavy: true);
            SpawnLeiHengGlyphBurst(unit.Id, fPos, LeiHengAmmoKind.Savage, count: 6, radius: 2.2f);
            SpawnLeiHengImpactSparks(unit.Id, fPos + Vector3.up * 1.15f, fwd, LeiHengAmmoKind.Savage, scale: 2.2f, lanceFlash: true);
        }

        void FireLeiHengComboRushLaunch(Entry e, Unit unit, LeiHengCombo gc)
        {
            Vector3 pos = e.Transform.position;
            Vector3 fwd = FlatForward(e.Transform, gc?.RushDirection ?? default);
            SpawnLeiHengGunBurst(unit.Id, pos + Vector3.up * 0.95f - fwd * 0.25f, -fwd, LeiHengAmmoKind.Savage, scale: 1.55f, heavy: true);
            SpawnLeiHengDashLaunch(unit.Id, pos, fwd, LeiHengAmmoKind.Savage, scale: 1.45f);
        }

        void FireLeiHengComboPauseCue(Entry e, LeiHengLoadoutView lv, Unit unit, int passIndex, Vector3 pos, Vector3 fwd)
        {
            Transform bladeFollow = lv.WeaponBone != null ? lv.WeaponBone : e.Transform;
            Vector3 bladeLocal = lv.WeaponBone != null ? new Vector3(0f, 0.56f, 0f) : new Vector3(0f, 2.05f, 0.25f);
            Vector3 bladePos = bladeFollow.TransformPoint(bladeLocal);
            Vector3 breechPos = WeaponWorldPos(e, lv, new Vector3(0f, 0.28f, 0f), new Vector3(0f, 0.95f, -0.25f));

            switch (passIndex)
            {
                case 0: // Coin 1: 1H high overhead Mang raise
                    SpawnLeiHengChargeRing(unit.Id, bladeFollow, bladeLocal, bladePos, savage: false, radius: 1.05f, duration: 0.38f, contract: true);
                    SpawnLeiHengChargeRing(unit.Id, bladeFollow, bladeLocal, bladePos, savage: true, radius: 1.30f, duration: 0.30f, contract: false);
                    SpawnLeiHengFlashLight(unit.Id, bladePos, new Color(1.0f, 0.45f, 0.18f), 5.5f, 5.0f, 0.24f);
                    break;
                case 1: // Coin 2: thruster crouch pop
                    SpawnLeiHengGunBurst(unit.Id, breechPos, -fwd, LeiHengAmmoKind.Savage, scale: 0.85f, heavy: false);
                    break;
                case 2: // Coin 3: calm over-the-shoulder poise
                    SpawnLeiHengChargeRing(unit.Id, bladeFollow, bladeLocal, bladePos, savage: true, radius: 0.68f, duration: 0.30f, contract: false);
                    SpawnLeiHengComboEmbers(unit.Id, bladePos, Vector3.up * 2.2f - fwd * 0.8f, 4, 0.35f, 0.90f);
                    break;
                case 3: // Coin 4: 2H vertical skyward-blade crouch
                    SpawnLeiHengChargeRing(unit.Id, e.Transform, BodyCenterOffset, pos + BodyCenterOffset, savage: true, radius: 1.50f, duration: 0.40f, contract: true);
                    SpawnLeiHengInwardWind(unit.Id, pos, radius: 1.65f, scale: 0.90f, spokes: 4);
                    break;
                default: // Coin 5: shoulder coil propellant prime spark
                    SpawnLeiHengImpactSparks(unit.Id, breechPos, -fwd, LeiHengAmmoKind.Savage, scale: 0.72f, lanceFlash: false);
                    SpawnLeiHengFlashLight(unit.Id, breechPos, new Color(1.0f, 0.35f, 0.18f), 4.5f, 4.2f, 0.16f);
                    break;
            }
        }

        void SpawnLeiHengInwardWind(int clockUnitId, Vector3 center, float radius, float scale, int spokes)
        {
            float baseAng = Random.Range(0f, Mathf.PI * 2f);
            for (int i = 0; i < spokes; i++)
            {
                float a = baseAng + (i / (float)spokes) * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                SpawnLeiHengWindStreaks(clockUnitId, center + dir * radius, -dir, LeiHengAmmoKind.Savage, count: 1, scale: scale);
            }
        }

        void AddLeiHengComboSpark(int clockUnitId, Vector3 pos, Vector3 vel, float duration, float drag, float gravity,
            Vector3 startScale, Vector3 endScale, Color core, Color mid, Color edge, float intensity, Texture2D tex)
        {
            var sp = RentLeiHengElem(lhQuadMesh, lhSpriteAddMat);
            sp.Kind = LeiHengElemKind.Spark; sp.ClockUnitId = clockUnitId; sp.Duration = duration;
            sp.Position = pos; sp.Velocity = vel; sp.Drag = drag; sp.Gravity = gravity;
            sp.StartScale = startScale; sp.EndScale = endScale;
            sp.CoreColor = core; sp.MidColor = mid; sp.EdgeColor = edge;
            sp.BaseIntensity = intensity; sp.MainTex = tex;
        }

        void SpawnLeiHengComboEmbers(int clockUnitId, Vector3 origin, Vector3 baseVel, int count, float spread, float scale)
        {
            EnsureSharedLeiHengVfxAssets();
            GetLeiHengPalette(LeiHengAmmoKind.Savage, out var core, out var mid, out var edge, out _);
            var dotTex = LoadLeiHengTex("Fx_T_Shape_Dot_01_hw");
            for (int i = 0; i < count; i++)
                AddLeiHengComboSpark(clockUnitId, origin + Random.insideUnitSphere * spread,
                    baseVel * Random.Range(0.75f, 1.30f) + Random.insideUnitSphere * 1.8f, Random.Range(0.20f, 0.40f), 3.2f, 2.5f,
                    new Vector3(0.055f * scale, Random.Range(0.24f, 0.48f) * scale, 1f), new Vector3(0.015f, 0.04f, 1f), core, mid, edge, 1.75f, dotTex);
        }

        void SpawnLeiHengDiveStreaks(int clockUnitId, Vector3 origin, Vector3 diveDir, int count)
        {
            EnsureSharedLeiHengVfxAssets();
            GetLeiHengPalette(LeiHengAmmoKind.Savage, out var core, out var mid, out var edge, out _);
            var lineTex = LoadLeiHengTex("FX_T_Shape_Line1");
            for (int i = 0; i < count; i++)
                AddLeiHengComboSpark(clockUnitId, origin + Random.insideUnitSphere * 0.65f, diveDir * Random.Range(11.5f, 17.0f),
                    Random.Range(0.20f, 0.30f), 1.8f, 0f, new Vector3(0.22f, Random.Range(1.8f, 2.8f), 1f), new Vector3(0.05f, 3.4f, 1f),
                    core, mid, edge, 1.95f, lineTex);
        }

        void SpawnLeiHengCraterSmolder(int clockUnitId, Vector3 craterPos, float radius)
        {
            EnsureSharedLeiHengVfxAssets();
            GetLeiHengPalette(LeiHengAmmoKind.Savage, out var core, out var mid, out var edge, out var dark);
            var dotTex = LoadLeiHengTex("Fx_T_Shape_Dot_01_hw");
            for (int i = 0; i < 3; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f), r = radius * Random.Range(0.15f, 0.90f);
                AddLeiHengComboSpark(clockUnitId, craterPos + new Vector3(Mathf.Cos(a) * r, 0.14f, Mathf.Sin(a) * r),
                    new Vector3(Random.Range(-0.55f, 0.55f), Random.Range(1.8f, 3.6f), Random.Range(-0.55f, 0.55f)), Random.Range(0.45f, 0.78f),
                    1.4f, 0f, new Vector3(0.048f, Random.Range(0.20f, 0.38f), 1f), new Vector3(0.014f, 0.04f, 1f), core, mid, edge, 1.65f, dotTex);
            }

            float sa = Random.Range(0f, Mathf.PI * 2f), sr = radius * Random.Range(0.10f, 0.65f), sz = Random.Range(0.75f, 1.25f);
            var sm = RentLeiHengElem(lhQuadMesh, lhSmokeAlphaMat);
            sm.Kind = LeiHengElemKind.FireBillboard; sm.ClockUnitId = clockUnitId; sm.Billboard = true;
            sm.Duration = Random.Range(0.65f, 0.95f); sm.Drag = 1.8f;
            sm.Position = craterPos + new Vector3(Mathf.Cos(sa) * sr, 0.25f, Mathf.Sin(sa) * sr);
            sm.Velocity = new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(0.85f, 1.55f), Random.Range(-0.35f, 0.35f));
            sm.SpinEuler = new Vector3(0f, 0f, Random.Range(-45f, 45f));
            sm.StartScale = Vector3.one * (sz * 0.55f); sm.EndScale = Vector3.one * (sz * 1.45f);
            sm.CoreColor = new Color(0.45f, 0.06f, 0.14f, 0.72f); sm.MidColor = new Color(0.18f, 0.025f, 0.06f, 0.68f); sm.EdgeColor = dark;
            sm.BaseIntensity = 0.85f; sm.BaseAlpha = 0.52f;
            sm.MainTex = LoadLeiHengTex("Fx_T_Shape_Smoke_01_hw");
            sm.NoiseTex = LoadLeiHengTex("fx_t_noise_20_hw");
            sm.DissolveTex = LoadLeiHengTex("fx_t_noise_31_hw");
        }

        static Vector3 WeaponWorldPos(Entry e, LeiHengLoadoutView lv, Vector3 boneLocalOffset, Vector3 rootFallbackOffset) =>
            lv?.WeaponBone != null ? lv.WeaponBone.TransformPoint(boneLocalOffset) : e.Transform.TransformPoint(rootFallbackOffset);

        static Vector3 FlatForward(Transform tr, System.Numerics.Vector2 simFallback)
        {
            Vector3 f = tr != null ? tr.forward : Vector3.zero;
            f.y = 0f;
            if (f.sqrMagnitude > 1e-4f) return f.normalized;
            var fb = new Vector3(simFallback.X, 0f, simFallback.Y);
            return fb.sqrMagnitude > 1e-4f ? fb.normalized : Vector3.forward;
        }
    }
}
