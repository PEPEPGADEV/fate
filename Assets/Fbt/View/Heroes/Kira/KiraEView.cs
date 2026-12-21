using System;
using Fbt.Core;
using UnityEngine;
using Num = System.Numerics;
using Random = UnityEngine.Random;

namespace Fbt.View
{
    /// <summary>
    /// Presentation for Yoshikage Kira E (<see cref="KiraE"/> — Stray Cat: Air Bomb):
    /// real 3D undulating iridescent soap-air sphere (<c>Fbt/KiraBubble</c>), soft ground caustic &amp; ally halo,
    /// hatch emergence micro-bubbles, and continuous curved iridescent slipstream ribbons on kicked/vacuum-launched bubbles.
    /// </summary>
    internal sealed class KiraEView : IKiraAbilityView
    {
        const int MaxTransients = 12;
        const int BubbleRibbonBaseTag = 300;
        const int MaxBubbleRibbonSlots = 8;
        const float FullRevealUnits = 320f;
        const float RevealFadeSpanUnits = 150f;
        const float BaseHoverHeight = 0.94f;
        const float HatchHeightOffset = 1.08f;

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
            public bool SameTeamOnly;
        }

        readonly BrunoKatakanaVfx katakana;
        readonly KiraRibbonSystem ribbons;
        readonly TransientFx[] transients = new TransientFx[MaxTransients];
        int lastBubbleVoiceIdx = -1;
        float phase;

        public KiraEView(BrunoKatakanaVfx katakana, KiraRibbonSystem ribbons)
        {
            this.katakana = katakana;
            this.ribbons = ribbons;
        }

