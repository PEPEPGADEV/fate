using System;
using Fbt.Core;
using UnityEngine;
using Num = System.Numerics;
using Random = UnityEngine.Random;

namespace Fbt.View
{
    /// <summary>
    /// Presentation for Yoshikage Kira E (<see cref="KiraE"/> — Stray Cat: Air Bomb):
    /// directional pressurized air-puff from Killer Queen's open stomach cavity, crystal-clear
    /// thin-film iridescent 3D air spheres (<c>Fbt/KiraBubble</c>), organic buoyant micro-bubbles,
    /// stable slot-tracked airy slipstream trails, and subtle refractive ground caustics.
    /// </summary>
    internal sealed class KiraEView : IKiraAbilityView
    {
        const int MaxTransients = 12;
        const int BubbleRibbonBaseTag = 300;
        const int MaxDriftingSlots = 4;
        const int MaxBubbleRibbonSlots = 8;
        const float FullRevealUnits = 320f;
        const float RevealFadeSpanUnits = 150f;
        const float BaseHoverHeight = 0.92f;
        const float BellyLaunchHeight = 0.98f;
        const float BaseBubbleDiameter = 0.86f;

        enum TransientKind : byte
        {
            None = 0,
            HatchBurst = 1,
            SettleRipple = 2,
            VacuumLaunch = 3,
        }

        struct TransientFx
        {
            public TransientKind Kind;
            public Num.Vector2 SimPos;
            public Vector3 WorldPos;
            public Vector3 Forward;
            public float Elapsed;
            public float Duration;
            public float Seed;
            public bool SameTeamOnly;
        }

        struct TrackedDriftingBubble
        {
            public bool InUse;
            public Vector3 LastWorldPos;
            public float Seed;
        }

        readonly BrunoKatakanaVfx katakana;
        readonly KiraRibbonSystem ribbons;
        readonly TransientFx[] transients = new TransientFx[MaxTransients];
        readonly TrackedDriftingBubble[] trackedDrifting = new TrackedDriftingBubble[MaxDriftingSlots];
        int lastBubbleVoiceIdx = -1;
        float phase;
        float seedSeq;

        public KiraEView(BrunoKatakanaVfx katakana, KiraRibbonSystem ribbons)
        {
            this.katakana = katakana;
            this.ribbons = ribbons;
        }

        public void Clear()
        {
            Array.Clear(transients, 0, transients.Length);
            Array.Clear(trackedDrifting, 0, trackedDrifting.Length);
            phase = 0f;
            ribbons?.DetachUnseen(BubbleRibbonBaseTag, MaxBubbleRibbonSlots, 0u);
        }

        public void Dispose() => Clear();

        public bool StepHero(UnitViews owner, UnitViews.Entry e, Simulation world, Unit kira, bool hidden, float dt) => false;

        public void OnCastStart(UnitViews owner, UnitViews.Entry e, Unit kira, Ability ability, bool hidden)
        {
            if (hidden || e == null || kira == null || !(ability is KiraE)) return;

            bool standingStill = !kira.MoveTarget.HasValue && kira.Dash == null && kira.Knockback == null;
            if (standingStill && e.Animation != null && e.ActionRemaining <= 0.30f)
            {
                string clip = KiraLoadoutView.ResolveExactClip(
                    e.Animation, "attack_alternate_2", "attack_2", "attack_1");
                if (clip != null)
                {
                    const float rate = 1.32f;
                    e.ActionBaseRate = rate;
                    e.ActionRemaining = 0.28f;
                    e.PlayOutRate = -1f;
                    UnitViews.PlayFromStart(e, clip, rate * kira.TimeScale, kira.TimeScale);
                }
            }

            KiraAudioBank.PlaySfx(e, KiraAudioBank.SfxBubbleSpawn, 0.80f);
            if (Random.value < 0.40f)
            {
                string voice = UnitViews.PickRandomNoRepeat(KiraAudioBank.VoiceEBubble, ref lastBubbleVoiceIdx);
                KiraAudioBank.PlayVoice(e, voice);
            }
        }

