using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Presentation for Yoshikage Kira W (<see cref="KiraW"/> — 100-Yen Coin Bomb):
    /// snappy thumb-flick pose &amp; muzzle glint, real 3D URP-lit embossed gold Killer Queen coin tumbling
    /// along parabolic primary/ricochet arcs, continuous curved golden silk ribbon trail with sparkling motes,
    /// tactile wall-ricochet bursts, landing rebound hop, and stylized armed/alerted coin mines.
    /// </summary>
    internal sealed class KiraWView : IKiraAbilityView
    {
        const float TossAnimHoldDuration = 0.26f;
        const float TossAnimMovingLockWindow = 0.18f;
        const float TossAnimClipRate = 1.42f;
        const int CoinRibbonBaseTag = 100;
        const int MaxCoinSlots = 8;
        const int MaxTransients = 18;

        enum RingKind : byte
        {
            GroundRing = 0,
            RicochetBurst = 1,
            TossSnap = 2,
        }

        struct CoinTransient
        {
            public RingKind Kind;
            public System.Numerics.Vector2 SimPos;
            public Vector3 WorldPos;
            public Vector3 Direction;
            public float StartRadius;
            public float EndRadius;
            public float HeightOffset;
            public float Elapsed;
            public float Duration;
            public Color Primary;
            public Color Contrast;
            public float Notches;
        }

        struct TrackedFlight
        {
            public bool InUse;
            public Vector3 LastWorldPos;
            public bool LastRicocheted;
            public float FlightAge;
            public float FlashBoost;
            public float SpinSeed;
            public float LastGlintTime;
        }

        struct LandBounce
        {
            public int MineId;
            public System.Numerics.Vector2 SimPos;
            public float Age;
        }

        readonly BrunoKatakanaVfx katakana;
        readonly KiraRibbonSystem ribbons;
        readonly List<CoinTransient> transients = new List<CoinTransient>(MaxTransients);
        readonly TrackedFlight[] tracked = new TrackedFlight[MaxCoinSlots];
        readonly List<LandBounce> landBounces = new List<LandBounce>(8);

        float tossAnimRemaining;
        Vector3 tossFacingDir = Vector3.forward;
        string activeTossClip;
        int lastTossVoiceIdx = -1;
        float visualClock;
        float mineMoteAccum;
        uint rngState = 0x4B495257u;

        public KiraWView(BrunoKatakanaVfx katakana, KiraRibbonSystem ribbons)
        {
            this.katakana = katakana;
            this.ribbons = ribbons;
        }

        public void Clear()
        {
            tossAnimRemaining = 0f;
            activeTossClip = null;
            transients.Clear();
            landBounces.Clear();
            Array.Clear(tracked, 0, tracked.Length);
            mineMoteAccum = 0f;
            ribbons?.DetachUnseen(CoinRibbonBaseTag, MaxCoinSlots, 0u);
        }

        public void Dispose() => Clear();

        public bool StepHero(UnitViews owner, UnitViews.Entry e, Simulation world, Unit kira, bool hidden, float dt)
        {
            if (kira == null || !kira.IsAlive || hidden || tossAnimRemaining <= 0f)
            {
                if (kira == null || !kira.IsAlive || hidden)
                    tossAnimRemaining = 0f;
                return false;
            }

            if (kira.Dash != null || kira.Casting != null || Simulation.IsEffectivelyStunned(kira)
                || KiraR.Of(kira)?.IsBarraging == true)
            {
                tossAnimRemaining = 0f;
                return false;
            }

            tossAnimRemaining = Mathf.Max(0f, tossAnimRemaining - dt);
            float elapsed = TossAnimHoldDuration - tossAnimRemaining;

            bool holdDuringMove = elapsed < TossAnimMovingLockWindow;
            bool isStandingStill = !kira.MoveTarget.HasValue;
            if (tossAnimRemaining > 0f && (holdDuringMove || isStandingStill))
            {
                if (e != null)
                {
                    if (e.ActionRemaining < tossAnimRemaining)
                        e.ActionRemaining = tossAnimRemaining;
                    if (e.Transform != null && tossFacingDir.sqrMagnitude > 1e-4f)
                        e.Transform.rotation = Quaternion.LookRotation(tossFacingDir, Vector3.up);
                }
                return true;
            }

            tossAnimRemaining = 0f;
            if (e != null && !isStandingStill && activeTossClip != null && e.Clip == activeTossClip)
                e.ActionRemaining = 0f;
            return false;
        }

        public void DrawHeroLate(UnitViews owner, UnitViews.Entry e, Simulation world, Unit kira, Unit ownUnit, float dt, bool paused)
        {
            if (kira == null || world == null) return;
            float stepDt = paused ? 0f : dt;
            visualClock += stepDt;

            bool sameTeam = ownUnit != null && ownUnit.Team == kira.Team;
            var kiraW = KiraW.Of(kira);

            DrawAirborneCoins(kiraW, sameTeam, stepDt);
            DrawLandedCoinMines(world, kira, ownUnit, kiraW, sameTeam, stepDt);
            StepAndDrawTransients(sameTeam, stepDt);
        }

        public void OnCastStart(UnitViews owner, UnitViews.Entry e, Unit kira, Ability ability, bool hidden) { }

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
            switch (ev.SecondaryId)
            {
                case KiraCue.CoinToss:
                {
                    if (!hidden && kira != null)
                    {
                        var simDelta = ev.Position - kira.Position;
                        Vector3 fwd = simDelta.LengthSquared() > 1e-3f
                            ? new Vector3(simDelta.X, 0f, simDelta.Y).normalized
                            : (casterFwd.sqrMagnitude > 1e-4f ? casterFwd.normalized : Vector3.forward);

                        tossFacingDir = fwd;
                        tossAnimRemaining = TossAnimHoldDuration;

                        if (e != null && e.Animation != null
                            && kira.Dash == null && kira.Casting == null
                            && KiraR.Of(kira)?.IsBarraging != true)
                        {
                            string clip = KiraLoadoutView.ResolveExactClip(
                                e.Animation, "coin_toss", "spa_02_st", "thumb_click", "attack_1");
                            if (clip != null)
                            {
                                activeTossClip = clip;
                                float ts = Mathf.Max(0.1f, kira.TimeScale);
                                e.ActionBaseRate = TossAnimClipRate;
                                e.ActionRemaining = TossAnimHoldDuration;
                                e.PlayOutRate = -1f;
                                UnitViews.PlayFromStart(e, clip, TossAnimClipRate * ts, ts);
                            }
                            if (e.Transform != null)
                                e.Transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
                        }

                        Vector3 handPos = KiraWorldVfx.ResolveRightHandPos(e, kira, fwd) + fwd * 0.14f;
                        PushTransient(new CoinTransient
                        {
                            Kind = RingKind.TossSnap,
                            SimPos = kira.Position,
                            WorldPos = handPos,
                            Direction = fwd,
                            StartRadius = 0.08f,
                            EndRadius = 0.56f,
                            Elapsed = 0f,
                            Duration = 0.15f,
                            Primary = KiraWorldVfx.HdrBrightGold,
                            Contrast = KiraWorldVfx.InkBronze,
                        });
                        ribbons?.EmitBurstSparks(
                            handPos,
                            fwd + Vector3.up * 0.45f,
                            count: 7,
                            speedMin: 2.2f,
                            speedMax: 5.2f,
                            spread: 0.55f,
                            width: 0.08f,
                            length: 0.24f,
                            lifeMin: 0.14f,
                            lifeMax: 0.24f,
                            primary: KiraWorldVfx.HdrBrightGold,
                            secondary: KiraWorldVfx.HdrMagenta,
                            contrast: KiraWorldVfx.InkBronze,
                            gravity: 3.5f);
                        KiraWorldVfx.FlashLight(handPos, new Color(1.0f, 0.84f, 0.34f), 4.2f, 3.6f, 0.10f);

                        KiraAudioBank.PlayPositional(
                            owner, KiraAudioBank.SfxCoinFlick, handPos, kira, volumeScale: 0.94f, pitchScale: 1.08f);
                        if (NextRand01() < 0.28f)
                        {
                            string voice = UnitViews.PickRandomNoRepeat(KiraAudioBank.VoiceWCoinToss, ref lastTossVoiceIdx);
                            KiraAudioBank.PlayVoice(e, voice);
                        }
                    }
                    return true;
                }

                case KiraCue.CoinRicochet:
                {
                    if (cuePosVisible)
                    {
                        Vector3 bouncePos = worldPos + Vector3.up * 0.46f;
                        KiraAudioBank.PlayPositional(
                            owner, KiraAudioBank.SfxCoinRicochet, worldPos, kira, volumeScale: 0.92f, pitchScale: 1.12f);

                        // Stamp exact crisp ricochet corner into whichever tracked flight is nearest!
                        int nearSlot = FindNearestTrackedSlot(bouncePos, maxDist: 2.4f);
                        if (nearSlot >= 0)
                        {
                            ribbons?.StampCorner(CoinRibbonBaseTag + nearSlot, bouncePos, widthFlare: 1.55f);
                            tracked[nearSlot].FlashBoost = 1.6f;
                        }

                        PushTransient(new CoinTransient
                        {
                            Kind = RingKind.RicochetBurst,
                            SimPos = ev.Position,
                            WorldPos = bouncePos,
                            Direction = casterFwd,
                            StartRadius = 0.16f,
                            EndRadius = 1.18f,
                            Elapsed = 0f,
                            Duration = 0.26f,
                            Primary = KiraWorldVfx.HdrBrightGold,
                            Contrast = KiraWorldVfx.InkBronze,
                        });
                        PushTransient(new CoinTransient
                        {
                            Kind = RingKind.GroundRing,
                            SimPos = ev.Position,
                            WorldPos = worldPos,
                            StartRadius = 0.14f,
                            EndRadius = 0.92f,
                            HeightOffset = 0.045f,
                            Elapsed = 0f,
                            Duration = 0.28f,
                            Primary = KiraWorldVfx.HdrGold,
                            Contrast = KiraWorldVfx.InkPlum,
                            Notches = 8f,
                        });
                        ribbons?.EmitBurstSparks(
                            bouncePos,
                            Vector3.up * 0.65f - casterFwd * 0.35f,
                            count: 14,
                            speedMin: 2.8f,
                            speedMax: 7.4f,
                            spread: 0.95f,
                            width: 0.095f,
                            length: 0.34f,
                            lifeMin: 0.18f,
                            lifeMax: 0.34f,
                            primary: KiraWorldVfx.HdrBrightGold,
                            secondary: KiraWorldVfx.HdrMagenta,
                            contrast: KiraWorldVfx.InkBronze,
                            gravity: 7.5f);
                        KiraWorldVfx.FlashLight(bouncePos, new Color(1.0f, 0.88f, 0.42f), 6.2f, 4.6f, 0.13f);
                    }
                    return true;
                }

                case KiraCue.CoinLand:
                {
                    if (cuePosVisible)
                    {
                        KiraAudioBank.PlayPositional(
                            owner, KiraAudioBank.SfxCoinLand, worldPos, kira, volumeScale: 0.84f, pitchScale: 1.04f);

                        if (landBounces.Count >= 8) landBounces.RemoveAt(0);
                        landBounces.Add(new LandBounce { MineId = -1, SimPos = ev.Position, Age = 0f });

                        PushTransient(new CoinTransient
                        {
                            Kind = RingKind.GroundRing,
                            SimPos = ev.Position,
                            WorldPos = worldPos,
                            StartRadius = 0.14f,
                            EndRadius = 0.88f,
                            HeightOffset = 0.042f,
                            Elapsed = 0f,
                            Duration = 0.30f,
                            Primary = KiraWorldVfx.HdrBrightGold,
                            Contrast = KiraWorldVfx.InkBronze,
                            Notches = 0f,
                        });
                        ribbons?.EmitBurstSparks(
                            worldPos + Vector3.up * 0.14f,
                            Vector3.up,
                            count: 7,
                            speedMin: 1.6f,
                            speedMax: 3.8f,
                            spread: 1.15f,
                            width: 0.075f,
                            length: 0.22f,
                            lifeMin: 0.16f,
                            lifeMax: 0.28f,
                            primary: KiraWorldVfx.HdrBrightGold,
                            secondary: KiraWorldVfx.HdrGold,
                            contrast: KiraWorldVfx.InkBronze,
                            gravity: 7.2f);
                    }
                    return true;
                }

                case KiraCue.CoinAlert:
                {
                    if (cuePosVisible)
                    {
                        KiraAudioBank.PlayPositional(
                            owner, KiraAudioBank.SfxCoinAlert, worldPos, kira, volumeScale: 0.90f, pitchScale: 1.18f);
                        Color alertColor = Color.Lerp(KiraWorldVfx.HdrCrimson, KiraWorldVfx.HdrBrightGold, 0.38f);
                        float radius = (KiraW.Of(kira)?.CoinAlertRadius ?? KiraD.CoinAlertRadius) * WorldScale.MetersPerUnit;
                        PushTransient(new CoinTransient
                        {
                            Kind = RingKind.GroundRing,
                            SimPos = ev.Position,
                            WorldPos = worldPos,
                            StartRadius = 0.22f,
                            EndRadius = radius,
                            HeightOffset = 0.055f,
                            Elapsed = 0f,
                            Duration = 0.28f,
                            Primary = alertColor,
                            Contrast = KiraWorldVfx.InkCrimson,
                            Notches = 12f,
                        });
                        ribbons?.EmitBurstSparks(
                            worldPos + Vector3.up * 0.24f,
                            Vector3.up,
                            count: 8,
                            speedMin: 2.0f,
                            speedMax: 4.5f,
                            spread: 0.85f,
                            width: 0.085f,
                            length: 0.28f,
                            lifeMin: 0.18f,
                            lifeMax: 0.30f,
                            primary: KiraWorldVfx.HdrBrightGold,
                            secondary: KiraWorldVfx.HdrCrimson,
                            contrast: KiraWorldVfx.InkCrimson,
                            gravity: 3.5f);
                        KiraWorldVfx.FlashLight(worldPos + Vector3.up * 0.35f, new Color(1.0f, 0.45f, 0.25f), 5.0f, 3.8f, 0.14f);

                        katakana?.SpawnGlyph(
                            BrunoKatakanaVfx.Glyph.Do,
                            worldPos + Vector3.up * 0.60f,
                            new Vector3(0f, 0.96f, 0f),
                            palette: BrunoKatakanaVfx.Palette.ZipperGold,
                            size: 0.58f,
                            duration: 0.40f,
                            tiltDeg: -10f,
                            tremorAmp: 0.025f,
                            outerRimAlpha: 0.96f,
                            gravity: 0.25f,
                            drag: 2.2f);
                    }
                    return true;
                }

                default:
                    return false;
            }
        }

        void DrawAirborneCoins(KiraW kiraW, bool sameTeam, float dt)
        {
            if (kiraW == null || kiraW.ActiveFlightCount <= 0)
            {
                for (int s = 0; s < MaxCoinSlots; s++) tracked[s].InUse = false;
                ribbons?.DetachUnseen(CoinRibbonBaseTag, MaxCoinSlots, 0u);
                return;
            }

            Span<KiraCoinFlightView> flights = stackalloc KiraCoinFlightView[MaxCoinSlots];
            int count = kiraW.CopyActiveFlights(flights);
            uint matchedMask = 0u;
            Vector3 camDir = (KiraWorldVfx.CameraRotation * Vector3.back).normalized;

            for (int i = 0; i < count; i++)
            {
                var f = flights[i];
                bool visible = !FogOfWarView.IsActive || sameTeam || FogOfWarView.SampleSmoothVisibility(f.Position) > 0.03f;

                float p = f.TotalDistance > 1f
                    ? Mathf.Clamp01(1f - f.RemainingDistance / f.TotalDistance)
                    : 0.5f;

                float totalMeters = f.TotalDistance * WorldScale.MetersPerUnit;
                float arcHeight = EvaluateCoinArcHeight(p, totalMeters, f.Ricocheted);
                Vector3 groundPos = WorldScale.ToWorld(f.Position);
                Vector3 coinPos = groundPos + Vector3.up * arcHeight;

                int slot = MatchOrClaimTrackedSlot(coinPos, f.Ricocheted, ref matchedMask);
                ref var tr = ref tracked[slot];
                tr.FlightAge += dt;
                tr.FlashBoost = Mathf.MoveTowards(tr.FlashBoost, 0f, dt * 5.2f);
                if (f.Ricocheted && !tr.LastRicocheted)
                    tr.FlashBoost = 1.65f;
                tr.LastRicocheted = f.Ricocheted;
                tr.LastWorldPos = coinPos;

                if (!visible)
                {
                    ribbons?.Detach(CoinRibbonBaseTag + slot);
                    continue;
                }

                Vector3 dir3 = new Vector3(f.Direction.X, 0f, f.Direction.Y);
                dir3 = dir3.sqrMagnitude > 1e-5f ? dir3.normalized : Vector3.forward;

                // 1. Lush silky curved 3D 24k gold trail ribbon + rich sparkling wake motes!
                ribbons?.PushPoint(
                    CoinRibbonBaseTag + slot,
                    coinPos - dir3 * 0.10f,
                    KiraRibbonStyle.GoldCoin,
                    halfWidth: f.Ricocheted ? 0.28f : 0.25f,
                    nodeLife: 0.46f,
                    tint: Color.white,
                    cover: 0.88f,
                    boost: f.Ricocheted ? 1.28f : 1.20f,
                    minStep: 0.055f,
                    emitCoinMotes: dt > 0f);

                // 2. Soft antialiased drop shadow directly beneath the airborne coin so 3D arc height reads immediately!
                float height01 = Mathf.Clamp01(arcHeight / 2.6f);
                float shadowRad = Mathf.Lerp(0.36f, 0.22f, height01);
                float shadowAlpha = Mathf.Lerp(0.46f, 0.18f, height01);
                KiraWorldVfx.DrawGroundShadow(groundPos, shadowRad, shadowAlpha);

                // 3. Authentic 3D URP-lit embossed 24k gold coin tumbling end-over-end with camera-friendly 3/4 cant!
                float pitchAngle = visualClock * 1120f + tr.SpinSeed * 97f;
                float yawSpin = visualClock * 260f + tr.SpinSeed * 43f;
                Quaternion tumbleRot = Quaternion.LookRotation(dir3, Vector3.up)
                    * Quaternion.Euler(pitchAngle, yawSpin, 32f);

                // Whenever the coin's flat stamped face aligns with overhead sky/camera, trigger a gleaming anime glint!
                Vector3 faceNormal = tumbleRot * Vector3.up;
                float faceCatch = Mathf.Abs(Vector3.Dot(faceNormal, Vector3.Lerp(Vector3.up, camDir, 0.55f).normalized));
                float glintTrigger = Mathf.Pow(Mathf.Clamp01((faceCatch - 0.68f) / 0.32f), 1.5f);
                float shaderFlash = Mathf.Max(tr.FlashBoost, glintTrigger * 0.90f);

                KiraWorldVfx.DrawCoin(
                    coinPos,
                    tumbleRot,
                    diameter: 0.66f,
                    charge: f.Ricocheted ? 0.34f : 0.14f,
                    flash: shaderFlash,
                    phase: visualClock,
                    chargeColor: KiraWorldVfx.HdrMagenta);

                // Crisp rim glint offset onto the coin's upper catching corner so the embossed gold face stays clearly visible!
                if (glintTrigger > 0.14f || tr.FlashBoost > 0.22f)
                {
                    float glintMag = Mathf.Max(glintTrigger, Mathf.Clamp01(tr.FlashBoost * 0.65f));
                    Vector3 camRight = KiraWorldVfx.CameraRotation * Vector3.right;
                    Vector3 rimGlintPos = coinPos + camRight * 0.24f + Vector3.up * 0.19f + camDir * 0.16f;
                    Color gCol = KiraWorldVfx.HdrBrightGold;
                    gCol.a = Mathf.Clamp01(0.44f + 0.52f * glintMag);
                    KiraWorldVfx.DrawGlint(rimGlintPos, 0.30f + 0.28f * glintMag, gCol, roll: visualClock * 140f + tr.SpinSeed * 30f, cover: 0.40f, contrast: KiraWorldVfx.InkBronze);
                }
            }

            // Detach ribbons of any coins that just landed so their golden arcs dissolve smoothly in midair!
            for (int s = 0; s < MaxCoinSlots; s++)
            {
                if ((matchedMask & (1u << s)) == 0)
                    tracked[s].InUse = false;
            }
            ribbons?.DetachUnseen(CoinRibbonBaseTag, MaxCoinSlots, matchedMask);
        }

        int MatchOrClaimTrackedSlot(Vector3 coinPos, bool ricocheted, ref uint matchedMask)
        {
            int bestSlot = -1;
            float bestDistSq = 4.2f * 4.2f;
            for (int s = 0; s < MaxCoinSlots; s++)
            {
                if (!tracked[s].InUse || (matchedMask & (1u << s)) != 0) continue;
                float dSq = (tracked[s].LastWorldPos - coinPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestSlot = s;
                }
            }
            if (bestSlot < 0)
            {
                for (int s = 0; s < MaxCoinSlots; s++)
                {
                    if (!tracked[s].InUse && (matchedMask & (1u << s)) == 0)
                    {
                        bestSlot = s;
                        break;
                    }
                }
                if (bestSlot < 0) bestSlot = 0;
                tracked[bestSlot] = new TrackedFlight
                {
                    InUse = true,
                    LastWorldPos = coinPos,
                    LastRicocheted = ricocheted,
                    FlightAge = 0f,
                    FlashBoost = 0.85f,
                    SpinSeed = (bestSlot + 1) * 1.73f + (visualClock % 3f),
                    LastGlintTime = visualClock,
                };
            }
            matchedMask |= 1u << bestSlot;
            return bestSlot;
        }

        int FindNearestTrackedSlot(Vector3 worldPos, float maxDist)
        {
            int best = -1;
            float bestSq = maxDist * maxDist;
            for (int s = 0; s < MaxCoinSlots; s++)
            {
                if (!tracked[s].InUse) continue;
                float dSq = (tracked[s].LastWorldPos - worldPos).sqrMagnitude;
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    best = s;
                }
            }
            return best;
        }

        static float EvaluateCoinArcHeight(float p, float totalMeters, bool ricocheted)
        {
            if (!ricocheted)
            {
                float apex = Mathf.Clamp(0.68f + totalMeters * 0.10f, 0.78f, 1.55f);
                return Mathf.Lerp(1.34f, 0.18f, p) + Mathf.Sin(p * Mathf.PI) * apex;
            }
            float bounceApex = Mathf.Clamp(0.45f + totalMeters * 0.08f, 0.50f, 0.98f);
            return Mathf.Lerp(0.44f, 0.18f, p) + Mathf.Sin(p * Mathf.PI) * bounceApex;
        }

        void DrawLandedCoinMines(Simulation world, Unit kira, Unit ownUnit, KiraW kiraW, bool sameTeam, float dt)
        {
            for (int i = landBounces.Count - 1; i >= 0; i--)
            {
                var lb = landBounces[i];
                lb.Age += dt;
                if (lb.Age >= 0.24f) landBounces.RemoveAt(i);
                else landBounces[i] = lb;
            }

            var kiraD = KiraD.Of(kira);
            if (kiraD == null || !kira.IsAlive) return;

            var mines = kiraD.Mines;
            if (mines == null || mines.Count == 0) return;

            float alertRadiusM = (kiraW != null ? kiraW.CoinAlertRadius : KiraD.CoinAlertRadius) * WorldScale.MetersPerUnit;
            float totalArmDelay = kiraW != null && kiraW.ArmDelay > 0.01f ? kiraW.ArmDelay : 0.30f;
            Vector3 camDir = (KiraWorldVfx.CameraRotation * Vector3.back).normalized;

            mineMoteAccum += dt;
            bool emitMoteTick = mineMoteAccum >= 0.28f;
            if (emitMoteTick) mineMoteAccum -= 0.28f;

            for (int i = 0; i < mines.Count; i++)
            {
                var m = mines[i];
                if (m.Kind != KiraMineKind.Coin || m.Remaining <= 0f) continue;

                if (FogOfWarView.IsActive && !sameTeam && FogOfWarView.SampleSmoothVisibility(m.Position) <= 0.03f)
                    continue;
                if (!sameTeam && kira.HasTalent(KiraTalents.AlreadyTouched)
                    && ownUnit != null && !world.HasTrueSightAtPoint(m.Position, ownUnit.Team))
                    continue;

                Vector3 groundPos = WorldScale.ToWorld(m.Position);
                float phase = m.Id * 1.37f;

                // Check for brief physical landing hop!
                float bounceHop = 0f;
                for (int b = 0; b < landBounces.Count; b++)
                {
                    if (System.Numerics.Vector2.DistanceSquared(landBounces[b].SimPos, m.Position) <= 35f * 35f)
                    {
                        float bt = Mathf.Clamp01(landBounces[b].Age / 0.24f);
                        bounceHop = Mathf.Sin(bt * Mathf.PI) * 0.26f * (1f - bt * 0.5f);
                        break;
                    }
                }

                float hoverY = 0.22f + 0.055f * Mathf.Sin(visualClock * 3.8f + phase) + bounceHop;
                Vector3 coinPos = groundPos + Vector3.up * hoverY;

                // Soft dark shadow directly under the floating coin.
                KiraWorldVfx.DrawGroundShadow(groundPos, 0.34f, sameTeam ? 0.48f : 0.32f);

                // Smoothly rotating 3D embossed gold coin tilted toward the 55-deg MOBA camera so its face gleams!
                float yaw = (visualClock * (m.AlertTriggered ? 340f : 165f) + m.Id * 53f) % 360f;
                Quaternion coinRot = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(36f, 0f, 0f);
                bool armed = m.ArmRemaining <= 0f;
                float kbDelay = KiraD.EffectiveCoinKnockbackDelay(kira);
                bool kbReady = KiraD.CanMineKnockback(kira, m);
                float kbFrac = kbDelay > 1e-3f ? Mathf.Clamp01(m.GroundAge / kbDelay) : 1f;
                float charge = !armed
                    ? 0.20f
                    : (m.AlertTriggered
                        ? (kbReady ? 1.55f : 1.25f)
                        : (kbReady ? 0.82f : Mathf.Lerp(0.26f, 0.48f, kbFrac)));
                Color coinChargeCol = m.AlertTriggered
                    ? KiraWorldVfx.HdrCrimson
                    : (kbReady ? KiraWorldVfx.HdrMagenta : KiraWorldVfx.HdrGold);

                KiraWorldVfx.DrawCoin(
                    coinPos,
                    coinRot,
                    diameter: 0.54f,
                    charge: charge,
                    flash: m.AlertTriggered ? (0.35f + 0.25f * Mathf.Sin(visualClock * 16f)) : (kbReady ? 0.14f : 0.06f),
                    phase: visualClock + phase,
                    chargeColor: coinChargeCol);

                // Crisp periodic metallic gleam offset onto the upper edge of the spinning coin.
                float gleamPulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(visualClock * (m.AlertTriggered ? 12f : 5.2f) + phase), 3.0f);
                if (gleamPulse > 0.18f)
                {
                    Vector3 camRight = KiraWorldVfx.CameraRotation * Vector3.right;
                    Color gCol = m.AlertTriggered ? KiraWorldVfx.HdrCrimson : (kbReady ? KiraWorldVfx.HdrMagenta : KiraWorldVfx.HdrBrightGold);
                    gCol.a = (sameTeam ? 0.78f : 0.44f) * gleamPulse;
                    KiraWorldVfx.DrawGlint(coinPos + camRight * 0.18f + Vector3.up * 0.16f + camDir * 0.14f, 0.24f + 0.20f * gleamPulse, gCol, roll: yaw * 0.5f, cover: 0.40f, contrast: KiraWorldVfx.InkBronze);
                }

                Vector3 ringPos = groundPos + Vector3.up * 0.036f;
                if (!armed)
                {
                    float armFrac = Mathf.Clamp01(m.ArmRemaining / totalArmDelay);
                    float shrinkRadius = Mathf.Lerp(0.42f, alertRadiusM * 0.85f, armFrac * armFrac);
                    Color armCol = KiraWorldVfx.HdrGold;
                    armCol.a = (sameTeam ? 0.50f : 0.24f) * (0.45f + 0.55f * armFrac);
                    KiraWorldVfx.DrawGroundRing(ringPos, shrinkRadius, innerFrac: 0.92f, notches: 0f, phase: visualClock * 2.0f, primary: armCol, contrast: KiraWorldVfx.InkBronze);
                }
                else
                {
                    if (m.AlertTriggered)
                    {
                        float pulse = 0.82f + 0.18f * Mathf.Sin(visualClock * 12f + phase);
                        Color alertCol = KiraWorldVfx.HdrCrimson;
                        alertCol.a = (sameTeam ? 0.65f : 0.34f) * pulse;
                        KiraWorldVfx.DrawGroundRing(ringPos, alertRadiusM * 0.85f, innerFrac: 0.92f, notches: 0f, phase: -visualClock * 1.2f, primary: alertCol, contrast: KiraWorldVfx.InkCrimson);
                    }
                    else if (sameTeam)
                    {
                        // Whisper-thin warm gold tactical radius hint for Kira's team only.
                        Color proxCol = new Color(0.95f, 0.78f, 0.34f, 0.22f);
                        KiraWorldVfx.DrawGroundRing(ringPos, alertRadiusM, innerFrac: 0.96f, notches: 0f, phase: 0f, primary: proxCol, contrast: KiraWorldVfx.InkBronze);
                        if (!kbReady)
                        {
                            float chargeRadius = Mathf.Lerp(alertRadiusM * 0.76f, 0.42f, kbFrac);
                            Color chargeCol = Color.Lerp(KiraWorldVfx.HdrGold, KiraWorldVfx.HdrMagenta, kbFrac * 0.65f);
                            chargeCol.a = 0.26f + 0.22f * kbFrac;
                            KiraWorldVfx.DrawGroundRing(ringPos, chargeRadius, innerFrac: 0.92f, notches: 0f, phase: visualClock * 0.9f, primary: chargeCol, contrast: KiraWorldVfx.InkBronze);
                        }
                        else
                        {
                            Color readyCol = KiraWorldVfx.HdrMagenta;
                            readyCol.a = 0.44f + 0.12f * Mathf.Sin(visualClock * 4.5f + phase);
                            KiraWorldVfx.DrawGroundRing(ringPos, 0.44f, innerFrac: 0.84f, notches: 0f, phase: -visualClock * 0.6f, primary: readyCol, contrast: KiraWorldVfx.InkPlum);
                        }
                    }

                    // Occasional subtle rising metallic gold gleam mote on armed coins (ally/visible).
                    if (emitMoteTick && sameTeam && NextRand01() < 0.40f)
                    {
                        Vector3 off = new Vector3((NextRand01() - 0.5f) * 0.40f, 0.16f, (NextRand01() - 0.5f) * 0.40f);
                        ribbons?.EmitGlintMote(
                            groundPos + off,
                            Vector3.up * Mathf.Lerp(0.55f, 1.00f, NextRand01()),
                            size: 0.20f,
                            life: 0.40f,
                            color: KiraWorldVfx.HdrBrightGold,
                            contrast: KiraWorldVfx.InkBronze,
                            drag: 1.5f,
                            gravity: -0.2f);
                    }
                }
            }
        }

        void PushTransient(in CoinTransient tr)
        {
            if (transients.Count >= MaxTransients)
                transients.RemoveAt(0);
            transients.Add(tr);
        }

        void StepAndDrawTransients(bool sameTeam, float dt)
        {
            if (transients.Count == 0) return;

            for (int i = transients.Count - 1; i >= 0; i--)
            {
                var r = transients[i];
                r.Elapsed += dt;
                if (r.Elapsed >= r.Duration)
                {
                    transients.RemoveAt(i);
                    continue;
                }
                transients[i] = r;

                if (FogOfWarView.IsActive && !sameTeam && FogOfWarView.SampleSmoothVisibility(r.SimPos) <= 0.03f)
                    continue;

                float t = Mathf.Clamp01(r.Elapsed / r.Duration);
                float eased = 1f - (1f - t) * (1f - t);
                float fade = (1f - t) * (1f - t * 0.45f);
                Color col = r.Primary;
                col.a *= fade;

                switch (r.Kind)
                {
                    case RingKind.GroundRing:
                    {
                        float rad = Mathf.Lerp(r.StartRadius, r.EndRadius, eased);
                        Vector3 pos = WorldScale.ToWorld(r.SimPos) + Vector3.up * r.HeightOffset;
                        KiraWorldVfx.DrawGroundRing(pos, rad, innerFrac: Mathf.Lerp(0.68f, 0.90f, eased), notches: r.Notches, phase: visualClock * 2f, primary: col, contrast: r.Contrast);
                        break;
                    }

                    case RingKind.RicochetBurst:
                    {
                        float dia = Mathf.Lerp(0.75f, 1.85f, eased);
                        KiraWorldVfx.DrawImpact(r.WorldPos, dia, t, col, roll: t * 42f, contrast: r.Contrast, cover: 0.72f);
                        Color glintCol = KiraWorldVfx.HdrBrightGold;
                        glintCol.a = (1f - t) * 0.96f;
                        KiraWorldVfx.DrawGlint(r.WorldPos, Mathf.Lerp(1.15f, 0.35f, t), glintCol, roll: -24f + t * 60f, cover: 0.55f, contrast: r.Contrast);
                        break;
                    }

                    case RingKind.TossSnap:
                    {
                        Color snapCol = KiraWorldVfx.HdrBrightGold;
                        snapCol.a = (1f - t) * 0.95f;
                        KiraWorldVfx.DrawGlint(r.WorldPos, Mathf.Lerp(0.95f, 0.25f, t), snapCol, roll: 18f + t * 55f, cover: 0.52f, contrast: r.Contrast);
                        break;
                    }
                }
            }
        }

        float NextRand01()
        {
            uint x = rngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            rngState = x == 0 ? 0x4B495257u : x;
            return (rngState & 0x00FFFFFFu) / 16777216f;
        }
    }
}