        public void Clear()
        {
            Array.Clear(transients, 0, transients.Length);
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
                    e.Animation, "coin_toss", "attack_alternate_2", "attack_2", "attack_1");
                if (clip != null)
                {
                    const float rate = 1.40f;
                    e.ActionBaseRate = rate;
                    e.ActionRemaining = 0.24f;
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

            switch (ev.SecondaryId)
            {
                case KiraCue.BubbleSpawn:
                {
                    if (cuePosVisible && (!hidden || sameTeam))
                    {
                        var origin = KiraLoadoutView.ResolveStandOrHeroOrigin(owner, world, kira, e);
                        var hatchPos = origin + Vector3.up * HatchHeightOffset + casterFwd * 0.24f;
                        SpawnTransient(TransientKind.HatchBurst, ev.Position, hatchPos, casterFwd, 0.38f, sameTeamOnly: false);
                        ribbons?.EmitBurstSparks(
                            hatchPos,
                            casterFwd + Vector3.up * 0.25f,
                            count: 7,
                            speedMin: 1.4f,
                            speedMax: 3.2f,
                            spread: 0.72f,
                            width: 0.085f,
                            length: 0.22f,
                            lifeMin: 0.20f,
                            lifeMax: 0.36f,
                            primary: KiraWorldVfx.HdrBubbleCyan,
                            secondary: KiraWorldVfx.HdrMagenta,
                            contrast: KiraWorldVfx.InkIndigo,
                            gravity: -0.4f);
                    }
                    return true;
                }
                case KiraCue.BubbleHover:
                {
                    if (cuePosVisible && sameTeam)
                    {
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxBubbleFloat, worldPos + Vector3.up * BaseHoverHeight, kira, 0.40f);
                        SpawnTransient(TransientKind.SettleRipple, ev.Position, worldPos, casterFwd, 0.38f, sameTeamOnly: true);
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
                            var right = Vector3.Cross(Vector3.up, casterFwd);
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

                        SpawnTransient(TransientKind.VacuumLaunch, ev.Position, bubblePos, casterFwd, 0.38f, sameTeamOnly: false);
                        ribbons?.EmitBurstSparks(
                            bubblePos,
                            casterFwd,
                            count: 12,
                            speedMin: 3.5f,
                            speedMax: 7.5f,
                            spread: 0.58f,
                            width: 0.095f,
                            length: 0.38f,
                            lifeMin: 0.16f,
                            lifeMax: 0.30f,
                            primary: KiraWorldVfx.HdrViolet,
                            secondary: KiraWorldVfx.HdrBubbleCyan,
                            contrast: KiraWorldVfx.InkPlum,
                            gravity: 0.5f);
                        KiraWorldVfx.FlashLight(bubblePos, new Color(0.68f, 0.45f, 1.0f), 6.0f, 4.5f, 0.14f);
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

            // 1. Actively drifting bubbles emerging from Killer Queen's Stray Cat hatch.
            if (kiraE != null && kiraE.DriftingCount > 0)
            {
                Span<KiraDriftingBubbleView> driftingSpan = stackalloc KiraDriftingBubbleView[KiraE.MaxDriftingBubbles];
                int n = kiraE.CopyDriftingBubbles(driftingSpan);
                for (int i = 0; i < n; i++)
                {
                    ref readonly var b = ref driftingSpan[i];
                    if (!TryEvaluateVisibility(b.Position, ownUnit, sameTeam, isFastLaunch: false, fullReveal, fadeEnd, out float visAlpha))
                        continue;

                    float seed = b.StartPosition.X * 0.018f + b.StartPosition.Y * 0.013f;
                    float traveled = Mathf.Max(0f, b.TotalDistance - b.RemainingDistance);
                    float emergeT = b.TotalDistance > 8f ? Mathf.Clamp01(traveled / Mathf.Min(95f, b.TotalDistance)) : 1f;
                    float emergeEase = 1f - (1f - emergeT) * (1f - emergeT);

                    var groundWorld = WorldScale.ToWorld(b.Position);
                    float hoverOffset = Mathf.Lerp(
                        HatchHeightOffset,
                        BaseHoverHeight + 0.09f * Mathf.Sin(phase * 3.1f + seed),
                        emergeEase);
                    var centerWorld = new Vector3(groundWorld.x, groundWorld.y + hoverOffset, groundWorld.z);
                    float dia = Mathf.Lerp(0.42f, 1.06f, emergeEase);

                    var dir3 = new Vector3(b.Direction.X, 0f, b.Direction.Y);
                    if (dir3.sqrMagnitude < 1e-4f) dir3 = Vector3.forward;
                    else dir3.Normalize();

                    float squash = 1f + 0.055f * Mathf.Cos(phase * 5.2f + seed);
                    Vector3 scale = new Vector3(dia / squash, dia * squash, dia * 1.06f);
                    Quaternion rot = Quaternion.LookRotation(dir3, Vector3.up);

                    Color baseCol = new Color(0.74f, 0.94f, 1.0f, visAlpha);
                    KiraWorldVfx.DrawBubble3D(centerWorld, scale, rot, phase * 1.8f + seed, wobbleAmp: 0.042f, vacuumMix: 0f, launchPulse: 0.2f, baseCol: baseCol, coreCol: KiraWorldVfx.HdrMagenta);
                    KiraWorldVfx.DrawGroundCaustic(groundWorld, dia * 0.44f, new Color(0.60f, 1.25f, 1.55f, visAlpha * 0.34f));

                    int slot = i & 3;
                    activeRibbonMask |= 1u << slot;
                    ribbons?.PushPoint(
                        BubbleRibbonBaseTag + slot,
                        centerWorld,
                        KiraRibbonStyle.BubbleAir,
                        halfWidth: 0.16f,
                        nodeLife: 0.22f,
                        tint: new Color(1f, 1f, 1f, visAlpha * 0.72f),
                        cover: 0.55f,
                        boost: 1.05f,
                        minStep: 0.09f);
                }
            }

            // 2. Settled hovering, Q-kicked, Billiards-launched, or Stray Cat Vacuum-launched AirBubble mines.
            if (kiraD != null)
            {
                var mines = kiraD.Mines;
                for (int i = 0; i < mines.Count; i++)
                {
                    var m = mines[i];
                    if (m.Kind != KiraMineKind.AirBubble) continue;

                    bool isFast = m.IsLaunchedProjectile || m.IsVacuumShot;
                    if (!TryEvaluateVisibility(m.Position, ownUnit, sameTeam, isFast, fullReveal, fadeEnd, out float visAlpha))
                        continue;

                    int key = m.Id > 0 ? m.Id : (10000 + i);
                    float seed = (key * 37 & 0x7FF) * 0.023f;
                    var groundWorld = WorldScale.ToWorld(m.Position);
                    float bobAmp = isFast ? 0.03f : 0.09f;
                    float bobFreq = isFast ? 9.5f : 2.75f;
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

                    float dia = 1.08f;
                    float alpha = visAlpha;
                    if (!isFast && m.Remaining < 1.8f)
                        alpha *= 0.76f + 0.24f * Mathf.Sin(phase * 18f + seed);

                    Vector3 scale;
                    Quaternion rot;
                    if (isFast)
                    {
                        float stretch = 1.12f + 0.16f * launchPulse;
                        float squeeze = 0.94f - 0.05f * launchPulse;
                        scale = new Vector3(dia * squeeze, dia * squeeze, dia * stretch);
                        rot = Quaternion.LookRotation(moveDir, Vector3.up);

                        int slot = 4 + (Mathf.Abs(key) & 3);
                        activeRibbonMask |= 1u << slot;
                        ribbons?.PushPoint(
                            BubbleRibbonBaseTag + slot,
                            centerWorld - moveDir * (dia * 0.56f),
                            m.IsVacuumShot ? KiraRibbonStyle.StandMagenta : KiraRibbonStyle.BubbleAir,
                            halfWidth: m.IsVacuumShot ? 0.22f : 0.17f,
                            nodeLife: 0.26f,
                            tint: new Color(1f, 1f, 1f, alpha * 0.92f),
                            cover: 0.56f,
                            boost: m.IsVacuumShot ? 1.22f : 1.12f,
                            minStep: 0.08f);
                    }
                    else
                    {
                        float flutter = 0.048f * Mathf.Sin(phase * 3.1f + seed);
                        scale = new Vector3(dia * (1f + flutter), dia * (1f - flutter), dia * (1f + flutter * 0.5f));
                        rot = Quaternion.Euler(0f, phase * 22f + seed * 40f, 0f);
                    }

                    Color baseCol = m.IsVacuumShot
                        ? new Color(0.85f, 0.54f, 1.0f, alpha)
                        : new Color(0.76f, 0.95f, 1.0f, alpha);
                    Color coreCol = m.IsVacuumShot ? KiraWorldVfx.HdrViolet : KiraWorldVfx.HdrMagenta;

                    KiraWorldVfx.DrawBubble3D(
                        centerWorld,
                        scale,
                        rot,
                        phase * (isFast ? 3.8f : 1.6f) + seed,
                        wobbleAmp: isFast ? 0.025f : 0.048f,
                        vacuumMix: m.IsVacuumShot ? 1f : 0f,
                        launchPulse: launchPulse,
                        baseCol: baseCol,
                        coreCol: coreCol);

                    // Ground caustic & subtle ally anchor ring directly beneath the floating air bomb!
                    Color causticCol = m.IsVacuumShot ? KiraWorldVfx.HdrViolet : KiraWorldVfx.HdrBubbleCyan;
                    causticCol.a = alpha * (sameTeam ? 0.45f : 0.22f);
                    KiraWorldVfx.DrawGroundCaustic(groundWorld, 0.56f, causticCol);
                    if (sameTeam && !isFast)
                    {
                        Color ringCol = Color.Lerp(KiraWorldVfx.HdrBubbleCyan, KiraWorldVfx.HdrMagenta, 0.25f);
                        ringCol.a = alpha * 0.42f;
                        KiraWorldVfx.DrawGroundRing(groundWorld + Vector3.up * 0.036f, 0.64f, 0.85f, 8f, phase * 0.6f, ringCol, KiraWorldVfx.InkIndigo, yawDeg: -phase * 18f);
                    }
                }
            }

            ribbons?.DetachUnseen(BubbleRibbonBaseTag, MaxBubbleRibbonSlots, activeRibbonMask);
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

            var safeFwd = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            transients[slot] = new TransientFx
            {
                Kind = kind,
                SimPos = simPos,
                WorldPos = worldPos,
                Forward = safeFwd,
                Elapsed = 0f,
                Duration = Mathf.Max(0.08f, duration),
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
                    KiraWorldVfx.DrawShockRing3D(tr.WorldPos, ringRot, Mathf.Lerp(0.35f, 1.48f, ease), 0.74f, phase * 3f, vCol, KiraWorldVfx.InkPlum);
                    KiraWorldVfx.DrawImpact(tr.WorldPos, Mathf.Lerp(0.9f, 2.0f, ease), t, vCol, roll: 20f, contrast: KiraWorldVfx.InkPlum, cover: 0.70f);
                }
                else
                {
                    bool settle = tr.Kind == TransientKind.SettleRipple;
                    Color tint = KiraWorldVfx.HdrBubbleCyan;
                    tint.a = fade * 0.90f;
                    var center = settle ? tr.WorldPos + Vector3.up * BaseHoverHeight : tr.WorldPos;
                    if (settle)
                    {
                        KiraWorldVfx.DrawGroundRing(tr.WorldPos + Vector3.up * 0.045f, Mathf.Lerp(0.28f, 1.05f, ease), 0.78f, 0f, phase, tint, KiraWorldVfx.InkIndigo);
                    }
                    else
                    {
                        Quaternion ringRot = Quaternion.LookRotation(tr.Forward, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
                        KiraWorldVfx.DrawShockRing3D(center, ringRot, Mathf.Lerp(0.18f, 0.76f, ease), 0.72f, phase * 2f, tint, KiraWorldVfx.InkIndigo);
                    }
                    // Delicate companion micro-bubbles floating off on hatch/settle!
                    for (int j = -1; j <= 1; j += 2)
                    {
                        Vector3 offset = side * (j * ease * 0.48f) + Vector3.up * ((0.30f + j * 0.14f) * ease);
                        float mote = (0.20f + 0.04f * j) * fade;
                        KiraWorldVfx.DrawBubble3D(center + offset, Vector3.one * mote, Quaternion.identity, phase * 3f + j, 0.03f, 0f, 0f, new Color(0.8f, 0.96f, 1f, fade * 0.85f));
                    }
                }
            }
        }
    }
}