        public bool OnCue(
            UnitViews owner,
            UnitViews.Entry e,
            Unit kira,
            in SimEvent ev,
            bool own,
            bool hidden,
            bool cuePosVisible,
            Vector3 worldPos,
            Vector3 casterFwd)
        {
            if (kira == null) return false;
            var world = owner?.boundClient?.World;
            var ownUnit = world != null && owner.boundClient != null ? world.GetUnit(owner.boundClient.OwnUnitId) : null;
            bool sameTeam = ownUnit == null || ownUnit.Team == kira.Team;

            int cue = KiraD.UnpackCue(ev.SecondaryId);
            Vector3 launchDir = ResolveCueDirection(ev.SecondaryId, casterFwd);

            switch (cue)
            {
                case KiraCue.BubbleSpawn:
                {
                    if (cuePosVisible && (!hidden || sameTeam))
                    {
                        Vector3 hatchPos = ResolveStandBellyOrigin(owner, world, kira, worldPos, launchDir);
                        SpawnTransient(TransientKind.HatchBurst, ev.Position, hatchPos, launchDir, 0.44f, sameTeamOnly: false);

                        // Delicate forward air-draft filaments puffing straight out of Killer Queen's open stomach.
                        ribbons?.EmitBurstSparks(
                            hatchPos + launchDir * 0.06f,
                            launchDir + Vector3.up * 0.10f,
                            count: 5,
                            speedMin: 1.8f,
                            speedMax: 3.6f,
                            spread: 0.36f,
                            width: 0.048f,
                            length: 0.24f,
                            lifeMin: 0.16f,
                            lifeMax: 0.28f,
                            primary: new Color(0.84f, 1.38f, 1.56f, 0.86f),
                            secondary: new Color(0.96f, 0.82f, 1.24f, 0.72f),
                            contrast: KiraWorldVfx.InkIndigo,
                            gravity: -0.35f);
                    }
                    return true;
                }
                case KiraCue.BubbleHover:
                {
                    if (cuePosVisible && sameTeam)
                    {
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxBubbleFloat, worldPos + Vector3.up * BaseHoverHeight, kira, 0.38f);
                        SpawnTransient(TransientKind.SettleRipple, ev.Position, worldPos, launchDir, 0.34f, sameTeamOnly: true);
                    }
                    return true;
                }
                case KiraCue.BubbleVacuumLaunch:
                {
                    if (cuePosVisible)
                    {
                        var bubblePos = worldPos + Vector3.up * BaseHoverHeight;
                        if (!hidden && e != null)
                            KiraAudioBank.PlayVoice(e, KiraAudioBank.VoiceEBubbleFire);

                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxBubbleLaunch, bubblePos, kira, 0.88f, pitchScale: 0.88f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxWind, bubblePos, kira, 0.56f, pitchScale: 0.92f);

                        if (katakana != null)
                        {
                            var right = Vector3.Cross(Vector3.up, launchDir);
                            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
                            right.Normalize();

                            katakana.SpawnGlyph(
                                BrunoKatakanaVfx.Glyph.Go,
                                bubblePos + right * 0.32f + Vector3.up * 0.24f,
                                right * 0.85f + Vector3.up * 1.15f,
                                palette: BrunoKatakanaVfx.Palette.MenacingPurple,
                                size: 0.68f,
                                duration: 0.48f,
                                tiltDeg: -11f,
                                tremorAmp: 0.018f);
                        }

                        SpawnTransient(TransientKind.VacuumLaunch, ev.Position, bubblePos, launchDir, 0.36f, sameTeamOnly: false);
                        ribbons?.EmitBurstSparks(
                            bubblePos,
                            launchDir,
                            count: 10,
                            speedMin: 3.5f,
                            speedMax: 7.2f,
                            spread: 0.45f,
                            width: 0.075f,
                            length: 0.34f,
                            lifeMin: 0.16f,
                            lifeMax: 0.28f,
                            primary: KiraWorldVfx.HdrViolet,
                            secondary: KiraWorldVfx.HdrBubbleCyan,
                            contrast: KiraWorldVfx.InkPlum,
                            gravity: 0.4f);
                        KiraWorldVfx.FlashLight(bubblePos, new Color(0.68f, 0.45f, 1.0f), 5.6f, 4.4f, 0.14f);
                    }
                    return true;
                }
                case KiraCue.AirShieldCast:
                {
                    if (cuePosVisible)
                    {
                        var center = worldPos + Vector3.up * 1.05f;
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxWind, center, kira, 0.72f, pitchScale: 1.15f);
                        SpawnTransient(TransientKind.SettleRipple, ev.Position, worldPos, launchDir, 0.36f, sameTeamOnly: false);
                        KiraWorldVfx.FlashLight(center, new Color(0.55f, 0.92f, 1.0f), 4.6f, 4.0f, 0.16f);
                    }
                    return true;
                }
                case KiraCue.AirShieldBurst:
                {
                    if (cuePosVisible)
                    {
                        var center = worldPos + Vector3.up * 1.05f;
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxBubbleLaunch, center, kira, 0.96f, pitchScale: 0.85f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxShockwaveM, center, kira, 0.80f, pitchScale: 1.05f);
                        SpawnTransient(TransientKind.VacuumLaunch, ev.Position, center, launchDir, 0.38f, sameTeamOnly: false);
                        ribbons?.EmitBurstSparks(
                            center,
                            Vector3.up,
                            count: 14,
                            speedMin: 3.2f,
                            speedMax: 7.4f,
                            spread: 1.2f,
                            width: 0.08f,
                            length: 0.34f,
                            lifeMin: 0.18f,
                            lifeMax: 0.32f,
                            primary: KiraWorldVfx.HdrBubbleCyan,
                            secondary: KiraWorldVfx.HdrViolet,
                            contrast: KiraWorldVfx.InkIndigo,
                            gravity: 0.8f);
                        KiraWorldVfx.FlashLight(center, new Color(0.62f, 0.92f, 1.0f), 6.8f, 5.2f, 0.18f);
                    }
                    return true;
                }
                default:
                    return false;
            }
        }

        public void DrawHeroLate(
            UnitViews owner,
            UnitViews.Entry e,
            Simulation world,
            Unit kira,
            Unit ownUnit,
            float dt,
            bool paused)
        {
            if (owner == null || world == null || kira == null || !kira.IsAlive)
            {
                Array.Clear(transients, 0, transients.Length);
                Array.Clear(trackedDrifting, 0, trackedDrifting.Length);
                ribbons?.DetachUnseen(BubbleRibbonBaseTag, MaxBubbleRibbonSlots, 0u);
                return;
            }

            float stepDt = paused ? 0f : Mathf.Max(0f, dt);
            phase += stepDt;

            bool sameTeam = ownUnit == null || ownUnit.Team == kira.Team;
            KiraWorldVfx.EnsureSharedAssets();
            StepAndDrawTransients(stepDt, sameTeam);

            var kiraE = KiraE.Of(kira);
            var kiraD = KiraD.Of(kira);
            float fullReveal = kiraE != null ? Mathf.Max(50f, kiraE.RevealRadius) : FullRevealUnits;
            float fadeEnd = fullReveal + RevealFadeSpanUnits;
            uint activeRibbonMask = 0u;
            uint matchedDriftMask = 0u;

            // 1. Actively drifting bubbles emerging smoothly from Killer Queen's open stomach.
            if (kiraE != null && kiraE.DriftingCount > 0)
            {
                Span<KiraDriftingBubbleView> driftingSpan = stackalloc KiraDriftingBubbleView[KiraE.MaxDriftingBubbles];
                int n = kiraE.CopyDriftingBubbles(driftingSpan);
                for (int i = 0; i < n; i++)
                {
                    ref readonly var b = ref driftingSpan[i];
                    var groundWorld = WorldScale.ToWorld(b.Position);

                    float traveled = Mathf.Max(0f, b.TotalDistance - b.RemainingDistance);
                    float emergeT = b.TotalDistance > 6f ? Mathf.Clamp01(traveled / Mathf.Min(85f, b.TotalDistance)) : 1f;
                    float emergeEase = 1f - (1f - emergeT) * (1f - emergeT) * (1f - emergeT);

                    int slot = MatchOrClaimDriftingSlot(groundWorld, ref matchedDriftMask);
                    float seed = trackedDrifting[slot].Seed;

                    if (!TryEvaluateVisibility(b.Position, ownUnit, sameTeam, isFastLaunch: false, fullReveal, fadeEnd, out float visAlpha))
                    {
                        ribbons?.Detach(BubbleRibbonBaseTag + slot);
                        continue;
                    }

                    float hoverOffset = Mathf.Lerp(
                        BellyLaunchHeight,
                        BaseHoverHeight + 0.065f * Mathf.Sin(phase * 2.9f + seed),
                        emergeEase);
                    var centerWorld = new Vector3(groundWorld.x, groundWorld.y + hoverOffset, groundWorld.z);

                    // Smooth elastic soap-bubble snap: inflates rapidly from Stray Cat's mouth with mild forward stretch,
                    // then settles cleanly into a true glass sphere.
                    float dia = Mathf.Lerp(0.22f, BaseBubbleDiameter, emergeEase);
                    float snapOsc = Mathf.Sin(emergeT * Mathf.PI) * (1f - emergeT * 0.4f);
                    float stretchZ = 1f + 0.14f * snapOsc;
                    float squeezeXY = 1f / Mathf.Sqrt(stretchZ);
                    float breathe = 0.018f * Mathf.Sin(phase * 4.4f + seed);

                    var dir3 = new Vector3(b.Direction.X, 0f, b.Direction.Y);
                    if (dir3.sqrMagnitude < 1e-4f) dir3 = Vector3.forward;
                    else dir3.Normalize();

                    Vector3 scale = new Vector3(
                        dia * squeezeXY * (1f + breathe),
                        dia * squeezeXY * (1f - breathe),
                        dia * stretchZ);
                    Quaternion rot = Quaternion.LookRotation(dir3, Vector3.up);

                    Color baseCol = new Color(0.76f, 0.96f, 1.0f, visAlpha);
                    KiraWorldVfx.DrawBubble3D(
                        centerWorld,
                        scale,
                        rot,
                        phase * 1.4f + seed,
                        wobbleAmp: 0.006f,
                        vacuumMix: 0f,
                        launchPulse: (1f - emergeEase) * 0.85f,
                        baseCol: baseCol,
                        coreCol: KiraWorldVfx.HdrMagenta);

                    KiraWorldVfx.DrawGroundCaustic(
                        groundWorld,
                        dia * 0.42f,
                        new Color(0.62f, 1.24f, 1.52f, visAlpha * 0.22f * emergeEase));

                    // Delicate airy slipstream anchored strictly BEHIND the bubble's back rim (never piercing center!).
                    if (emergeT > 0.14f)
                    {
                        activeRibbonMask |= 1u << slot;
                        ribbons?.PushPoint(
                            BubbleRibbonBaseTag + slot,
                            centerWorld - dir3 * (dia * 0.50f),
                            KiraRibbonStyle.BubbleAir,
                            halfWidth: 0.12f,
                            nodeLife: 0.20f,
                            tint: new Color(0.92f, 0.98f, 1f, visAlpha * 0.56f),
                            cover: 0.18f,
                            boost: 0.96f,
                            minStep: 0.08f);
                    }
                }
            }

            for (int s = 0; s < MaxDriftingSlots; s++)
                if ((matchedDriftMask & (1u << s)) == 0)
                    trackedDrifting[s].InUse = false;

            // 2. Settled hovering, Q-kicked, Billiards-launched, or Stray Cat Vacuum-launched AirBubble mines.
            if (kiraD != null)
            {
                var mines = kiraD.Mines;
                for (int i = 0; i < mines.Count; i++)
                {
                    var m = mines[i];
                    if (m.Kind != KiraMineKind.AirBubble) continue;

                    bool isFast = m.IsLaunchedProjectile || m.IsVacuumShot;
                    if (!sameTeam && !isFast && kira.HasTalent(KiraTalents.AlreadyTouched)
                        && ownUnit != null && !world.HasTrueSightAtPoint(m.Position, ownUnit.Team))
                        continue;
                    if (!TryEvaluateVisibility(m.Position, ownUnit, sameTeam, isFast, fullReveal, fadeEnd, out float visAlpha))
                        continue;

                    int key = m.Id > 0 ? m.Id : (10000 + i);
                    float seed = (key * 37 & 0x7FF) * 0.023f;
                    var groundWorld = WorldScale.ToWorld(m.Position);
                    float bobAmp = isFast ? 0.025f : 0.075f;
                    float bobFreq = isFast ? 8.5f : 2.5f;
                    float hoverOffset = BaseHoverHeight + bobAmp * Mathf.Sin(phase * bobFreq + seed);
                    var centerWorld = new Vector3(groundWorld.x, groundWorld.y + hoverOffset, groundWorld.z);

                    var moveDir = new Vector3(m.Velocity.X, 0f, m.Velocity.Y);
                    float speed = moveDir.magnitude;
                    moveDir = speed > 0.01f ? moveDir / speed : Vector3.forward;

                    float launchPulse = 0f;
                    if (isFast && kiraE != null && speed > 0.01f)
                    {
                        float age = Mathf.Max(0.20f, kiraE.PushedDistance / speed) - m.Remaining;
                        launchPulse = 1f - Mathf.SmoothStep(0f, 1f, age / 0.18f);
                    }

                    float dia = BaseBubbleDiameter;
                    float alpha = visAlpha;
                    if (!isFast && m.Remaining < 1.8f)
                        alpha *= 0.76f + 0.24f * Mathf.Sin(phase * 18f + seed);

                    Vector3 scale;
                    Quaternion rot;
                    if (isFast)
                    {
                        float stretch = 1.14f + 0.14f * launchPulse;
                        float squeeze = 0.93f - 0.04f * launchPulse;
                        scale = new Vector3(dia * squeeze, dia * squeeze, dia * stretch);
                        rot = Quaternion.LookRotation(moveDir, Vector3.up);

                        int slot = MaxDriftingSlots + (Mathf.Abs(key) & 3);
                        activeRibbonMask |= 1u << slot;
                        ribbons?.PushPoint(
                            BubbleRibbonBaseTag + slot,
                            centerWorld - moveDir * (dia * 0.56f),
                            m.IsVacuumShot ? KiraRibbonStyle.StandMagenta : KiraRibbonStyle.BubbleAir,
                            halfWidth: m.IsVacuumShot ? 0.20f : 0.15f,
                            nodeLife: 0.24f,
                            tint: new Color(1f, 1f, 1f, alpha * (m.IsVacuumShot ? 0.88f : 0.72f)),
                            cover: m.IsVacuumShot ? 0.52f : 0.26f,
                            boost: m.IsVacuumShot ? 1.18f : 1.04f,
                            minStep: 0.08f);
                    }
                    else
                    {
                        float flutter = 0.016f * Mathf.Sin(phase * 2.8f + seed);
                        scale = new Vector3(dia * (1f + flutter), dia * (1f - flutter), dia * (1f + flutter * 0.4f));
                        rot = Quaternion.Euler(0f, phase * 18f + seed * 40f, 0f);
                    }

                    Color baseCol = m.IsVacuumShot
                        ? new Color(0.86f, 0.54f, 1.0f, alpha)
                        : new Color(0.76f, 0.96f, 1.0f, alpha);
                    Color coreCol = m.IsVacuumShot ? KiraWorldVfx.HdrViolet : KiraWorldVfx.HdrMagenta;

                    KiraWorldVfx.DrawBubble3D(
                        centerWorld,
                        scale,
                        rot,
                        phase * (isFast ? 3.2f : 1.35f) + seed,
                        wobbleAmp: isFast ? 0.004f : 0.008f,
                        vacuumMix: m.IsVacuumShot ? 1f : 0f,
                        launchPulse: launchPulse,
                        baseCol: baseCol,
                        coreCol: coreCol);

                    // Subtle glassy ground caustic + whisper-clean unbroken ally boundary ring.
                    Color causticCol = m.IsVacuumShot ? KiraWorldVfx.HdrViolet : KiraWorldVfx.HdrBubbleCyan;
                    causticCol.a = alpha * (sameTeam ? 0.28f : 0.14f);
                    KiraWorldVfx.DrawGroundCaustic(groundWorld, 0.44f, causticCol);
                    if (sameTeam && !isFast)
                    {
                        Color ringCol = new Color(0.68f, 1.12f, 1.36f, alpha * 0.28f);
                        KiraWorldVfx.DrawGroundRing(groundWorld + Vector3.up * 0.032f, 0.52f, 0.93f, 0f, 0f, ringCol, KiraWorldVfx.InkIndigo);
                    }
                }
            }

            // 3. Active Stray Cat compressed-air shield sphere around Kira (Yellow 11: StrayCatMath).
            if (KiraAirShieldModifier.Of(kira) is KiraAirShieldModifier airShield
                && (!FogOfWarView.IsActive || sameTeam || FogOfWarView.SampleSmoothVisibility(kira.Position) > 0.03f))
            {
                var kiraWorld = e?.Transform != null ? e.Transform.position : WorldScale.ToWorld(kira.Position);
                var shieldCenter = kiraWorld + Vector3.up * 1.05f;
                float pulse = 0.04f * Mathf.Sin(phase * 6.5f);
                float endFade = Mathf.Clamp01(airShield.Remaining / 0.35f);
                float dia = 2.05f * (1f + pulse);
                var baseCol = new Color(0.66f, 0.94f, 1.0f, 0.42f * endFade);
                KiraWorldVfx.DrawBubble3D(
                    shieldCenter,
                    new Vector3(dia, dia, dia),
                    Quaternion.Euler(0f, phase * 32f, 0f),
                    phase * 1.8f,
                    wobbleAmp: 0.012f,
                    vacuumMix: 0.25f,
                    launchPulse: 0.2f,
                    baseCol: baseCol,
                    coreCol: KiraWorldVfx.HdrBubbleCyan);
            }

            ribbons?.DetachUnseen(BubbleRibbonBaseTag, MaxBubbleRibbonSlots, activeRibbonMask);
        }

        int MatchOrClaimDriftingSlot(Vector3 groundWorld, ref uint matchedMask)
        {
            int best = -1;
            float bestSq = 2.6f * 2.6f;
            for (int s = 0; s < MaxDriftingSlots; s++)
            {
                if (!trackedDrifting[s].InUse || (matchedMask & (1u << s)) != 0) continue;
                float dSq = (trackedDrifting[s].LastWorldPos - groundWorld).sqrMagnitude;
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    best = s;
                }
            }
            if (best < 0)
            {
                for (int s = 0; s < MaxDriftingSlots; s++)
                {
                    if (!trackedDrifting[s].InUse && (matchedMask & (1u << s)) == 0)
                    {
                        best = s;
                        break;
                    }
                }
                if (best < 0) best = 0;
                seedSeq += 1.618f;
                trackedDrifting[best] = new TrackedDriftingBubble
                {
                    InUse = true,
                    LastWorldPos = groundWorld,
                    Seed = seedSeq,
                };
            }
            else
            {
                trackedDrifting[best].LastWorldPos = groundWorld;
            }
            matchedMask |= 1u << best;
            return best;
        }

        static Vector3 ResolveCueDirection(int secondaryId, Vector3 fallbackFwd)
        {
            if (KiraD.TryUnpackCueDirection(secondaryId, out var packed))
            {
                var d = new Vector3(packed.X, 0f, packed.Y);
                if (d.sqrMagnitude > 1e-4f) return d.normalized;
            }
            fallbackFwd.y = 0f;
            return fallbackFwd.sqrMagnitude > 1e-4f ? fallbackFwd.normalized : Vector3.forward;
        }

        static Vector3 ResolveStandBellyOrigin(UnitViews owner, Simulation world, Unit kira, Vector3 fallbackGround, Vector3 launchDir)
        {
            if (owner != null && world != null && KiraStandController.Of(kira) is KiraStandController ctrl)
            {
                var stand = ctrl.GetActiveStand(world);
                if (stand != null && stand.IsAlive && (uint)stand.Id < (uint)owner.entries.Count)
                {
                    var se = owner.entries[stand.Id];
                    if (se?.Transform != null && !se.HiddenByFog)
                    {
                        Vector3 belly = KiraWorldVfx.ResolveBellyPos(se, stand, launchDir);
                        // Guard against stale transform on the very first summon frame before interpolation settles.
                        Vector3 deltaFlat = new Vector3(belly.x - fallbackGround.x, 0f, belly.z - fallbackGround.z);
                        if (deltaFlat.sqrMagnitude <= 1.8f * 1.8f)
                            return belly;
                    }
                }
            }
            return fallbackGround + Vector3.up * BellyLaunchHeight + launchDir * 0.14f;
        }

        static bool TryEvaluateVisibility(
            Num.Vector2 pos2D,
            Unit ownUnit,
            bool sameTeam,
            bool isFastLaunch,
            float fullReveal,
            float fadeEnd,
            out float visAlpha)
        {
            visAlpha = 0f;

            float fogVis = (FogOfWarView.IsActive && !sameTeam)
                ? FogOfWarView.SampleSmoothVisibility(pos2D)
                : 1f;
            if (FogOfWarView.IsActive && !sameTeam && fogVis <= 0.03f)
                return false;

            if (sameTeam)
            {
                visAlpha = 0.96f;
                return true;
            }

            float distToViewer = Num.Vector2.Distance(ownUnit.Position, pos2D);
            float t = Mathf.InverseLerp(fullReveal, fadeEnd, distToViewer);
            float smoothReveal = 1f - t * t * (3f - 2f * t);
            float rawEnemyAlpha = smoothReveal * 0.82f;
            if (isFastLaunch)
                rawEnemyAlpha = Mathf.Max(rawEnemyAlpha, 0.52f);

            visAlpha = rawEnemyAlpha * Mathf.Clamp01(fogVis);
            return visAlpha > 0.008f;
        }

        void SpawnTransient(TransientKind kind, Num.Vector2 simPos, Vector3 worldPos, Vector3 forward, float duration, bool sameTeamOnly)
        {
            int slot = 0;
            float bestProgress = -1f;
            for (int i = 0; i < MaxTransients; i++)
            {
                if (transients[i].Kind == TransientKind.None) { slot = i; break; }
                float p = transients[i].Duration > 1e-4f ? transients[i].Elapsed / transients[i].Duration : 1f;
                if (p > bestProgress) { bestProgress = p; slot = i; }
            }

            seedSeq += 2.39996f;
            var safeFwd = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            transients[slot] = new TransientFx
            {
                Kind = kind,
                SimPos = simPos,
                WorldPos = worldPos,
                Forward = safeFwd,
                Elapsed = 0f,
                Duration = Mathf.Max(0.08f, duration),
                Seed = seedSeq,
                SameTeamOnly = sameTeamOnly,
            };
        }

        void StepAndDrawTransients(float dt, bool sameTeam)
        {
            for (int i = 0; i < MaxTransients; i++)
            {
                ref var tr = ref transients[i];
                if (tr.Kind == TransientKind.None) continue;

                tr.Elapsed += dt;
                if (tr.Elapsed >= tr.Duration)
                {
                    tr.Kind = TransientKind.None;
                    continue;
                }

                if (tr.SameTeamOnly && !sameTeam) continue;
                if (FogOfWarView.IsActive && !sameTeam && FogOfWarView.SampleSmoothVisibility(tr.SimPos) <= 0.03f)
                    continue;

                float t = Mathf.Clamp01(tr.Elapsed / tr.Duration);
                float ease = ViewRuntimeUtils.EaseOutQuad(t);
                float fade = 1f - t;

                var side = Vector3.Cross(Vector3.up, tr.Forward);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                side.Normalize();

                if (tr.Kind == TransientKind.VacuumLaunch)
                {
                    Color vCol = Color.Lerp(KiraWorldVfx.HdrViolet, KiraWorldVfx.HdrBubbleCyan, 0.35f);
                    vCol.a = fade;
                    Quaternion ringRot = Quaternion.LookRotation(tr.Forward, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
                    KiraWorldVfx.DrawShockRing3D(tr.WorldPos + tr.Forward * (0.28f * ease), ringRot, Mathf.Lerp(0.28f, 1.32f, ease), 0.84f, phase * 3f, vCol, KiraWorldVfx.InkPlum);
                    KiraWorldVfx.DrawImpact(tr.WorldPos, Mathf.Lerp(0.8f, 1.75f, ease), t, vCol, roll: 20f, contrast: KiraWorldVfx.InkPlum, cover: 0.62f);
                }
                else if (tr.Kind == TransientKind.SettleRipple)
                {
                    Color tint = new Color(0.72f, 1.24f, 1.48f, fade * fade * 0.56f);
                    KiraWorldVfx.DrawGroundRing(tr.WorldPos + Vector3.up * 0.036f, Mathf.Lerp(0.24f, 0.82f, ease), 0.90f, 0f, 0f, tint, KiraWorldVfx.InkIndigo);
                }
                else
                {
                    // Directional Stray Cat pressurized air-puff from Killer Queen's open stomach!
                    Quaternion ringRot = Quaternion.LookRotation(tr.Forward, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
                    for (int r = 0; r < 2; r++)
                    {
                        float rt = Mathf.Clamp01((t - r * 0.12f) / 0.72f);
                        if (rt <= 0f || rt >= 1f) continue;
                        float rEase = 1f - (1f - rt) * (1f - rt);
                        float rFade = (1f - rt) * (1f - rt);
                        Color ringCol = new Color(0.84f, 1.36f, 1.54f, rFade * (r == 0 ? 0.78f : 0.54f));
                        Vector3 ringPos = tr.WorldPos + tr.Forward * (0.10f + (0.48f - r * 0.16f) * rEase);
                        KiraWorldVfx.DrawShockRing3D(
                            ringPos,
                            ringRot,
                            Mathf.Lerp(0.08f, r == 0 ? 0.52f : 0.36f, rEase),
                            innerFrac: 0.88f,
                            phase: 0f,
                            primary: ringCol,
                            contrast: KiraWorldVfx.InkIndigo);
                    }

                    // 5 organic, varied buoyant soap micro-bubbles trailing forward in a tight cone from the hatch!
                    for (int b = 0; b < 5; b++)
                    {
                        float bt = Mathf.Clamp01((t - b * 0.045f) / 0.88f);
                        if (bt <= 0f || bt >= 1f) continue;
                        float bEase = 1f - (1f - bt) * (1f - bt);
                        float bFade = Mathf.Sin(Mathf.Min(1f, bt * 3.5f) * (Mathf.PI * 0.5f)) * (1f - bt);

                        float a = tr.Seed + b * 2.39996f;
                        float lat = Mathf.Sin(a) * (0.18f + 0.14f * (b % 3));
                        float lift = 0.08f + (0.20f + 0.10f * Mathf.Cos(a)) * bt;
                        float fwdDist = (0.34f + 0.18f * b) * bEase;
                        Vector3 mPos = tr.WorldPos + tr.Forward * fwdDist + side * (lat * bEase) + Vector3.up * lift;
                        float mDia = (0.10f + 0.028f * ((b * 2) % 4)) * Mathf.Lerp(0.55f, 1.0f, bEase) * (0.45f + 0.55f * (1f - bt));

                        KiraWorldVfx.DrawBubble3D(
                            mPos,
                            Vector3.one * mDia,
                            Quaternion.identity,
                            phase * 2.4f + b * 1.7f,
                            wobbleAmp: 0.005f,
                            vacuumMix: 0f,
                            launchPulse: (1f - bt) * 0.4f,
                            baseCol: new Color(0.78f, 0.96f, 1.0f, bFade * 0.90f));
                    }
                }
            }
        }
    }
}
