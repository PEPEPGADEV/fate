using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        static readonly Color MetalBatRibbonColor = new Color(0.84f, 0.90f, 0.98f, 1f);
        static readonly Color MetalBatRibbonCrimsonColor = new Color(1.52f, 0.14f, 0.16f, 1f);
        static readonly Color MetalBatRibbonDemonColor = new Color(1.68f, 0.09f, 0.12f, 1f);
        static readonly Color MetalBatAfterimageTint = new Color(0.80f, 0.87f, 0.96f, 1f);
        static readonly Color MetalBatAfterimageGlow = new Color(1.45f, 1.72f, 2.10f, 1f);
        static readonly Color MetalBatAfterimageCrimsonTint = new Color(0.95f, 0.20f, 0.22f, 1f);
        static readonly Color MetalBatAfterimageCrimsonGlow = new Color(2.35f, 0.22f, 0.26f, 1f);
        static readonly Color MetalBatUnbrokenShadowTint = new Color(0.06f, 0.04f, 0.06f, 1f);
        static readonly Color MetalBatUnbrokenShadowGlow = new Color(2.15f, 0.14f, 0.18f, 1f);
        static readonly Color MetalBatSlowArcIdle = new Color(0.76f, 0.88f, 1.00f, 0.16f);
        static readonly Color MetalBatSlowArcIdleCrimson = new Color(0.98f, 0.24f, 0.26f, 0.22f);
        static readonly Color MetalBatSlowArcActive = new Color(0.88f, 0.95f, 1.00f, 0.42f);
        static readonly Color MetalBatSlowArcActiveCrimson = new Color(1.00f, 0.26f, 0.28f, 0.50f);
        static readonly Color MetalBatTossRingBase = new Color(0.82f, 0.91f, 1.00f, 0.55f);
        static readonly Color MetalBatTossRingGlow = new Color(0.90f, 0.96f, 1.00f, 0.65f);
        static readonly Color MetalBatFinisherRingBase = new Color(0.84f, 0.92f, 1.00f, 0.68f);
        static readonly Color MetalBatFinisherRingGlow = new Color(0.94f, 0.98f, 1.00f, 0.82f);
        static readonly Color MetalBatCrimsonRingBase = new Color(0.92f, 0.12f, 0.14f, 0.72f);
        static readonly Color MetalBatCrimsonRingGlow = new Color(1.00f, 0.24f, 0.22f, 0.88f);
        static readonly Color MetalBatBloodRingBase = new Color(0.76f, 0.05f, 0.08f, 0.85f);
        static readonly Color MetalBatBloodRingGlow = new Color(1.00f, 0.12f, 0.16f, 0.95f);
        static readonly Color MetalBatCounterStanceDecal = new Color(0.95f, 0.34f, 0.38f, 0.62f);
        static readonly Color MetalBatUnbrokenChargeDecal = new Color(0.98f, 0.22f, 0.28f, 0.72f);

        static Texture2D metalBatSlowConeTex;
        static Texture2D metalBatSlowRing360Tex;

        static void DisposeSharedMetalBatAssets()
        {
            DestroyRuntimeObj(ref metalBatSlowConeTex);
            DestroyRuntimeObj(ref metalBatSlowRing360Tex);
            DisposeSharedMetalBatDemonAuraAssets();
        }

        /// <summary>Continuous Fighting Spirit heat in [0..1] across 0..100 Spirit and up to 1.35 at 150 Spirit or Undying.</summary>
        internal static float MetalBatSpiritHeat(Unit u)
        {
            if (u == null || u.ArePassivesDisabled) return 0f;
            if (MetalBatUndyingModifier.Of(u) != null) return 1.35f;
            var d = MetalBatD.Of(u);
            if (d == null || d.Spirit <= 0.01f) return 0f;
            if (d.Spirit <= 100f)
                return Mathf.Pow(Mathf.Clamp01(d.Spirit / 100f), 0.84f);
            return 1f + Mathf.Clamp01((d.Spirit - 100f) / 50f) * 0.35f;
        }

        /// <summary>Progressive silver-chrome → scorching blood-crimson tint driven by Fighting Spirit (HDR red keeps daytime readability).</summary>
        internal static Color MetalBatEffectTintFor(Unit u, bool preserveRock = false)
        {
            if (u == null || (u.Loadout != Loadouts.MetalBat && MetalBatD.Of(u) == null)) return Color.white;
            float heat = MetalBatSpiritHeat(u);
            if (heat <= 0.001f) return Color.white;
            float t01 = Mathf.Clamp01(heat);
            float over = Mathf.Clamp01((heat - 1f) / 0.35f);
            if (preserveRock)
            {
                float r = Mathf.Lerp(1.00f, 1.38f, t01) + over * 0.18f;
                float g = Mathf.Lerp(1.00f, 0.40f, t01) * (1f - over * 0.22f);
                float b = Mathf.Lerp(1.00f, 0.38f, t01) * (1f - over * 0.22f);
                return new Color(r, g, b, 1f);
            }
            float rr = Mathf.Lerp(1.00f, 1.50f, t01) + over * 0.24f;
            float gg = Mathf.Lerp(1.00f, 0.16f, Mathf.Pow(t01, 0.80f)) * (1f - over * 0.36f);
            float bb = Mathf.Lerp(1.00f, 0.17f, Mathf.Pow(t01, 0.78f)) * (1f - over * 0.36f);
            return new Color(rr, gg, bb, 1f);
        }

        static Color MetalBatRibbonColorFor(Unit u, bool undyingOn, bool unbrokenCharging, bool comboActive)
        {
            if (undyingOn || unbrokenCharging) return MetalBatRibbonDemonColor;
            float heat = MetalBatSpiritHeat(u);
            if (comboActive) heat = Mathf.Max(heat, 0.85f);
            float t01 = Mathf.Clamp01(heat);
            float over = Mathf.Clamp01((heat - 1f) / 0.35f);
            var col = Color.Lerp(MetalBatRibbonColor, MetalBatRibbonCrimsonColor, t01);
            if (over > 0.001f) col = Color.Lerp(col, MetalBatRibbonDemonColor, over);
            return col;
        }

        static void MetalBatAfterimageColorsFor(Unit u, bool darkUnbroken, bool demonMode, out Color tint, out Color glow)
        {
            if (darkUnbroken || demonMode)
            {
                tint = MetalBatUnbrokenShadowTint;
                glow = MetalBatUnbrokenShadowGlow;
                return;
            }
            float t01 = Mathf.Clamp01(MetalBatSpiritHeat(u));
            tint = Color.Lerp(MetalBatAfterimageTint, MetalBatAfterimageCrimsonTint, t01);
            glow = Color.Lerp(MetalBatAfterimageGlow, MetalBatAfterimageCrimsonGlow, t01);
        }

        static void MetalBatRingColorsFor(Unit u, Color silverBase, Color silverGlow, out Color outBase, out Color outGlow)
        {
            float t01 = Mathf.Clamp01(MetalBatSpiritHeat(u));
            outBase = Color.Lerp(silverBase, MetalBatCrimsonRingBase, t01);
            outGlow = Color.Lerp(silverGlow, MetalBatCrimsonRingGlow, t01);
        }

        static Texture2D GetMetalBatSlowConeTexture()
        {
            if (metalBatSlowConeTex != null) return metalBatSlowConeTex;
            const int size = 256;
            const float halfConeRad = 80f * Mathf.Deg2Rad; // 160° frontal arc
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f; // +v = forward (+Z)
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 0.99f || r < 0.18f) { px[y * size + x] = Color.clear; continue; }

                float ang = Mathf.Abs(Mathf.Atan2(u, v));
                float angMask = 1f - SmoothRange(halfConeRad - 0.08f, halfConeRad + 0.04f, ang);
                if (angMask <= 0.001f) { px[y * size + x] = Color.clear; continue; }

                float outerRim = 1f - SmoothRange(0.014f, 0.036f, Mathf.Abs(r - 0.92f));
                float outerHalo = Mathf.Exp(-Mathf.Pow((r - 0.92f) / 0.065f, 2f)) * 0.45f;
                float sideEdge = (1f - SmoothRange(0.01f, 0.06f, Mathf.Abs(ang - halfConeRad))) * SmoothRange(0.24f, 0.34f, r) * (1f - SmoothRange(0.92f, 0.96f, r)) * 0.65f;
                float wash = SmoothRange(0.26f, 0.90f, r) * (1f - SmoothRange(0.91f, 0.95f, r)) * 0.16f;
                float alpha = Mathf.Clamp01(Mathf.Max(Mathf.Max(outerRim, outerHalo), Mathf.Max(sideEdge, wash)) * angMask);
                px[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
            metalBatSlowConeTex = CreateDecalTexture("MetalBatSlowCone", size, px);
            return metalBatSlowConeTex;
        }

        static Texture2D GetMetalBatSlowRing360Texture()
        {
            if (metalBatSlowRing360Tex != null) return metalBatSlowRing360Tex;
            const int size = 256;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 0.99f || r < 0.18f) { px[y * size + x] = Color.clear; continue; }

                float outerRim = 1f - SmoothRange(0.014f, 0.036f, Mathf.Abs(r - 0.92f));
                float outerHalo = Mathf.Exp(-Mathf.Pow((r - 0.92f) / 0.065f, 2f)) * 0.44f;
                float wash = SmoothRange(0.28f, 0.90f, r) * (1f - SmoothRange(0.91f, 0.95f, r)) * 0.13f;
                float alpha = Mathf.Clamp01(Mathf.Max(Mathf.Max(outerRim, outerHalo), wash));
                px[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
            metalBatSlowRing360Tex = CreateDecalTexture("MetalBatSlowRing360", size, px);
            return metalBatSlowRing360Tex;
        }

        sealed partial class MetalBatLoadoutView : IUnitLoadoutView
        {
            public Transform BatBaseBone;
            public Transform BatMidBone;
            public Transform BatTipBone;
            public Transform HeadBone;
            public bool BatBonesSearched;
            public VfxPlayer.BladeRibbon BatRibbon;
            public VfxPlayer.Effect SpinLoopFx;
            public VfxPlayer.Effect SpiritAuraFx;
            public MetalBatDemonAuraRig DemonAuraRig;
            public MetalBatAudioState Audio;
            public MetalBatComboFxState ComboFx;
            public float AfterimageAccum;
            public float UnbrokenRumbleAccum;
            public float PrevAttackCooldown;
            public long SeenAttackLandTick = -1;
            public bool QExpectsObject;
            public bool QClipLatched;

            public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
            {
                AfterimageAccum = 0f;
                UnbrokenRumbleAccum = 0f;
                PrevAttackCooldown = unit?.WardAttackCooldown ?? 0f;
                SeenAttackLandTick = unit?.LastAttackTick ?? -1;
                QClipLatched = false;
                if (resetActive)
                {
                    StopAndClearFx(ref SpinLoopFx, destroy: true);
                    StopAndClearFx(ref SpiritAuraFx, destroy: true);
                    HideMetalBatDemonAuraRig(DemonAuraRig);
                    BatRibbon?.Clear();
                }
                MarkMetalBatComboFxSeen(this, resetActive);
                MarkMetalBatAudioSeen(this, unit, e, resetActive);
            }

            public void OnPauseChanged(UnitViews owner, Entry e, bool paused) => PauseMetalBatAudio(this, paused);

            public void OnLateUpdate(UnitViews owner, Entry e, int entryIndex) =>
                owner.StepMetalBatDemonAura(e, entryIndex, e.CurrentUnit, this);

            public string ResolveIdleClip(Simulation world, Unit unit, Animation anim) => "stand";

            public string ResolveWalkClip(Simulation world, Unit unit, Animation anim, out float speedMult)
            {
                float ms = unit != null ? unit.CurrentMoveSpeed : 315f;
                float spiritAnim = MetalBatD.CastSpeedMultiplierFor(unit);
                speedMult = Mathf.Clamp((ms / 315f) * Mathf.Lerp(1f, spiritAnim, 0.4f), 0.84f, 1.72f);
                return "walk";
            }

            public bool SnapsTurn(Unit unit) =>
                (unit.Dash is DashState dash && dash.AbilityIndex >= 0 && dash.AbilityIndex < unit.Abilities.Count
                    && unit.Abilities[dash.AbilityIndex] is MetalBatE)
                || unit.Casting is MetalBatQ or MetalBatW or MetalBatE or MetalBatR or MetalBatDHeavyBall or MetalBatTUnbroken or MetalBatTCatch or MetalBatCombo
                || MetalBatF.Of(unit)?.IsSpinning == true
                || MetalBatTUnbroken.Of(unit)?.Active == true;

            public void OnCastStart(UnitViews o, Entry e, Unit u, int idx, bool hidden)
            {
                o.OnMetalBatAudioCastStart(e, this, u, idx, hidden);
                if (hidden || idx < 0 || idx >= u.Abilities.Count) return;
                var ab = u.Abilities[idx];
                if (ab is MetalBatCombo)
                {
                    var fx = o.SpawnTimed(AbilityVisual.MetalBatGatherMdx, u, u.Id, e.Transform, 1.05f,
                        e.Transform.position, e.Transform.rotation);
                    if (fx != null)
                    {
                        fx.SetUniformScale(1.45f);
                        fx.SetTint(MetalBatEffectTintFor(u));
                    }
                }
            }

            public void OnCastExecute(UnitViews o, Entry e, Unit u, int idx, bool hidden) =>
                o.OnMetalBatAudioCastExecute(e, this, u, idx, hidden);

            public void OnBlink(UnitViews o, Entry e, Unit u, System.Numerics.Vector2 fromSim, bool fromVisible, bool hidden)
            {
                o.OnMetalBatAudioBlink(e, this, u, fromSim, fromVisible, hidden);
                if (!fromVisible && hidden) return;
                bool isUnbroken = MetalBatTUnbroken.Of(u)?.Stage == MetalBatUnbrokenStage.Windup
                    || (u.LastExecuteAbility >= 0 && u.LastExecuteAbility < u.Abilities.Count
                        && u.Abilities[u.LastExecuteAbility] is MetalBatTUnbroken);
                bool demonMode = EvaluateMetalBatDemonAura(u, out float demonInt, out _) && demonInt >= 0.45f;
                MetalBatAfterimageColorsFor(u, isUnbroken, demonMode, out var blinkTint, out var blinkGlow);
                var fromWorld = WorldScale.ToWorld(fromSim);
                var rot = MetalBatFacingRot(e, u);
                if (fromVisible)
                {
                    o.SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, fromWorld + Vector3.up * 0.90f, rot, isUnbroken ? 1.15f : 0.90f);
                    var prefab = e.ModelPrefab != null ? e.ModelPrefab : o.ResolveHeroPrefab(Loadouts.MetalBat);
                    string clip = !string.IsNullOrEmpty(e.Clip) ? e.Clip : "stand";
                    float clipTime = e.Animation != null && e.Animation[clip] is AnimationState st && st.length > 0f
                        ? Mathf.Repeat(st.time, st.length) : 0f;
                    o.SpawnAfterimage(prefab, fromWorld, rot, clip, clipTime, u.Id, u.TimeScale,
                        animRate: 0f, freezeDuration: isUnbroken ? 0.16f : 0.08f, startAlpha: isUnbroken ? 0.88f : 0.65f,
                        fadeDuration: isUnbroken ? 0.45f : 0.28f,
                        tint: blinkTint, glow: blinkGlow);
                }
                if (!hidden && e.Transform != null)
                {
                    o.SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, e.Transform.position + Vector3.up * 0.90f, rot, isUnbroken ? 1.25f : 0.95f);
                    // Menacing dark silhouette behind the enemy for Red 1 «НЕ УПАЛ» (Garou fight vibe!).
                    if (isUnbroken)
                    {
                        var prefab = e.ModelPrefab != null ? e.ModelPrefab : o.ResolveHeroPrefab(Loadouts.MetalBat);
                        o.SpawnAfterimage(prefab, e.Transform.position - (rot * Vector3.forward) * 0.35f, rot, "attack_slam", 0.14f,
                            u.Id, u.TimeScale, animRate: 0f, freezeDuration: 0.18f, startAlpha: 0.92f, fadeDuration: 0.42f,
                            tint: MetalBatUnbrokenShadowTint, glow: MetalBatUnbrokenShadowGlow);
                    }
                }
            }

            public void OnDashHit(UnitViews o, Entry e, Unit u, in SimEvent ev, bool own, bool hidden)
            {
                o.OnMetalBatAudioDashHit(e, this, u, in ev, hidden);
                if (hidden || ev.AbilityIndex < 0 || ev.AbilityIndex >= u.Abilities.Count) return;
                var ab = u.Abilities[ev.AbilityIndex];
                if (ab is MetalBatE)
                {
                    var hitPos = WorldScale.ToWorld(ev.Position) + Vector3.up * 0.9f;
                    var rot = e.Transform != null ? e.Transform.rotation : Quaternion.identity;
                    o.SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, hitPos, rot, 0.85f);
                    if (own) FollowCamera.Shake(5.5f, 0.16f);
                }
            }

            public void OnAbilityCue(UnitViews o, Entry e, Unit u, in SimEvent ev, bool own, bool hidden)
            {
                if (ev.AbilityIndex < 0 || ev.AbilityIndex >= u.Abilities.Count) return;
                var ab = u.Abilities[ev.AbilityIndex];
                o.HandleMetalBatCue(e, this, u, ab, in ev, own, hidden);
                o.OnMetalBatAudioCue(e, this, u, ab, in ev, hidden);
            }

            public void OnSimEvent(UnitViews o, Entry e, Unit u, in SimEvent ev, bool own, bool hidden) =>
                o.OnMetalBatAudioSimEvent(e, this, u, in ev, hidden);

            public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
            {
                CleanupMetalBatAudio(e, this);
                CleanupMetalBatComboFx(this);
                StopAndClearFx(ref SpinLoopFx, destroy: true);
                StopAndClearFx(ref SpiritAuraFx, destroy: true);
                CleanupMetalBatDemonAuraRig(ref DemonAuraRig);
                if (BatRibbon != null)
                {
                    BatRibbon.Destroy();
                    BatRibbon = null;
                }
                BatBaseBone = null;
                BatMidBone = null;
                BatTipBone = null;
                HeadBone = null;
                BatBonesSearched = false;
                AfterimageAccum = 0f;
                QExpectsObject = false;
                QClipLatched = false;
            }
        }

        static void StopAndClearFx(ref VfxPlayer.Effect fx, bool destroy = false)
        {
            if (fx == null) return;
            if (destroy) fx.Destroy();
            else if (fx.IsAlive) fx.Stop();
            fx = null;
        }

        static void ResolveMetalBatBones(Entry e, MetalBatLoadoutView lv)
        {
            if (lv.BatBonesSearched || e.Transform == null) return;
            lv.BatBonesSearched = true;
            var all = e.Transform.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                string nm = all[i].name;
                if (nm == "Bone_bat root") lv.BatBaseBone = all[i];
                else if (nm == "Bone_bat c") lv.BatMidBone = all[i];
                else if (nm == "Bone_bat e") lv.BatTipBone = all[i];
                else if (nm == "Head Ref") lv.HeadBone = all[i];
            }
        }

        static Quaternion MetalBatFacingRot(Entry e, Unit u)
        {
            var f = new Vector3(u.Facing.X, 0f, u.Facing.Y);
            if (f.sqrMagnitude > 1e-6f) return Quaternion.LookRotation(f.normalized);
            return e.Transform != null ? e.Transform.rotation : Quaternion.identity;
        }

        void SpawnMetalBatMdx(string path, Unit u, Vector3 pos, Quaternion rot, float scale)
        {
            var fx = VfxPlayer.Play(path, pos, rot);
            if (fx == null) return;
            fx.SetUniformScale(scale);
            if (path != AbilityVisual.MetalBatBloodBurstMdx && path != AbilityVisual.VespaBleedMdx)
            {
                bool rockFx = path == AbilityVisual.MetalBatGroundShatterMdx
                    || path == AbilityVisual.MetalBatRFissureMdx
                    || path == AbilityVisual.MetalBatTCataclysmMdx;
                fx.SetTint(MetalBatEffectTintFor(u, preserveRock: rockFx));
            }
            fx.BindClock(u.Id);
        }

        void SpawnMetalBatTimedGather(Unit u, Transform attach, float duration, Vector3 pos, Quaternion rot, float scale)
        {
            var fx = SpawnTimed(AbilityVisual.MetalBatGatherMdx, u, u.Id, attach, duration, pos, rot);
            if (fx == null) return;
            fx.SetUniformScale(scale);
            fx.SetTint(MetalBatEffectTintFor(u));
        }

        void SpawnUnbrokenBloodExplosion(Unit u, Vector3 groundPos, Vector3 forward, bool own)
        {
            var hitCenter = groundPos + Vector3.up * 0.95f;
            var fwd = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.forward;
            var right = Vector3.Cross(Vector3.up, fwd).normalized;

            // Multi-directional arterial blood burst sprays (4-way high-pressure fountains + upward eruption).
            SpawnVespaBlood(u, hitCenter, fwd + Vector3.up * 0.35f, 1.8f);
            SpawnVespaBlood(u, hitCenter, -fwd + Vector3.up * 0.45f, 1.8f);
            SpawnVespaBlood(u, hitCenter, right + Vector3.up * 0.30f, 1.7f);
            SpawnVespaBlood(u, hitCenter, -right + Vector3.up * 0.30f, 1.7f);

            // Huge WC3 blood explosion burst + lingering arterial bleed burst right on the impact crater!
            SpawnMetalBatMdx(AbilityVisual.MetalBatBloodBurstMdx, u, hitCenter, Quaternion.LookRotation(fwd), 1.95f);
            SpawnMetalBatMdx(AbilityVisual.MetalBatBloodBurstMdx, u, groundPos + Vector3.up * 0.25f, Quaternion.LookRotation(right), 1.55f);
            SpawnMetalBatMdx(AbilityVisual.VespaBleedMdx, u, hitCenter, Quaternion.LookRotation(fwd), 1.70f);
            SpawnTimedAoeRingFlash(u.Id, groundPos, 310f, 0.48f, MetalBatBloodRingBase, MetalBatBloodRingGlow, endScale: 1.38f);

            if (own) FollowCamera.Shake(16.5f, 0.42f);
        }

        void HandleMetalBatCue(Entry e, MetalBatLoadoutView lv, Unit u, Ability ab, in SimEvent ev, bool own, bool hidden)
        {
            if (ab is MetalBatCombo gCombo)
            {
                HandleMetalBatComboCue(e, lv, u, gCombo, in ev, own, hidden);
                return;
            }
            if (hidden || e.Transform == null) return;
            var rot = MetalBatFacingRot(e, u);
            var forward = rot * Vector3.forward;
            var unitPos = e.Transform.position;
            var evWorld = WorldScale.ToWorld(ev.Position);
            float spiritSpeed = MetalBatD.CastSpeedMultiplierFor(u);

            switch (ab)
            {
                case MetalBatD:
                    switch (ev.SecondaryId)
                    {
                        case MetalBatD.CueUndyingProc:
                            SpawnMetalBatTimedGather(u, e.Transform, 1.15f, unitPos, rot, 1.45f);
                            SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, HitPos(e), rot, 1.25f);
                            if (own) FollowCamera.Shake(10.0f, 0.26f);
                            break;
                        case MetalBatD.CueWallSlam:
                            SpawnMetalBatMdx(AbilityVisual.MetalBatGroundShatterMdx, u, evWorld + Vector3.up * 0.04f, rot, 0.62f);
                            mapPropViews.SpawnEarthEruption(evWorld, radiusMeters: 1.55f, count: 12, power: 0.90f, crimsonCore: false);
                            SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, evWorld + Vector3.up * 0.85f, rot, 1.05f);
                            MetalBatRingColorsFor(u, MetalBatFinisherRingBase, MetalBatFinisherRingGlow, out var wallBase, out var wallGlow);
                            SpawnTimedAoeRingFlash(u.Id, evWorld, 155f, 0.24f, wallBase, wallGlow, endScale: 1.25f);
                            if (own) FollowCamera.Shake(7.5f, 0.18f);
                            break;
                        case MetalBatD.CueUnitCollision:
                            SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, evWorld + Vector3.up * 0.90f, rot, 1.05f);
                            SpawnMetalBatMdx(AbilityVisual.MetalBatBarrageMdx, u, evWorld + Vector3.up * 0.80f, rot, 0.52f);
                            if (own) FollowCamera.Shake(8.0f, 0.20f);
                            break;
                        case MetalBatD.CuePropImpact:
                            SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, evWorld + Vector3.up * 0.85f, rot, 0.85f);
                            if (own) FollowCamera.Shake(5.5f, 0.14f);
                            break;
                        case MetalBatD.CuePropShatter:
                            SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, evWorld + Vector3.up * 0.90f, rot, 1.05f);
                            SpawnMetalBatMdx(AbilityVisual.MetalBatBatBurstMdx, u, evWorld + Vector3.up * 0.80f, rot, 0.85f);
                            if (own) FollowCamera.Shake(6.5f, 0.16f);
                            break;
                        case MetalBatD.CuePropLaunch:
                            SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, evWorld + Vector3.up * 0.80f, rot, 0.80f);
                            SpawnMetalBatMdx(AbilityVisual.MetalBatBatBurstMdx, u, evWorld + Vector3.up * 0.72f, rot, 0.86f);
                            break;
                        case MetalBatD.CueBatHomeRun:
                            SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, evWorld + Vector3.up * 0.85f, rot, 1.00f);
                            SpawnMetalBatMdx(AbilityVisual.MetalBatBatBurstMdx, u, evWorld + Vector3.up * 0.85f, rot, 1.02f);
                            if (own) FollowCamera.Shake(6.5f, 0.14f);
                            break;
                    }
                    break;

                case MetalBatQ q:
                {
                    bool boosted = ev.SecondaryId == MetalBatQ.CueSwingBoosted;
                    lv.QClipLatched = false;
                    // Object/projectile/HeavyBall hit -> spell_slam (0.375s -> 0.44s baseball crack & slugger follow-through).
                    // Hero / open-air strike -> spell_three (0.600s -> 0.64s horizontal rib-crusher & sweep follow-through).
                    if (boosted)
                        PlayMetalBatSnap(e, u, "spell_slam", startTime: 0.375f, rate: 1.32f * spiritSpeed, actionRemaining: 0.38f / spiritSpeed);
                    else
                        PlayMetalBatSnap(e, u, "spell_three", startTime: 0.600f, rate: 1.30f * spiritSpeed, actionRemaining: 0.34f / spiritSpeed);

                    // Semicircular 195° horizontal silver-chrome slash sweeping left -> front -> right with the bat!
                    string swingMdx = q.SwingToggle ? AbilityVisual.MetalBatQSwingMdx : AbilityVisual.MetalBatQSwingRMdx;
                    SpawnMetalBatMdx(swingMdx, u, unitPos + Vector3.up * 1.05f, rot, boosted ? 1.06f : 1.00f);
                    if (boosted)
                    {
                        SpawnMetalBatMdx(AbilityVisual.MetalBatBatBurstMdx, u, unitPos + forward * 0.85f + Vector3.up * 0.88f, rot, 0.86f);
                        SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, unitPos + forward * 1.05f + Vector3.up * 0.90f, rot, 0.88f);
                    }
                    break;
                }

                case MetalBatW:
                    if (ev.SecondaryId == MetalBatW.CueToss)
                    {
                        // Snap spell_two upward scoop right at 0.025s -> 0.08s skyward bat flick!
                        PlayMetalBatSnap(e, u, "spell_two", startTime: 0.025f, rate: 1.15f * spiritSpeed, actionRemaining: 0.36f / spiritSpeed);
                        SpawnMetalBatMdx(AbilityVisual.MetalBatBatBurstMdx, u, evWorld + Vector3.up * 0.35f, rot, 0.56f);
                        MetalBatRingColorsFor(u, MetalBatTossRingBase, MetalBatTossRingGlow, out var tossBase, out var tossGlow);
                        SpawnTimedAoeRingFlash(u.Id, evWorld, 85f, 0.28f, tossBase, tossGlow, endScale: 1.25f);
                    }
                    break;

                case MetalBatE:
                    if (ev.SecondaryId == MetalBatE.CueDashStart)
                        SpawnMetalBatMdx(AbilityVisual.MetalBatAirDashMdx, u, unitPos + Vector3.up * 0.72f, rot, 1.00f);
                    break;

                case MetalBatF fAb:
                    if (ev.SecondaryId == MetalBatF.CueSpinStart)
                    {
                        SpawnMetalBatTimedGather(u, e.Transform, 0.35f, unitPos, rot, 0.95f);
                    }
                    else if (ev.SecondaryId == MetalBatF.CueSpinTick || ev.SecondaryId == MetalBatF.CueSpinTickHit)
                    {
                        SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, unitPos + Vector3.up * 0.80f, rot, 0.52f);
                        if (ev.SecondaryId == MetalBatF.CueSpinTickHit)
                        {
                            SpawnMetalBatMdx(AbilityVisual.MetalBatBarrageMdx, u, evWorld + Vector3.up * 0.88f, rot, 0.72f);
                            if (own) FollowCamera.Shake(3.6f, 0.10f);
                        }
                    }
                    else if (ev.SecondaryId == MetalBatF.CueSpinFinisher || ev.SecondaryId == MetalBatF.CueSpinFinisherHit)
                    {
                        // Instant crisp shockwave flash (no lingering second tornado!).
                        StopAndClearFx(ref lv.SpinLoopFx, destroy: true);
                        MetalBatRingColorsFor(u, MetalBatFinisherRingBase, MetalBatFinisherRingGlow, out var finBase, out var finGlow);
                        SpawnTimedAoeRingFlash(u.Id, unitPos, fAb.SpinRadius, 0.24f, finBase, finGlow, endScale: 1.12f);
                        SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, unitPos + Vector3.up * 0.85f, rot, 1.15f);
                        if (ev.SecondaryId == MetalBatF.CueSpinFinisherHit)
                            SpawnMetalBatMdx(AbilityVisual.MetalBatBatBurstMdx, u, evWorld + Vector3.up * 0.85f, rot, 1.05f);
                        if (own) FollowCamera.Shake(ev.SecondaryId == MetalBatF.CueSpinFinisherHit ? 10.0f : 8.5f, 0.22f);
                    }
                    else if (ev.SecondaryId == MetalBatF.CueSpinDeflect)
                    {
                        SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, evWorld + Vector3.up * 0.85f, rot, 0.82f);
                    }
                    break;

                case MetalBatR rAb:
                    if (ev.SecondaryId == MetalBatR.CueSlam)
                    {
                        // Snap attack_slam straight down from the 0.148s knee-lift apex into the 0.20s pavement smash + crater hold!
                        PlayMetalBatSnap(e, u, "attack_slam", startTime: 0.148f, rate: 1.25f * spiritSpeed, actionRemaining: 0.52f / spiritSpeed);
                        // Directional 620 u shockwave fissure trench + far crater blast dome + 5 PRE2 rock/dirt/dust/spark emitters!
                        SpawnMetalBatMdx(AbilityVisual.MetalBatRFissureMdx, u, unitPos + Vector3.up * 0.04f, rot, 1.00f);
                        SpawnMetalBatMdx(AbilityVisual.MetalBatBatBurstMdx, u, evWorld + Vector3.up * 0.72f, rot, 1.28f);
                        SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, evWorld + Vector3.up * 0.75f, rot, 1.32f);
                        // Real 3D lit bouncing asphalt slabs, granite rocks & dirt clods along trench & crater!
                        mapPropViews.SpawnTrenchEruption(unitPos, forward, rAb.LineLength * WorldScale.MetersPerUnit, evWorld, count: 30);
                        // Double shockwave rings: sharp impact pulse at the bat head + massive 330 u crater shockwave!
                        MetalBatRingColorsFor(u, MetalBatFinisherRingBase, MetalBatFinisherRingGlow, out var rBase, out var rGlow);
                        SpawnTimedAoeRingFlash(u.Id, unitPos + forward * 1.15f, 165f, 0.22f, rBase, rGlow, endScale: 1.32f);
                        SpawnTimedAoeRingFlash(u.Id, evWorld, rAb.CraterRadius, 0.34f, rBase, rGlow, endScale: 1.26f);
                        if (own) FollowCamera.Shake(13.5f, 0.34f);
                    }
                    break;

                case MetalBatDHeavyBall:
                    if (ev.SecondaryId == MetalBatDHeavyBall.CueLaunch)
                    {
                        // Uppercut hero launch uses spell_two scoop-up snap!
                        PlayMetalBatSnap(e, u, "spell_two", startTime: 0.025f, rate: 1.20f * spiritSpeed, actionRemaining: 0.36f / spiritSpeed);
                        SpawnMetalBatMdx(AbilityVisual.MetalBatBatBurstMdx, u, evWorld + Vector3.up * 0.55f, rot, 0.90f);
                        SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, evWorld + Vector3.up * 1.10f, rot, 1.05f);
                        MetalBatRingColorsFor(u, MetalBatTossRingBase, MetalBatTossRingGlow, out var hbBase, out var hbGlow);
                        SpawnTimedAoeRingFlash(u.Id, evWorld, 125f, 0.28f, hbBase, hbGlow, endScale: 1.35f);
                        if (own) FollowCamera.Shake(7.0f, 0.16f);
                    }
                    break;

                case MetalBatTUnbroken tAb:
                    if (ev.SecondaryId == MetalBatTUnbroken.CueStanceStart)
                    {
                        SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, unitPos + Vector3.up * 0.85f, rot, 0.62f);
                        SpawnTimedAoeRingFlash(u.Id, unitPos, 120f, 0.24f, MetalBatBloodRingBase, MetalBatFinisherRingGlow, endScale: 1.18f);
                    }
                    else if (ev.SecondaryId == MetalBatTUnbroken.CueCounterProc)
                    {
                        SpawnMetalBatTimedGather(u, e.Transform, tAb.ChargeDuration, unitPos + Vector3.up * 0.08f, rot, 1.48f);
                        SpawnTimedAoeRingFlash(u.Id, unitPos, 195f, 0.34f, MetalBatBloodRingBase, MetalBatBloodRingGlow, endScale: 1.38f);
                        if (own) FollowCamera.Shake(6.5f, 0.26f);
                    }
                    else
                    {
                        bool killed = ev.SecondaryId == MetalBatTUnbroken.CueUnbrokenKill;
                        // Cataclysmic 62 m/s attack_slam down-smash from 0.150s apex -> 0.20s buried in shattered abyss -> weighty hold!
                        PlayMetalBatSnap(e, u, "attack_slam", startTime: 0.150f, rate: 1.15f * spiritSpeed, actionRemaining: 0.58f / spiritSpeed);
                        // Dedicated cataclysmic abyss + 22 jagged monoliths + One-Punch-Man Mach dome + 4 PRE2 rock/dirt/dust/crimson-spark emitters!
                        SpawnMetalBatMdx(AbilityVisual.MetalBatTCataclysmMdx, u, evWorld + Vector3.up * 0.04f, rot, killed ? 1.24f : 1.10f);
                        SpawnMetalBatMdx(AbilityVisual.MetalBatBatBurstMdx, u, evWorld + Vector3.up * 0.78f, rot, killed ? 1.42f : 1.22f);
                        SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, evWorld + Vector3.up * 0.95f, rot, killed ? 1.56f : 1.34f);
                        // Real 3D lit bouncing asphalt slabs, granite boulders & crimson-hot chunks flying violently skyward!
                        mapPropViews.SpawnEarthEruption(evWorld, radiusMeters: 3.1f, count: killed ? 32 : 26, power: killed ? 1.42f : 1.32f, crimsonCore: true);
                        // Layered double Mach shockwave rings (blinding white-silver inner wave + huge crimson-steel outer wave!)
                        MetalBatRingColorsFor(u, MetalBatFinisherRingBase, MetalBatFinisherRingGlow, out var slamBase, out var slamGlow);
                        SpawnTimedAoeRingFlash(u.Id, evWorld, tAb.SlamRadius * 0.62f, 0.22f, slamBase, slamGlow, endScale: 1.48f);
                        SpawnTimedAoeRingFlash(u.Id, evWorld, tAb.SlamRadius, 0.40f,
                            killed ? MetalBatBloodRingBase : MetalBatCounterStanceDecal,
                            MetalBatBloodRingGlow, endScale: 1.32f);
                        if (killed)
                            SpawnUnbrokenBloodExplosion(u, evWorld, forward, own);
                        else if (own)
                            FollowCamera.Shake(15.5f, 0.38f);
                    }
                    break;

                case MetalBatTCatch cAb:
                    if (ev.SecondaryId == MetalBatTCatch.CueCatchReverse)
                    {
                        PlayMetalBatSnap(e, u, "spell_slam", startTime: 0.375f, rate: 1.45f * spiritSpeed, actionRemaining: 0.32f / spiritSpeed);
                        SpawnMetalBatMdx(AbilityVisual.MetalBatQSwingMdx, u, unitPos + Vector3.up * 1.05f, rot, 0.96f);
                        SpawnMetalBatMdx(AbilityVisual.MetalBatBatBurstMdx, u, evWorld + Vector3.up * 0.90f, rot, 1.00f);
                        SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, evWorld + Vector3.up * 0.90f, rot, 1.05f);
                        if (own) FollowCamera.Shake(7.5f, 0.18f);
                    }
                    else if (ev.SecondaryId == MetalBatTCatch.CueCatchSlam)
                    {
                        PlayMetalBatSnap(e, u, "attack_slam", startTime: 0.148f, rate: 1.32f * spiritSpeed, actionRemaining: 0.46f / spiritSpeed);
                        SpawnMetalBatMdx(AbilityVisual.MetalBatGroundShatterMdx, u, evWorld + Vector3.up * 0.04f, rot, 0.96f);
                        mapPropViews.SpawnEarthEruption(evWorld, radiusMeters: 2.2f, count: 16, power: 1.05f, crimsonCore: false);
                        SpawnMetalBatMdx(AbilityVisual.MetalBatBlinkMdx, u, evWorld + Vector3.up * 0.80f, rot, 1.15f);
                        MetalBatRingColorsFor(u, MetalBatFinisherRingBase, MetalBatFinisherRingGlow, out var catchBase, out var catchGlow);
                        SpawnTimedAoeRingFlash(u.Id, evWorld, cAb.SlamRadius, 0.28f, catchBase, catchGlow, endScale: 1.18f);
                        if (own) FollowCamera.Shake(10.0f, 0.24f);
                    }
                    break;
            }
        }

        static void PlayMetalBatSnap(Entry e, Unit u, string clipName, float startTime, float rate, float actionRemaining, float playOutRate = 1.0f)
        {
            if (u == null || !u.IsAlive || e.Animation == null || e.Animation[clipName] == null) return;
            e.ActionBaseRate = rate;
            e.ActionRemaining = actionRemaining;
            e.PlayOutRate = playOutRate;
            PlayFromStart(e, clipName, rate * u.TimeScale, u.TimeScale);
            var st = e.Animation[clipName];
            float clamped = Mathf.Clamp(startTime, 0f, st.length);
            st.time = clamped;
            e.Bodygroups?.ApplyAt(st.clip, clamped);
            e.Animation.Sample();
        }

        static void SampleMetalBatClipAt(Entry e, string clipName, float timeSec)
        {
            if (e.Animation == null || e.Animation[clipName] == null) return;
            var st = e.Animation[clipName];
            float clampedTime = Mathf.Clamp(timeSec, 0f, st.length);
            bool switching = e.Clip != clipName;
            e.Clip = clipName;
            ClearActionClip(e);
            e.ActionBaseRate = 0f;
            e.Bodygroups?.ApplyAt(st.clip, clampedTime);
            if (switching || !e.Animation.IsPlaying(clipName) || st.weight < 0.999f)
            {
                e.Animation.Stop();
                e.Animation.Play(clipName);
            }
            st.time = clampedTime;
            st.speed = 0f;
            e.Animation.Sample();
        }

        bool ShowMetalBat(Entry e, int entryIndex, Simulation drawnWorld, Unit unit, bool rollbackEvents, bool localOwned, bool hidden, Unit viewer)
        {
            if (unit.Loadout != Loadouts.MetalBat && MetalBatD.Of(unit) == null) return false;
            if (!(e.LoadoutView is MetalBatLoadoutView lv)) return false;

            ResolveMetalBatBones(e, lv);
            bool aliveVisible = unit.IsAlive && !hidden && !e.HiddenInSky && !e.MeshHidden
                && e.Transform != null && e.Transform.gameObject.activeSelf;
            bool basicAttackLanded = ConsumeBasicAttackLanded(unit, rollbackEvents, ref lv.PrevAttackCooldown, ref lv.SeenAttackLandTick);
            StepMetalBatAudio(e, drawnWorld, unit, lv, basicAttackLanded, aliveVisible, hidden);

            var d = MetalBatD.Of(unit);
            var qAb = MetalBatQ.Of(unit);
            var wAb = MetalBatW.Of(unit);
            var hbAb = MetalBatDHeavyBall.Of(unit);
            var f = MetalBatF.Of(unit);
            var rAb = MetalBatR.Of(unit);
            var tu = MetalBatTUnbroken.Of(unit);
            var gc = MetalBatCombo.Of(unit);
            bool acting = false;
            bool emitAfterimage = false;
            bool darkUnbrokenAfterimage = false;
            float spiritSpeed = MetalBatD.CastSpeedMultiplierFor(unit);

            // 0. Red 1 T «НЕ УПАЛ» counter stance & unstoppable slow heavy overhead charge (attack_slam!).
            if (tu != null && tu.Active && unit.IsAlive)
            {
                acting = true;
                if (tu.Stage == MetalBatUnbrokenStage.Stance)
                {
                    // Braced delinquent counter stance: left fist forward, bat cocked calmly behind right shoulder!
                    float sf = tu.StanceDuration > 1e-4f ? Mathf.Clamp01(1f - tu.Timer / tu.StanceDuration) : 0f;
                    SampleMetalBatClipAt(e, "attack_slam", Mathf.Lerp(0.025f, 0.075f, sf));
                    if (aliveVisible)
                    {
                        var groundCenter = e.Transform.position;
                        groundCenter.y = WorldScale.GroundY(groundCenter.x, groundCenter.z);
                        groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                        {
                            Center = groundCenter,
                            Diameter = SimRadiusToDecalDiameter(120f),
                            Height = DefaultGroundIndicatorHeight,
                            YawDeg = 0f,
                            Texture = GetMetalBatSlowRing360Texture(),
                            Tint = MetalBatCounterStanceDecal,
                            Additive = true,
                        });
                    }
                }
                else if (tu.Stage == MetalBatUnbrokenStage.Windup)
                {
                    // Terrifying slow overhead knee-lift raise hanging right at 0.148s apex before smashing down!
                    float p = tu.ChargeProgress;
                    float ease = 1f - Mathf.Pow(1f - p, 2.4f);
                    SampleMetalBatClipAt(e, "attack_slam", Mathf.Lerp(0.075f, 0.148f, ease));
                    emitAfterimage = true;
                    darkUnbrokenAfterimage = true;
                    // Mounting low ground-pressure rumble during the slow charge for visceral build-up!
                    if (!wasWorldPaused && boundUnitId == unit.Id)
                    {
                        lv.UnbrokenRumbleAccum += frameDt * unit.TimeScale;
                        if (lv.UnbrokenRumbleAccum >= 0.09f)
                        {
                            lv.UnbrokenRumbleAccum = 0f;
                            FollowCamera.Shake(Mathf.Lerp(1.8f, 4.8f, p), 0.10f);
                        }
                    }
                    if (aliveVisible)
                    {
                        var slamCenter = WorldScale.ToWorld(tu.CurrentSlamCenter(unit));
                        float pulse = 0.88f + 0.12f * p;
                        groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                        {
                            Center = slamCenter,
                            Diameter = SimRadiusToDecalDiameter(tu.SlamRadius * pulse),
                            Height = DefaultGroundIndicatorHeight,
                            YawDeg = 0f,
                            Texture = GetMetalBatSlowRing360Texture(),
                            Tint = new Color(MetalBatUnbrokenChargeDecal.r, MetalBatUnbrokenChargeDecal.g,
                                MetalBatUnbrokenChargeDecal.b, Mathf.Lerp(0.38f, 0.92f, p)),
                            Additive = true,
                        });
                        // Imploding inner tension ring focusing pressure straight into ground zero!
                        float implodeR = Mathf.Lerp(tu.SlamRadius * 0.92f, 48f, p * p);
                        groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                        {
                            Center = slamCenter,
                            Diameter = SimRadiusToDecalDiameter(implodeR),
                            Height = DefaultGroundIndicatorHeight,
                            YawDeg = 0f,
                            Texture = GetMetalBatSlowRing360Texture(),
                            Tint = new Color(1.00f, 0.92f, 0.94f, Mathf.Lerp(0.24f, 0.78f, p)),
                            Additive = true,
                        });
                    }
                }
            }
            else
            {
                lv.UnbrokenRumbleAccum = 0f;
            }

            // 1. Mobile F Savage Tornado continuous spin loop.
            if (!acting && f != null && f.IsSpinning && unit.IsAlive)
            {
                acting = true;
                emitAfterimage = true;
                if (e.Animation != null && e.Animation["spin"] != null)
                {
                    var st = e.Animation["spin"];
                    st.wrapMode = WrapMode.Loop;
                    if (e.Clip != "spin" || !e.Animation.IsPlaying("spin"))
                    {
                        e.Clip = "spin";
                        ClearActionClip(e);
                        e.Animation.CrossFade("spin", 0.08f);
                    }
                    st.speed = 2.60f * spiritSpeed * unit.TimeScale;
                }
            }

            // 2. Q Home Run Swing phase-locked coil:
            //    - Object / projectile / Heavy Ball in live arc -> spell_slam (baseball batter windup 0.08 -> 0.370s).
            //    - Hero / open air -> spell_three (coiled horizontal club backswing 0.18 -> 0.595s).
            if (!acting && qAb != null && unit.IsAlive && unit.Casting == qAb && !unit.IsStunned)
            {
                acting = true;
                float cf = Mathf.Clamp01(qAb.CastFraction(unit));
                if (!lv.QClipLatched || cf < 0.72f)
                {
                    lv.QExpectsObject = d != null && drawnWorld != null
                        && d.HasObjectOrBallInArc(drawnWorld, unit, unit.Facing,
                            qAb.EffectiveSwingRadius(unit), qAb.SwingAngle, qAb.EffectiveCombatLevel(unit) + 1);
                    lv.QClipLatched = true;
                }
                float ease = cf * cf * (3f - 2f * cf);
                if (lv.QExpectsObject)
                    SampleMetalBatClipAt(e, "spell_slam", Mathf.Lerp(0.08f, 0.370f, ease));
                else
                    SampleMetalBatClipAt(e, "spell_three", Mathf.Lerp(0.18f, 0.595f, ease));
            }
            else if (unit.Casting != qAb)
            {
                lv.QClipLatched = false;
            }

            // 2b. W (Street Toss) & D (Heavy Ball uppercut) phase-locked low scoop crouch (spell_two 0.000 -> 0.024s).
            if (!acting && unit.IsAlive && !unit.IsStunned
                && ((wAb != null && unit.Casting == wAb) || (hbAb != null && unit.Casting == hbAb)))
            {
                acting = true;
                float cf = Mathf.Clamp01(unit.Casting.CastFraction(unit));
                SampleMetalBatClipAt(e, "spell_two", Mathf.Lerp(0.000f, 0.024f, cf * cf));
            }

            // 3. R Overhead Ground Slam phase-locked windup (attack_slam 0.02 -> 0.146s knee-lift overhead peak!).
            if (!acting && rAb != null && unit.IsAlive && unit.Casting == rAb && !unit.IsStunned)
            {
                acting = true;
                float cf = Mathf.Clamp01(rAb.CastFraction(unit));
                float ease = 1f - (1f - cf) * (1f - cf);
                SampleMetalBatClipAt(e, "attack_slam", Mathf.Lerp(0.02f, 0.146f, ease));
            }

            // 4. G Brutal Dragon Pounding staging (1.0 s stand_channel windup -> 6.0 s spell_channel rampage + camera + impact frames).
            if (StepMetalBatComboView(e, entryIndex, drawnWorld, unit, lv, gc, localOwned, aliveVisible, viewer,
                ref emitAfterimage, ref darkUnbrokenAfterimage))
                acting = true;

            // 5. E Alley-Oop Charge dash afterimages.
            if (unit.IsAlive && unit.Dash != null && (uint)unit.Dash.AbilityIndex < (uint)unit.Abilities.Count
                && unit.Abilities[unit.Dash.AbilityIndex] is MetalBatE)
            {
                emitAfterimage = true;
            }

            float demonInt = 0f;
            bool demonAuraActive = aliveVisible && EvaluateMetalBatDemonAura(unit, out demonInt, out _);
            var spiritTint = MetalBatEffectTintFor(unit);
            float spiritT01 = Mathf.Clamp01(MetalBatSpiritHeat(unit));

            if (emitAfterimage && aliveVisible && !wasWorldPaused && e.Clip != null
                && e.Animation != null && e.Animation[e.Clip] != null)
            {
                float interval = gc != null && gc.IsSlamming ? 0.080f
                    : darkUnbrokenAfterimage ? 0.14f
                    : f != null && f.IsSpinning ? 0.085f : 0.045f;
                lv.AfterimageAccum += frameDt * unit.TimeScale;
                if (lv.AfterimageAccum >= interval)
                {
                    lv.AfterimageAccum = 0f;
                    var prefab = e.ModelPrefab != null ? e.ModelPrefab : ResolveHeroPrefab(Loadouts.MetalBat);
                    MetalBatAfterimageColorsFor(unit, darkUnbrokenAfterimage, demonAuraActive && demonInt >= 0.45f, out var aiTint, out var aiGlow);
                    SpawnAfterimage(prefab, e.Transform.position, e.Transform.rotation, e.Clip, e.Animation[e.Clip].time,
                        entryIndex, unit.TimeScale, animRate: 0f,
                        freezeDuration: darkUnbrokenAfterimage ? 0.12f : 0.05f,
                        startAlpha: darkUnbrokenAfterimage ? 0.86f : 0.44f,
                        fadeDuration: darkUnbrokenAfterimage ? 0.34f : 0.24f,
                        tint: aiTint,
                        glow: aiGlow);
                }
            }
            else if (!emitAfterimage)
            {
                lv.AfterimageAccum = 0f;
            }

            // 6. Live brushed-steel -> blazing crimson bat trail ribbon bound to Bone_bat root -> Bone_bat e.
            bool undyingOn = MetalBatUndyingModifier.Of(unit) != null;
            bool unbrokenCharging = tu != null && tu.Stage == MetalBatUnbrokenStage.Windup;
            bool ribbonActive = aliveVisible && (unit.Casting != null || unit.Dash != null
                || unit.AttackSwingRemaining > 0f || e.ActionRemaining > 0f
                || unbrokenCharging || (f != null && f.IsSpinning) || (gc != null && gc.Active));
            if (lv.BatRibbon == null && lv.BatBaseBone != null && lv.BatTipBone != null && aliveVisible)
            {
                lv.BatRibbon = VfxPlayer.CreateBladeRibbon(lv.BatBaseBone, lv.BatTipBone,
                    "textures/ribbonblur1", lifeSpan: 0.20f, emissionRate: 65f, alpha: 0.72f, baseLerp: 0.14f, tipLerp: 1.0f);
            }
            if (lv.BatRibbon != null)
            {
                lv.BatRibbon.Color = MetalBatRibbonColorFor(unit, undyingOn, unbrokenCharging, gc != null && gc.Active);
                lv.BatRibbon.TimeScale = unit.TimeScale;
                lv.BatRibbon.Emitting = ribbonActive;
                if (!aliveVisible) lv.BatRibbon.Clear();
            }

            // 7. Persistent steel -> crimson loop VFX (F Tornado cuts off INSTANTLY with destroyOnEnd: true!).
            var rot = MetalBatFacingRot(e, unit);
            bool spinFxOn = aliveVisible && f != null && f.IsSpinning;
            SyncLoopEffect(ref lv.SpinLoopFx, spinFxOn, AbilityVisual.MetalBatTornadoMdx, unit.Id,
                e.Transform.position + Vector3.up * 0.32f, rot, destroyOnEnd: true,
                onSpawn: fx =>
                {
                    fx.SetUniformScale(1.00f);
                    fx.SetTint(spiritTint);
                });
            lv.SpinLoopFx?.SetTint(spiritTint);

            bool spiritAuraOn = aliveVisible && ((d != null && d.IsPumpedUp(unit)) || undyingOn)
                && (!demonAuraActive || demonInt < 0.35f);
            SyncLoopEffect(ref lv.SpiritAuraFx, spiritAuraOn, AbilityVisual.MetalBatGatherMdx, unit.Id,
                e.Transform.position + Vector3.up * 0.12f, rot, destroyOnEnd: true,
                onSpawn: fx =>
                {
                    fx.SetUniformScale(undyingOn ? 1.05f : 0.76f);
                    fx.SetTint(spiritTint);
                });
            lv.SpiritAuraFx?.SetTint(spiritTint);

            // 8. Subtle Batter's Eye projectile-slow decal (160° frontal cone base, 360° full ring w/ Red 2 Technicality).
            if (aliveVisible && d != null && !unit.ArePassivesDisabled && !Simulation.IsEffectivelyStunned(unit))
            {
                bool slowingAny = false;
                if (drawnWorld != null)
                {
                    var projs = drawnWorld.Projectiles;
                    for (int pi = 0; pi < projs.Count; pi++)
                    {
                        var pr = projs[pi];
                        if (!pr.Params.HitUnits || pr.BatBoostCount > 0) continue;
                        if (pr.MapPropId >= 0 && pr.Team == unit.Team) continue;
                        if (d.IsPointInSlowZone(unit, pr.Position, pr.Params.Radius))
                        {
                            slowingAny = true;
                            break;
                        }
                    }
                }
                bool isLocalHero = boundUnitId == unit.Id;
                if (isLocalHero || slowingAny)
                {
                    bool full360 = d.EffectiveSlowAngle(unit) >= 359.5f;
                    var fwd = Simulation.SafeForward(unit);
                    float yawDeg = full360 ? 0f : Mathf.Atan2(fwd.X, fwd.Y) * Mathf.Rad2Deg;
                    var groundCenter = e.Transform.position;
                    groundCenter.y = WorldScale.GroundY(groundCenter.x, groundCenter.z);
                    groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                    {
                        Center = groundCenter,
                        Diameter = SimRadiusToDecalDiameter(d.SlowRadius),
                        Height = DefaultGroundIndicatorHeight,
                        YawDeg = yawDeg,
                        Texture = full360 ? GetMetalBatSlowRing360Texture() : GetMetalBatSlowConeTexture(),
                        Tint = slowingAny
                            ? Color.Lerp(MetalBatSlowArcActive, MetalBatSlowArcActiveCrimson, spiritT01)
                            : Color.Lerp(MetalBatSlowArcIdle, MetalBatSlowArcIdleCrimson, spiritT01),
                        Additive = true,
                    });
                }
            }

            return acting;
        }
    }
}
