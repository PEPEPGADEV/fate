using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed partial class LeiHengLoadoutView
        {
            static readonly Color ComboProtectedFill = new Color(0.48f, 0.05f, 0.14f, 0.06f);
            static readonly Color ComboProtectedRim = new Color(0.64f, 0.07f, 0.19f, 0.48f);

            public bool TryGetComboProtectedStyle(Unit unit, out Color fill, out Color rim, out float rimPower)
            {
                fill = ComboProtectedFill;
                rim = ComboProtectedRim;
                rimPower = 2.6f;
                return true;
            }
        }

        sealed class LeiHengComboFxState
        {
            public LeiHengComboStage LastStage = LeiHengComboStage.None;
            public int LastPassIndex = -1;
            public float WindupAccum;
            public float RushTrailAccum;
            public float ReIgniteAccum;
            public bool ReIgniteSecondPulse;
            public bool ReIgniteFinalPulse;
            public bool AerialApexFlared;
            public bool AerialDiveStarted;
            public float FinisherSmokeAccum;

            public void Reset(LeiHengComboStage stage = LeiHengComboStage.None, int passIndex = -1)
            {
                LastStage = stage;
                LastPassIndex = passIndex;
                WindupAccum = RushTrailAccum = ReIgniteAccum = FinisherSmokeAccum = 0f;
                ReIgniteSecondPulse = ReIgniteFinalPulse = AerialApexFlared = AerialDiveStarted = false;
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
            st.ReIgniteSecondPulse = gc.Stage == LeiHengComboStage.ReIgnite && p >= 0.45f;
            st.ReIgniteFinalPulse = gc.Stage == LeiHengComboStage.ReIgnite && p >= 0.84f;
            st.AerialApexFlared = gc.Stage == LeiHengComboStage.AerialBlitz && p >= 0.56f;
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
            SpawnLeiHengFlashLight(unit.Id, pos + Vector3.up * 1.15f, new Color(1.0f, 0.20f, 0.48f), 6.5f, 6.8f, 0.34f);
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
            Vector3 hitDir = GetLeiHengForward(e, unit);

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

            Vector3 fwd = GetLeiHengForward(e, unit, gc.RushDirection);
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
                        st.RushTrailAccum = 0f;
                        if (!hidden)
                        {
                            bool isCoin5 = gc.PassIndex >= 4;
                            bool isJetPass = gc.PassIndex == 1 || gc.PassIndex == 3 || isCoin5;
                            SpawnLeiHengDashLaunch(unit.Id, pos, fwd, LeiHengAmmoKind.Savage, scale: isCoin5 ? 1.75f : (isJetPass ? 1.30f : 1.00f));
                            Vector3 breechPos = GetLeiHengWeaponPos(e, lv, new Vector3(0f, 0.28f, 0f), new Vector3(0f, 0.95f, -0.25f));
                            SpawnLeiHengGunBurst(unit.Id, breechPos, -fwd, LeiHengAmmoKind.Savage, isCoin5 ? 1.85f : (isJetPass ? 1.22f : 0.88f), isCoin5 || gc.PassIndex == 1 || gc.PassIndex == 3);
                        }
                    }
                    if (gc.PassIndex >= 4 && !hidden && dt > 0f && p <= 0.42f && (st.RushTrailAccum += dt) >= 0.030f)
                    {
                        st.RushTrailAccum = 0f;
                        SpawnLeiHengWindStreaks(unit.Id, pos, -fwd, LeiHengAmmoKind.Savage, count: 3, scale: 1.55f);
                        SpawnLeiHengComboEmbers(unit.Id, pos + Vector3.up * 0.85f, -fwd * 7.5f + Vector3.up * 1.4f, 4, 0.65f, 1.45f);
                    }
                    break;

                case LeiHengComboStage.ReIgnite:
                    if (stageChanged) { st.ReIgniteAccum = 0f; st.ReIgniteSecondPulse = st.ReIgniteFinalPulse = false; }
                    if (p >= 0.45f && !st.ReIgniteSecondPulse)
                    {
                        st.ReIgniteSecondPulse = true;
                        if (!hidden)
                        {
                            SpawnLeiHengChargeRing(unit.Id, e.Transform, BodyCenterOffset, pos + BodyCenterOffset, savage: true, radius: 2.25f, duration: 0.36f, contract: true);
                            SpawnLeiHengInwardWind(unit.Id, pos, radius: 2.20f, scale: 1.15f, spokes: 5);
                            Vector3 breechPos = GetLeiHengWeaponPos(e, lv, new Vector3(0f, 0.28f, 0f), new Vector3(0f, 0.95f, -0.25f));
                            SpawnLeiHengGunBurst(unit.Id, breechPos, (-fwd + Vector3.up * 0.25f).normalized, LeiHengAmmoKind.Savage, 1.35f, false);
                        }
                    }
                    if (p >= 0.84f && !st.ReIgniteFinalPulse)
                    {
                        st.ReIgniteFinalPulse = true;
                        if (localOwned || isComboParticipant) FollowCamera.Shake(5.0f, 0.16f);
                        if (!hidden)
                        {
                            SpawnLeiHengChargeRing(unit.Id, e.Transform, BodyCenterOffset, pos + BodyCenterOffset, savage: true, radius: 2.55f, duration: 0.24f, contract: false);
                            SpawnLeiHengFlashLight(unit.Id, pos + BodyCenterOffset, new Color(1.0f, 0.18f, 0.48f), 11.5f, 9.0f, 0.22f);
                            Vector3 breechPos = GetLeiHengWeaponPos(e, lv, new Vector3(0f, 0.28f, 0f), new Vector3(0f, 0.95f, -0.25f));
                            SpawnLeiHengGunBurst(unit.Id, breechPos, (-fwd + Vector3.down * 0.20f).normalized, LeiHengAmmoKind.Savage, 1.75f, true);
                        }
                    }
                    if (!hidden && dt > 0f && (st.ReIgniteAccum += dt) >= 0.15f)
                    {
                        st.ReIgniteAccum = 0f;
                        SpawnLeiHengComboEmbers(unit.Id, pos + Vector3.up * 0.45f, Vector3.up * 3.8f, 3, 0.65f, 1.10f);
                    }
                    break;

                case LeiHengComboStage.AerialBlitz:
                    if (stageChanged)
                    {
                        st.RushTrailAccum = 0f;
                        st.AerialApexFlared = st.AerialDiveStarted = false;
                        if (!hidden)
                        {
                            SpawnLeiHengGunBurst(unit.Id, pos + Vector3.up * 0.65f, (-fwd * 0.78f + Vector3.down * 0.62f).normalized, LeiHengAmmoKind.Savage, 2.35f, true);
                            SpawnLeiHengChargeRing(unit.Id, null, Vector3.zero, pos + Vector3.up * 0.22f, savage: true, radius: 2.10f, duration: 0.30f, contract: false);
                            SpawnLeiHengGroundEruption(unit.Id, pos, 2.55f, LeiHengAmmoKind.Savage, heavy: false);
                        }
                    }
                    if (p >= 0.56f && !st.AerialApexFlared)
                    {
                        st.AerialApexFlared = true;
                        if (!hidden)
                        {
                            Transform apexFollow = lv.WeaponBone != null ? lv.WeaponBone : e.Transform;
                            Vector3 apexLocal = lv.WeaponBone != null ? new Vector3(0f, 0.72f, 0f) : new Vector3(0f, 2.35f, -0.15f);
                            Vector3 apexPos = apexFollow.TransformPoint(apexLocal);
                            SpawnLeiHengChargeRing(unit.Id, e.Transform, BodyCenterOffset, pos + BodyCenterOffset, savage: true, radius: 1.65f, duration: 0.26f);
                            SpawnLeiHengChargeRing(unit.Id, apexFollow, apexLocal, apexPos, savage: true, radius: 2.15f, duration: 0.28f);
                            SpawnLeiHengFlashLight(unit.Id, apexPos, new Color(1.0f, 0.22f, 0.50f), 10.5f, 9.5f, 0.24f);
                        }
                    }
                    if (p >= 0.62f && !st.AerialDiveStarted)
                    {
                        st.AerialDiveStarted = true;
                        if (!hidden)
                        {
                            Vector3 diveDir = WorldScale.ToWorld(gc.VictimAnchor) - pos;
                            diveDir = diveDir.sqrMagnitude > 1e-4f ? diveDir.normalized : (Vector3.down + fwd * 0.35f).normalized;
                            Vector3 bladeWhipPos = GetLeiHengWeaponPos(e, lv, new Vector3(0f, 0.65f, 0f), new Vector3(0f, 2.25f, 0.15f));
                            SpawnLeiHengGunBurst(unit.Id, bladeWhipPos, (Vector3.up * 0.85f - fwd * 0.52f).normalized, LeiHengAmmoKind.Savage, 1.95f, true);
                            SpawnLeiHengDiveStreaks(unit.Id, pos + Vector3.up * 0.85f, diveDir, count: 9);
                        }
                    }
                    if (!hidden && dt > 0f && (st.RushTrailAccum += dt) >= 0.026f)
                    {
                        st.RushTrailAccum = 0f;
                        SpawnLeiHengLeapPuff(unit.Id, pos + Vector3.up * 0.90f, fwd, LeiHengAmmoKind.Savage);
                        Vector3 vel = p < 0.62f ? Vector3.down * 4.6f - fwd * 5.4f : Vector3.up * 6.8f - fwd * 3.5f;
                        SpawnLeiHengComboEmbers(unit.Id, pos + Vector3.up * 0.70f, vel, 3, 0.52f, 1.25f);
                    }
                    break;

                case LeiHengComboStage.FinisherHold:
                    if (stageChanged) st.FinisherSmokeAccum = 0f;
                    if (!hidden && dt > 0f && p < 0.75f && gc.LastFinisherPos != default && (st.FinisherSmokeAccum += dt) >= 0.14f)
                    {
                        st.FinisherSmokeAccum = 0f;
                        SpawnLeiHengCraterSmolder(unit.Id, WorldScale.ToWorld(gc.LastFinisherPos), radius: 1.95f);
                    }
                    break;
            }

            st.LastStage = gc.Stage;
            st.LastPassIndex = gc.PassIndex;
        }

        void TriggerLeiHengComboPassFx(Entry e, LeiHengLoadoutView lv, Simulation drawnWorld, Unit unit, LeiHengCombo gc, int passIndex, bool localOwned, bool isComboParticipant, bool hidden)
        {
            if (gc == null) return;
            int cIdx = Mathf.Clamp(passIndex, 0, 4);
            if (localOwned || isComboParticipant)
                FollowCamera.Shake(cIdx >= 4 ? 13.5f : (8.0f + cIdx * 1.2f), cIdx >= 4 ? 0.28f : 0.22f);
            if (hidden || e?.Transform == null || unit == null) return;

            Vector3 casterPos = e.Transform.position;
            Vector3 victimGround = WorldScale.ToWorld(gc.VictimAnchor);
            Vector3 victimCenter = victimGround + Vector3.up * 1.15f;
            Vector3 axis = new Vector3(gc.RushDirection.X, 0f, gc.RushDirection.Y);
            axis = axis.sqrMagnitude < 1e-4f ? GetLeiHengForward(e, unit, gc.RushDirection) : axis.normalized;
            // Deterministic strike direction per coin so boundary frame flips never invert a slash backward!
            Vector3 fwd = (cIdx == 2 || cIdx == 4) ? -axis : axis;
            Quaternion casterRot = Quaternion.LookRotation(fwd, Vector3.up);

            switch (cIdx)
            {
                case 0:
                    SpawnLeiHengSlashArc(unit.Id, casterPos + fwd * 0.05f + Vector3.up * 1.32f, casterRot, 2.35f, 170f, true, LeiHengAmmoKind.Savage, 0.28f, 78f, 6f, true, 1.85f);
                    SpawnLeiHengGroundEruption(unit.Id, victimGround, 2.10f, LeiHengAmmoKind.Savage, heavy: false);
                    break;
                case 1:
                    SpawnLeiHengSlashArc(unit.Id, victimGround - fwd * 0.85f + Vector3.up * 1.00f, casterRot, 2.45f, 205f, true, LeiHengAmmoKind.Savage, 0.28f, 12f, 14f, true, 1.85f);
                    SpawnLeiHengWindStreaks(unit.Id, victimGround, fwd, LeiHengAmmoKind.Savage, count: 5, scale: 1.45f);
                    break;
                case 2:
                    SpawnLeiHengSlashArc(unit.Id, victimGround - fwd * 0.95f + Vector3.up * 1.48f, casterRot, 2.55f, 200f, true, LeiHengAmmoKind.Savage, 0.30f, 58f, 4f, true, 2.00f);
                    SpawnLeiHengGlyphBurst(unit.Id, victimGround, LeiHengAmmoKind.Savage, count: 5, radius: 1.80f);
                    SpawnLeiHengGroundEruption(unit.Id, victimGround, 2.40f, LeiHengAmmoKind.Savage, heavy: false);
                    break;
                case 3:
                    SpawnLeiHengSlashArc(unit.Id, victimGround - fwd * 0.95f + Vector3.up * 1.30f, casterRot, 2.50f, 200f, true, LeiHengAmmoKind.Savage, 0.30f, -46f, -12f, true, 1.95f);
                    SpawnLeiHengGunBurst(unit.Id, casterPos + Vector3.up * 0.85f - fwd * 0.30f, -fwd, LeiHengAmmoKind.Savage, scale: 1.35f, heavy: false);
                    break;
                default:
                    SpawnLeiHengSlashArc(unit.Id, victimGround - fwd * 0.95f + Vector3.up * 1.38f, casterRot, 2.85f, 210f, false, LeiHengAmmoKind.Savage, 0.34f, 24f, -6f, true, 2.35f);
                    SpawnLeiHengGunBurst(unit.Id, victimCenter, fwd, LeiHengAmmoKind.Savage, scale: 1.80f, heavy: true);
                    SpawnLeiHengChargeRing(unit.Id, null, Vector3.zero, victimCenter, savage: true, radius: 2.35f, duration: 0.32f, contract: false);
                    SpawnLeiHengGroundEruption(unit.Id, victimGround, 2.50f, LeiHengAmmoKind.Savage, heavy: true);
                    SpawnLeiHengGlyphBurst(unit.Id, victimGround, LeiHengAmmoKind.Savage, count: 6, radius: 2.15f);
                    break;
            }

            SpawnLeiHengImpactSparks(unit.Id, victimCenter, fwd, LeiHengAmmoKind.Savage, scale: 1.65f, lanceFlash: true);
            if (drawnWorld != null)
            {
                var units = drawnWorld.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u.Id == gc.VictimId || !u.IsAlive || !LeiHengCombo.HasComboHoldFrom(u, unit)) continue;
                    SpawnLeiHengImpactSparks(unit.Id, WorldScale.ToWorld(u.Position) + Vector3.up * 1.10f, fwd, LeiHengAmmoKind.Savage, scale: 1.35f, lanceFlash: true);
                }
            }
        }

        void TriggerLeiHengComboReIgniteFx(Entry e, LeiHengLoadoutView lv, Unit unit, LeiHengCombo gc, bool hidden)
        {
            if (lv != null)
            {
                var st = EnsureLeiHengComboFx(lv);
                st.ReIgniteAccum = 0f;
                st.ReIgniteSecondPulse = st.ReIgniteFinalPulse = false;
            }
            if (hidden || e?.Transform == null || unit == null) return;

            Vector3 pos = e.Transform.position;
            Vector3 fwd = GetLeiHengForward(e, unit, gc?.RushDirection ?? default);
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            Vector3 chamberPos = GetLeiHengWeaponPos(e, lv, new Vector3(0f, 0.30f, 0f), new Vector3(0.22f, 1.05f, 0.35f));

            SpawnLeiHengShellEject(unit.Id, chamberPos, (right * 0.85f - fwd * 0.45f).normalized, Vector3.up, count: 6, savage: true);
            SpawnLeiHengChargeRing(unit.Id, e.Transform, BodyCenterOffset, pos + BodyCenterOffset, savage: true, radius: 1.95f, duration: 0.42f, contract: true);
            SpawnLeiHengInwardWind(unit.Id, pos, radius: 2.00f, scale: 1.10f, spokes: 4);
            SpawnLeiHengFlashLight(unit.Id, pos + BodyCenterOffset, new Color(1.0f, 0.14f, 0.34f), 8.5f, 7.5f, 0.38f);
        }

        void TriggerLeiHengComboFinisherFx(Entry e, LeiHengLoadoutView lv, Unit unit, LeiHengCombo gc, System.Numerics.Vector2 finisherSimPos, bool lethal, bool localOwned, bool isComboParticipant, bool hidden)
        {
            if (localOwned || isComboParticipant) FollowCamera.Shake(21.0f, 0.45f);
            if (e?.Transform == null || unit == null || gc == null) return;
            if (hidden && (finisherSimPos == default || !IsPointVisible(finisherSimPos))) return;

            Vector3 fPos = finisherSimPos != default ? WorldScale.ToWorld(finisherSimPos) : e.Transform.position;
            Vector3 toTarget = fPos - e.Transform.position;
            toTarget.y = 0f;
            Vector3 fwd = toTarget.sqrMagnitude > 1e-4f ? toTarget.normalized : GetLeiHengForward(e, unit, gc.RushDirection);
            Quaternion casterRot = Quaternion.LookRotation(fwd, Vector3.up);

            Vector3 cleaveOrigin = e.Transform.position - fwd * 0.15f + Vector3.up * 1.50f;
            SpawnLeiHengSlashArc(unit.Id, cleaveOrigin, casterRot, 2.75f, 195f, false, LeiHengAmmoKind.Savage, 0.36f, -88f, 4f, true, 2.55f);
            if (lethal)
                SpawnLeiHengSlashArc(unit.Id, cleaveOrigin + fwd * 0.08f, casterRot, 2.95f, 195f, false, LeiHengAmmoKind.Savage, 0.42f, -89f, 2f, true, 2.80f);

            SpawnLeiHengGroundEruption(unit.Id, fPos, radiusMeters: 2.95f, ammo: LeiHengAmmoKind.Savage, heavy: true, outerWaveRadiusMeters: 3.10f);
            SpawnLeiHengGunBurst(unit.Id, fPos + Vector3.up * 0.40f, (Vector3.up + fwd * 0.05f).normalized, LeiHengAmmoKind.Savage, scale: 2.35f, heavy: true);
            SpawnLeiHengGlyphBurst(unit.Id, fPos, LeiHengAmmoKind.Savage, count: 7, radius: 2.40f);
            SpawnLeiHengImpactSparks(unit.Id, fPos + Vector3.up * 1.15f, fwd, LeiHengAmmoKind.Savage, scale: 2.45f, lanceFlash: true);

            var groundPos = new Vector3(fPos.x, WorldScale.GroundY(fPos.x, fPos.z), fPos.z);
            SpawnTimedAoeRingFlash(
                unit.Id,
                groundPos,
                gc.FinisherAoeRadius,
                duration: 0.38f,
                baseTint: new Color(0.96f, 0.06f, 0.30f, 0.86f),
                glowTint: new Color(3.40f, 0.26f, 0.76f, 0.96f),
                dashed: false,
                endScale: 1.07f);
        }

        void PushLeiHengComboGroundIndicator(Simulation drawnWorld, Unit unit, LeiHengCombo gc, bool hidden, Unit viewer)
        {
            if (unit == null || !unit.IsAlive || gc == null) return;
            if (gc.Stage < LeiHengComboStage.FlurryPass || gc.Stage > LeiHengComboStage.AerialBlitz) return;
            bool sameTeam = viewer == null || unit.Team == viewer.Team;
            if (!sameTeam && hidden && !IsPointVisible(gc.VictimAnchor)) return;

            var anchorPos = WorldScale.ToWorld(gc.VictimAnchor);
            float p = gc.StageProgress;
            float yaw = Time.time * 30f;

            switch (gc.Stage)
            {
                case LeiHengComboStage.FlurryPause:
                case LeiHengComboStage.FlurryPass:
                {
                    if (!gc.TryGetActivePassLine(drawnWorld, unit, out var segA, out var segB)) break;
                    bool isPass = gc.Stage == LeiHengComboStage.FlurryPass;
                    float beatBoost = isPass && p < 0.38f ? Mathf.Sin((p / 0.38f) * Mathf.PI) : 0f;
                    float widthSim = gc.ComboLineHalfWidth * 2f;
                    var startG = WorldScale.ToWorld(segA);
                    var endG = WorldScale.ToWorld(segB);
                    PushGroundCorridorDecal(
                        startG, endG, widthSim,
                        new Color(0.96f, 0.06f, 0.30f, isPass ? (0.66f + 0.18f * beatBoost) : 0.44f),
                        new Color(
                            isPass ? (3.15f + 0.45f * beatBoost) : 2.65f,
                            isPass ? (0.24f + 0.14f * beatBoost) : 0.20f,
                            isPass ? (0.72f + 0.14f * beatBoost) : 0.62f,
                            isPass ? (0.88f + 0.10f * beatBoost) : 0.72f),
                        dashed: false);
                    break;
                }
                case LeiHengComboStage.ReIgnite:
                {
                    PushAoeZoneDecal(
                        anchorPos,
                        gc.FinisherAoeRadius,
                        new Color(0.96f, 0.08f, 0.30f, Mathf.Lerp(0.46f, 0.80f, p)),
                        new Color(3.10f, 0.26f, 0.66f, Mathf.Lerp(0.60f, 0.94f, p)),
                        -yaw * 0.7f,
                        dashed: true);
                    break;
                }
                case LeiHengComboStage.AerialBlitz:
                {
                    PushAoeZoneDecal(
                        anchorPos,
                        gc.FinisherAoeRadius,
                        new Color(0.96f, 0.05f, 0.28f, Mathf.Lerp(0.72f, 0.88f, p)),
                        new Color(3.30f, 0.24f, 0.76f, Mathf.Lerp(0.88f, 0.98f, p)),
                        yaw * 1.4f,
                        dashed: false);
                    PushAoeFillPulseDecal(
                        anchorPos,
                        gc.FinisherAoeRadius,
                        p,
                        new Color(3.35f, 0.38f, 0.52f, Mathf.Lerp(0.62f, 0.86f, p)),
                        -yaw);
                    break;
                }
            }
        }

        void FireLeiHengComboRushLaunch(Entry e, Unit unit, LeiHengCombo gc)
        {
            Vector3 pos = e.Transform.position;
            Vector3 fwd = GetLeiHengForward(e, unit, gc?.RushDirection ?? default);
            SpawnLeiHengGunBurst(unit.Id, pos + Vector3.up * 0.95f - fwd * 0.25f, -fwd, LeiHengAmmoKind.Savage, scale: 1.55f, heavy: true);
            SpawnLeiHengDashLaunch(unit.Id, pos, fwd, LeiHengAmmoKind.Savage, scale: 1.45f);
        }

        void FireLeiHengComboPauseCue(Entry e, LeiHengLoadoutView lv, Unit unit, int passIndex, Vector3 pos, Vector3 fwd)
        {
            Transform bladeFollow = lv.WeaponBone != null ? lv.WeaponBone : e.Transform;
            Vector3 bladeLocal = lv.WeaponBone != null ? new Vector3(0f, 0.56f, 0f) : new Vector3(0f, 2.05f, 0.25f);
            Vector3 bladePos = bladeFollow.TransformPoint(bladeLocal);
            Vector3 breechPos = GetLeiHengWeaponPos(e, lv, new Vector3(0f, 0.28f, 0f), new Vector3(0f, 0.95f, -0.25f));

            switch (passIndex)
            {
                case 0:
                    SpawnLeiHengChargeRing(unit.Id, bladeFollow, bladeLocal, bladePos, savage: false, radius: 1.05f, duration: 0.38f, contract: true);
                    SpawnLeiHengChargeRing(unit.Id, bladeFollow, bladeLocal, bladePos, savage: true, radius: 1.30f, duration: 0.30f, contract: false);
                    SpawnLeiHengFlashLight(unit.Id, bladePos, new Color(1.0f, 0.45f, 0.18f), 5.5f, 5.0f, 0.24f);
                    break;
                case 1:
                    SpawnLeiHengGunBurst(unit.Id, breechPos, -fwd, LeiHengAmmoKind.Savage, scale: 0.85f, heavy: false);
                    break;
                case 2:
                    SpawnLeiHengChargeRing(unit.Id, bladeFollow, bladeLocal, bladePos, savage: true, radius: 0.68f, duration: 0.30f, contract: false);
                    SpawnLeiHengComboEmbers(unit.Id, bladePos, Vector3.up * 2.2f - fwd * 0.8f, 4, 0.35f, 0.90f);
                    break;
                case 3:
                    SpawnLeiHengChargeRing(unit.Id, e.Transform, BodyCenterOffset, pos + BodyCenterOffset, savage: true, radius: 1.50f, duration: 0.40f, contract: true);
                    SpawnLeiHengInwardWind(unit.Id, pos, radius: 1.65f, scale: 0.90f, spokes: 4);
                    break;
                default:
                    SpawnLeiHengChargeRing(unit.Id, e.Transform, BodyCenterOffset, pos + BodyCenterOffset, savage: true, radius: 1.75f, duration: 0.28f, contract: true);
                    SpawnLeiHengInwardWind(unit.Id, pos, radius: 1.95f, scale: 1.10f, spokes: 4);
                    SpawnLeiHengImpactSparks(unit.Id, breechPos, -fwd, LeiHengAmmoKind.Savage, scale: 1.10f, lanceFlash: false);
                    SpawnLeiHengFlashLight(unit.Id, breechPos, new Color(1.0f, 0.20f, 0.48f), 6.2f, 5.2f, 0.22f);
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

        void HandleLeiHengComboCue(Entry e, LeiHengLoadoutView lv, Unit u, LeiHengCombo gc, in SimEvent ev, bool own, bool hidden)
        {
            int sec = ev.SecondaryId;
            if (sec >= 0)
            {
                if ((uint)sec < (uint)entries.Count && entries[sec] != null && !entries[sec].HiddenByFog && !IsUnitBisected(sec))
                {
                    var victimUnit = ResolveDrawnUnit(sec);
                    if (victimUnit != null)
                    {
                        Vector3 cutDir = e?.Transform != null && entries[sec].Transform != null
                            ? (entries[sec].Transform.position - e.Transform.position)
                            : (e?.Transform != null ? e.Transform.forward : Vector3.forward);
                        cutDir.y = 0f;
                        if (cutDir.sqrMagnitude < 1e-4f) cutDir = e?.Transform != null ? e.Transform.forward : Vector3.forward;
                        TriggerVerticalBisection(entries[sec], victimUnit, cutDir);
                    }
                }
                return;
            }
            bool isParticipant = IsLeiHengComboLocalParticipant(u, gc);
            if (sec <= LeiHengCombo.CuePassBase)
            {
                int passIndex = LeiHengCombo.CuePassBase - sec;
                var drawnWorld = e.WasUsingPredicted ? boundClient?.World : boundClient?.Remote.World;
                TriggerLeiHengComboPassFx(e, lv, drawnWorld, u, gc, passIndex, own, isParticipant, hidden);
                PlayLeiHengComboPassAudio(e, lv, u, passIndex, isParticipant, hidden);
            }
            else if (sec == LeiHengCombo.CueReIgnite)
            {
                TriggerLeiHengComboReIgniteFx(e, lv, u, gc, hidden);
                PlayLeiHengComboReIgniteAudio(e, lv, u, isParticipant, hidden);
            }
            else if (sec == LeiHengCombo.CueFinisherNonLethal || sec == LeiHengCombo.CueFinisherLethal)
            {
                bool lethal = sec == LeiHengCombo.CueFinisherLethal;
                var finisherSimPos = ev.Position != default ? ev.Position : gc.LastFinisherPos;
                TriggerLeiHengComboFinisherFx(e, lv, u, gc, finisherSimPos, lethal, own, isParticipant, hidden);
                PlayLeiHengComboFinisherAudio(e, lv, u, finisherSimPos, isParticipant, hidden);
                int vid = gc.LastFinisherVictimId;
                if (lethal && (uint)vid < (uint)entries.Count && !IsUnitBisected(vid))
                {
                    var victimUnit = ResolveDrawnUnit(vid);
                    if (victimUnit != null && IsUnitDeadForDecapitation(victimUnit) && entries[vid] != null && !entries[vid].HiddenByFog)
                        TriggerVerticalBisection(entries[vid], victimUnit, e.Transform.forward);
                }
            }
        }

        void QueueLeiHengComboCamera(Entry casterEntry, LeiHengLoadoutView lv, LeiHengCombo gc, Simulation drawnWorld)
        {
            var victimPos = WorldScale.ToWorld(gc.VictimAnchor);
            var casterPos = casterEntry?.Transform != null ? casterEntry.Transform.position : victimPos;
            var lineDir = new Vector3(gc.RushDirection.X, 0f, gc.RushDirection.Y);
            lineDir = lineDir.sqrMagnitude < 1e-4f ? Vector3.right : lineDir.normalized;
            var rightSide = new Vector3(-lineDir.z, 0f, lineDir.x);

            if (lv.ComboCamSide == 0)
            {
                var cam = Camera.main;
                Vector3 camVec = cam != null ? (cam.transform.position - victimPos) : new Vector3(0f, 0f, -1f);
                camVec.y = 0f;
                int preferred = Vector3.Dot(rightSide, camVec) >= 0f ? 1 : -1;
                if (drawnWorld?.Nav != null && drawnWorld.Nav.IsLoaded)
                {
                    float prefClear = MeasureNavClearance(drawnWorld.Nav, gc.VictimAnchor, rightSide * preferred, 980f);
                    float altClear = MeasureNavClearance(drawnWorld.Nav, gc.VictimAnchor, rightSide * -preferred, 980f);
                    lv.ComboCamSide = (altClear > prefClear + 220f && prefClear < 650f) ? -preferred : preferred;
                }
                else lv.ComboCamSide = preferred;
            }

            Vector3 sideDir = rightSide * lv.ComboCamSide;
            float maxClearMeters = 12.2f;
            if (drawnWorld?.Nav != null && drawnWorld.Nav.IsLoaded)
                maxClearMeters = Mathf.Clamp(MeasureNavClearance(drawnWorld.Nav, gc.VictimAnchor, sideDir, 1220f) * WorldScale.MetersPerUnit - 0.6f, 4.8f, 12.2f);

            float sideDist, height, alongOffset = 0f, casterWeight, lookHeight, smoothRate;
            float p = gc.StageProgress;
            switch (gc.Stage)
            {
                case LeiHengComboStage.FlurryPause:
                    casterWeight = gc.PassIndex == 0 ? 0.45f : (gc.PassIndex == 2 || gc.PassIndex == 3 ? 0.65f : 0.35f);
                    sideDist = Mathf.Min(gc.PassIndex == 2 || gc.PassIndex == 3 ? 7.6f : 8.6f, maxClearMeters);
                    height = gc.PassIndex == 3 ? 1.55f : 1.85f;
                    lookHeight = gc.PassIndex == 3 ? 0.96f : 1.22f;
                    smoothRate = 11f;
                    break;
                case LeiHengComboStage.FlurryPass:
                    casterWeight = gc.PassIndex == 0 ? 0.38f : 0.24f;
                    sideDist = Mathf.Min(gc.PassIndex == 0 ? 8.8f : 11.4f, maxClearMeters);
                    height = 2.15f;
                    lookHeight = 1.20f;
                    smoothRate = 13f;
                    break;
                case LeiHengComboStage.ReIgnite:
                {
                    float zoom = Mathf.SmoothStep(0f, 1f, p);
                    casterWeight = Mathf.Lerp(0.75f, 0.96f, zoom);
                    sideDist = Mathf.Min(Mathf.Lerp(6.4f, 3.8f, zoom), maxClearMeters);
                    height = Mathf.Lerp(1.42f, 1.08f, zoom);
                    var toVictim = victimPos - casterPos;
                    toVictim.y = 0f;
                    alongOffset = (Vector3.Dot(toVictim, lineDir) >= 0f ? 1f : -1f) * 1.15f;
                    lookHeight = 0.88f;
                    smoothRate = 10f;
                    break;
                }
                case LeiHengComboStage.AerialBlitz:
                {
                    float arcLift = p < 0.62f ? Mathf.Sin((p / 0.62f) * Mathf.PI * 0.5f) : Mathf.Cos(((p - 0.62f) / 0.38f) * Mathf.PI * 0.5f);
                    casterWeight = Mathf.Lerp(0.62f, 0.38f, p);
                    sideDist = Mathf.Min(Mathf.Lerp(8.4f, 9.6f, arcLift), maxClearMeters);
                    height = Mathf.Lerp(1.50f, 2.20f, arcLift);
                    lookHeight = 1.30f + 1.45f * arcLift;
                    smoothRate = 18f;
                    break;
                }
                default:
                    casterWeight = 0.44f;
                    sideDist = Mathf.Min(7.6f, maxClearMeters);
                    height = 1.56f;
                    lookHeight = 1.06f;
                    smoothRate = 10f;
                    break;
            }

            Vector3 flatAnchor = Vector3.Lerp(victimPos, new Vector3(casterPos.x, victimPos.y, casterPos.z), casterWeight);
            Vector3 desiredXZ = flatAnchor + sideDir * sideDist + lineDir * alongOffset;
            float baseY = Mathf.Max(flatAnchor.y, WorldScale.GroundY(desiredXZ.x, desiredXZ.z));
            QueueSideComboCamera(
                new Vector3(desiredXZ.x, baseY + height, desiredXZ.z),
                new Vector3(flatAnchor.x, flatAnchor.y + lookHeight, flatAnchor.z),
                smoothRate);
        }
    }
}
