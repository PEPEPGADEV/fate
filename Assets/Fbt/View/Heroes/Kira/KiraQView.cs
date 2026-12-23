using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Presentation for Yoshikage Kira Q (<see cref="KiraQ"/> — First Bomb: Transmutation Touch):
    /// continuous magenta-gold Stand lunge ribbon + takeoff shock ring, visceral Killer Queen cat-skull
    /// touch-plant brand with spark bursts &amp; ASBR energy plume, crisp inked skull + orbiting golden
    /// bomb pips on primed enemies, compressed-air bubble kick ring, and stealth-gated prop arming glint.
    /// </summary>
    internal sealed class KiraQView : IKiraAbilityView
    {
        const float CommandPoseDuration = 0.22f;
        const float CommandPoseRate = 1.45f;
        const float VoiceTriggerChance = 0.65f;
        const int LungeRibbonTag = 200;

        enum BurstKind : byte
        {
            TouchPlant = 0,
            BubbleKick = 1,
            PropArmSubtle = 2,
            TouchWhiff = 3,
            LungeStart = 4,
            PropArmAlly = 5,
        }

        struct ActiveBurst
        {
            public BurstKind Kind;
            public Vector3 Position;
            public Vector3 Forward;
            public float Elapsed;
            public float Duration;
        }

        readonly KiraExplosionVfx explosions;
        readonly BrunoKatakanaVfx katakana;
        readonly KiraRibbonSystem ribbons;
        readonly List<ActiveBurst> bursts = new List<ActiveBurst>(10);

        float commandPoseRemaining;
        float ambientPhase;
        int lastVoiceIdx = -1;
        int katakanaToggle;
        bool wasLunging;

        public KiraQView(KiraExplosionVfx explosions, BrunoKatakanaVfx katakana, KiraRibbonSystem ribbons)
        {
            this.explosions = explosions;
            this.katakana = katakana;
            this.ribbons = ribbons;
        }

        public void Clear()
        {
            bursts.Clear();
            commandPoseRemaining = 0f;
            ambientPhase = 0f;
            wasLunging = false;
            ribbons?.Detach(LungeRibbonTag);
        }

        public void Dispose() => Clear();

        public void OnCastStart(UnitViews owner, UnitViews.Entry e, Unit kira, Ability ability, bool hidden)
        {
            if (hidden || !(ability is KiraQ) || kira == null || !kira.IsAlive || e == null)
                return;

            TryPlayCommandPoseIfStanding(e, kira);
        }

        public bool StepHero(UnitViews owner, UnitViews.Entry e, Simulation world, Unit kira, bool hidden, float dt)
        {
            if (kira == null || !kira.IsAlive || hidden)
            {
                commandPoseRemaining = 0f;
                return false;
            }

            if (kira.MoveTarget.HasValue || kira.Dash != null || kira.Knockback != null || Simulation.IsEffectivelyStunned(kira))
            {
                if (commandPoseRemaining > 0f)
                {
                    commandPoseRemaining = 0f;
                    if (kira.MoveTarget.HasValue && e != null && kira.Casting == null)
                        e.ActionRemaining = 0f;
                }
                return false;
            }

            if (commandPoseRemaining > 0f)
            {
                commandPoseRemaining = Mathf.Max(0f, commandPoseRemaining - dt);
                return commandPoseRemaining > 0f;
            }

            return false;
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
            switch (ev.SecondaryId)
            {
                case KiraCue.TouchLungeStart:
                {
                    if (!hidden)
                        TryPlayCommandPoseIfStanding(e, kira);

                    if (cuePosVisible)
                    {
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxStandRush, worldPos, kira, 0.84f);
                        var lungeFwd = ResolveStandOrCasterForward(owner, kira, casterFwd);
                        PushBurst(BurstKind.LungeStart, worldPos, lungeFwd, 0.24f);
                        ribbons?.EmitBurstSparks(
                            worldPos + Vector3.up * 1.05f,
                            lungeFwd,
                            count: 8,
                            speedMin: 2.5f,
                            speedMax: 5.8f,
                            spread: 0.65f,
                            width: 0.09f,
                            length: 0.34f,
                            lifeMin: 0.14f,
                            lifeMax: 0.26f,
                            primary: KiraWorldVfx.HdrMagenta,
                            secondary: KiraWorldVfx.HdrBrightGold,
                            contrast: KiraWorldVfx.InkPlum,
                            gravity: 2.0f);
                    }
                    return true;
                }

                case KiraCue.TouchPlant:
                {
                    if (!cuePosVisible) return true;

                    if (!hidden && e != null && Random.value < VoiceTriggerChance)
                    {
                        string voice = UnitViews.PickRandomNoRepeat(KiraAudioBank.VoiceQTouch, ref lastVoiceIdx);
                        KiraAudioBank.PlayVoice(e, voice);
                    }
                    KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxStandHitS, worldPos, kira, 0.90f, pitchScale: 1.08f);
                    KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxSpark1, worldPos, kira, 0.42f, pitchScale: 1.18f);

                    var fwd = ResolveStandOrCasterForward(owner, kira, casterFwd);
                    PushBurst(BurstKind.TouchPlant, worldPos, fwd, 0.34f);

                    Vector3 hitCenter = worldPos + Vector3.up * 1.08f;
                    explosions?.SpawnStandSlash(hitCenter, fwd, scale: 1.95f, duration: 0.22f, rollDeg: -24f, goldTint: false);
                    ribbons?.EmitBurstSparks(
                        hitCenter,
                        fwd + Vector3.up * 0.25f,
                        count: 14,
                        speedMin: 3.0f,
                        speedMax: 7.5f,
                        spread: 0.95f,
                        width: 0.10f,
                        length: 0.36f,
                        lifeMin: 0.18f,
                        lifeMax: 0.34f,
                        primary: KiraWorldVfx.HdrBrightGold,
                        secondary: KiraWorldVfx.HdrMagenta,
                        contrast: KiraWorldVfx.InkPlum,
                        gravity: 5.5f);
                    KiraWorldVfx.FlashLight(hitCenter, new Color(1.0f, 0.48f, 0.88f), 7.0f, 5.0f, 0.14f);

                    if (katakana != null)
                    {
                        katakanaToggle = (katakanaToggle + 1) & 1;
                        var primaryGlyph = katakanaToggle == 0 ? BrunoKatakanaVfx.Glyph.Do : BrunoKatakanaVfx.Glyph.Tsu;
                        var right = Vector3.Cross(Vector3.up, fwd);
                        if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
                        right.Normalize();
                        float side = katakanaToggle == 0 ? 1f : -1f;

                        katakana.SpawnGlyph(
                            primaryGlyph,
                            worldPos + Vector3.up * 1.42f + right * (0.34f * side),
                            right * (1.05f * side) + Vector3.up * 1.15f,
                            BrunoKatakanaVfx.Palette.MenacingPurple,
                            size: primaryGlyph == BrunoKatakanaVfx.Glyph.Do ? 0.58f : 0.50f,
                            duration: 0.44f,
                            tiltDeg: -11f * side,
                            tremorAmp: 0.026f,
                            outerRimAlpha: 0.98f,
                            gravity: 0.35f,
                            drag: 2.5f);
                    }
                    return true;
                }

                case KiraCue.BubbleKicked:
                {
                    if (!cuePosVisible) return true;

                    KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxBubbleLaunch, worldPos, kira, 0.92f, pitchScale: 1.16f);
                    KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxWind, worldPos, kira, 0.38f);

                    var fwd = ResolveStandOrCasterForward(owner, kira, casterFwd);
                    PushBurst(BurstKind.BubbleKick, worldPos, fwd, 0.24f);
                    ribbons?.EmitBurstSparks(
                        worldPos + Vector3.up * 0.95f,
                        fwd,
                        count: 10,
                        speedMin: 3.5f,
                        speedMax: 7.2f,
                        spread: 0.52f,
                        width: 0.09f,
                        length: 0.38f,
                        lifeMin: 0.14f,
                        lifeMax: 0.26f,
                        primary: KiraWorldVfx.HdrBubbleCyan,
                        secondary: KiraWorldVfx.HdrMagenta,
                        contrast: KiraWorldVfx.InkIndigo,
                        gravity: 1.2f);
                    return true;
                }

                case KiraCue.PropArmed:
                {
                    var world = owner?.boundClient?.World;
                    var ownUnit = world != null && owner.boundClient != null ? world.GetUnit(owner.boundClient.OwnUnitId) : null;
                    bool isAlly = ownUnit != null && kira != null && ownUnit.Team == kira.Team;
                    bool isSpectator = ownUnit == null && cuePosVisible;

                    if (isAlly || isSpectator)
                    {
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxSpark2, worldPos, kira, 0.62f);
                        PushBurst(BurstKind.PropArmAlly, worldPos, casterFwd, 0.40f);
                        ribbons?.EmitBurstSparks(
                            worldPos + Vector3.up * 0.72f,
                            Vector3.up,
                            count: 7,
                            speedMin: 1.5f,
                            speedMax: 3.4f,
                            spread: 0.85f,
                            width: 0.08f,
                            length: 0.24f,
                            lifeMin: 0.18f,
                            lifeMax: 0.30f,
                            primary: KiraWorldVfx.HdrMagenta,
                            secondary: KiraWorldVfx.HdrBrightGold,
                            contrast: KiraWorldVfx.InkPlum,
                            gravity: 2.0f);
                    }
                    else if (ownUnit != null && kira != null && cuePosVisible)
                    {
                        if (kira.HasTalent(KiraTalents.AlreadyTouched)
                            && (world == null || !world.HasTrueSightAtPoint(ev.Position, ownUnit.Team)))
                            return true;
                        float revealRadius = KiraQ.Of(kira)?.PropRevealRadius ?? 250f;
                        if (System.Numerics.Vector2.DistanceSquared(ownUnit.Position, ev.Position) <= revealRadius * revealRadius)
                        {
                            KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxSpark2, worldPos, kira, 0.34f, pitchScale: 1.24f);
                            PushBurst(BurstKind.PropArmSubtle, worldPos, casterFwd, 0.24f);
                        }
                    }
                    return true;
                }

                case KiraCue.AllyBombPlant:
                {
                    var world = owner?.boundClient?.World;
                    var ownUnit = world != null && owner.boundClient != null ? world.GetUnit(owner.boundClient.OwnUnitId) : null;
                    bool isAlly = ownUnit != null && kira != null && ownUnit.Team == kira.Team;
                    bool isSpectator = ownUnit == null && cuePosVisible;
                    if (isAlly || isSpectator)
                    {
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxSpark2, worldPos, kira, 0.68f, pitchScale: 1.06f);
                        PushBurst(BurstKind.PropArmAlly, worldPos, casterFwd, 0.42f);
                        KiraWorldVfx.FlashLight(worldPos + Vector3.up * 0.9f, new Color(0.95f, 0.36f, 0.92f), 5.0f, 3.8f, 0.14f);
                    }
                    return true;
                }

                case KiraCue.TouchWhiff:
                {
                    if (cuePosVisible)
                    {
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxStandSwing1, worldPos, kira, 0.48f, pitchScale: 1.10f);
                        var fwd = ResolveStandOrCasterForward(owner, kira, casterFwd);
                        PushBurst(BurstKind.TouchWhiff, worldPos, fwd, 0.22f);
                    }
                    return true;
                }

                default:
                    return false;
            }
        }

        public void DrawHeroLate(UnitViews owner, UnitViews.Entry e, Simulation world, Unit kira, Unit ownUnit, float dt, bool paused)
        {
            if (world == null || kira == null) return;

            float stepDt = paused ? 0f : dt;
            ambientPhase += stepDt;
            KiraWorldVfx.EnsureSharedAssets();

            StepKillerQueenLungeRibbon(owner, world, kira, ownUnit);
            StepAndDrawBursts(stepDt);
            DrawPrimedContactBombs(owner, world, kira, ownUnit);
        }

        void TryPlayCommandPoseIfStanding(UnitViews.Entry e, Unit kira)
        {
            if (e?.Animation == null || kira == null || !kira.IsAlive) return;
            if (kira.MoveTarget.HasValue || kira.Dash != null || kira.Knockback != null || Simulation.IsEffectivelyStunned(kira))
                return;

            string clip = KiraLoadoutView.ResolveExactClip(e.Animation, "attack_alternate_1", "coin_toss", "attack_1");
            if (clip == null) return;

            commandPoseRemaining = CommandPoseDuration;
            e.ActionBaseRate = CommandPoseRate;
            e.ActionRemaining = CommandPoseDuration;
            e.PlayOutRate = 1.25f;
            UnitViews.PlayFromStart(e, clip, CommandPoseRate * kira.TimeScale, kira.TimeScale, fadeOverride: 0.06f);
        }

        Vector3 ResolveStandOrCasterForward(UnitViews owner, Unit kira, Vector3 fallbackFwd)
        {
            var world = owner?.boundClient?.World;
            if (world != null && KiraStandController.Of(kira)?.GetActiveStand(world) is Unit stand && stand.IsAlive)
            {
                Transform standTr = (uint)stand.Id < (uint)owner.entries.Count ? owner.entries[stand.Id]?.Transform : null;
                return KiraLoadoutView.ResolveFlatForward(stand, standTr);
            }
            return fallbackFwd.sqrMagnitude > 1e-4f ? fallbackFwd.normalized : Vector3.forward;
        }

        void StepKillerQueenLungeRibbon(UnitViews owner, Simulation world, Unit kira, Unit ownUnit)
        {
            var ctrl = KiraStandController.Of(kira);
            var stand = ctrl?.GetActiveStand(world);
            var standCore = stand != null && stand.IsAlive ? KiraStandCore.Of(stand) : null;
            bool lunging = standCore != null && standCore.Action == KiraStandAction.TouchStrike
                && (stand.Dash != null || standCore.ActionRemaining > 0.06f)
                && UnitViews.IsUnitVisibleInView(world, stand, ownUnit);

            UnitViews.Entry standEntry = stand != null && owner != null && (uint)stand.Id < (uint)owner.entries.Count
                ? owner.entries[stand.Id]
                : null;
            if (standEntry != null && standEntry.HiddenByFog) lunging = false;

            if (!lunging)
            {
                if (wasLunging)
                {
                    wasLunging = false;
                    ribbons?.Detach(LungeRibbonTag);
                }
                return;
            }

            wasLunging = true;
            Vector3 standPos = standEntry?.Transform != null ? standEntry.Transform.position : WorldScale.ToWorld(stand.Position);
            Vector3 fwd = KiraLoadoutView.ResolveFlatForward(stand, standEntry?.Transform);
            Vector3 handPos = KiraWorldVfx.ResolveRightHandPos(standEntry, stand, fwd);

            ribbons?.PushPoint(
                LungeRibbonTag,
                Vector3.Lerp(standPos + Vector3.up * 1.15f, handPos, 0.55f),
                KiraRibbonStyle.StandMagenta,
                halfWidth: 0.36f,
                nodeLife: 0.22f,
                tint: Color.white,
                cover: 0.86f,
                boost: 1.32f,
                minStep: 0.08f);

            // Charged golden-pink palm glint on Killer Queen's outstretched striking hand!
            Color palmCol = Color.Lerp(KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrMagenta, 0.35f);
            palmCol.a = 0.94f;
            KiraWorldVfx.DrawGlint(handPos, 0.64f, palmCol, roll: ambientPhase * 220f, cover: 0.52f, contrast: KiraWorldVfx.InkPlum);
        }

        void PushBurst(BurstKind kind, Vector3 pos, Vector3 forward, float duration)
        {
            if (bursts.Count >= 10) bursts.RemoveAt(0);
            bursts.Add(new ActiveBurst
            {
                Kind = kind,
                Position = pos,
                Forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward,
                Elapsed = 0f,
                Duration = Mathf.Max(0.12f, duration),
            });
        }

        void StepAndDrawBursts(float dt)
        {
            if (bursts.Count == 0) return;

            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                var b = bursts[i];
                b.Elapsed += dt;
                if (b.Elapsed >= b.Duration)
                {
                    bursts.RemoveAt(i);
                    continue;
                }
                bursts[i] = b;

                float t = Mathf.Clamp01(b.Elapsed / b.Duration);
                float inv = 1f - t;
                float easeOut = 1f - inv * inv;
                Vector3 center = b.Position + Vector3.up * 1.08f;
                Quaternion camRot = KiraWorldVfx.CameraRotation;

                switch (b.Kind)
                {
                    case BurstKind.LungeStart:
                    {
                        Color plumeCol = new Color(1.0f, 0.68f, 0.96f, inv * 0.62f);
                        KiraWorldVfx.DrawSwipePlume(center, camRot * Quaternion.Euler(0f, 0f, -18f), Vector3.one * Mathf.Lerp(0.75f, 1.35f, easeOut), plumeCol);
                        break;
                    }

                    case BurstKind.TouchPlant:
                    {
                        // Visceral First Bomb palm brand: sharp glint + brief crisp Killer Queen skull stamp (zero neon rings!).
                        Color gold = KiraWorldVfx.HdrBrightGold;
                        gold.a = inv * 0.94f;
                        KiraWorldVfx.DrawGlint(center, Mathf.Lerp(1.45f, 0.32f, t), gold, roll: -30f + t * 50f, cover: 0.52f, contrast: KiraWorldVfx.InkPlum);

                        if (t < 0.72f)
                        {
                            float stampAlpha = Mathf.Sin(Mathf.Clamp01(t / 0.72f) * Mathf.PI);
                            Color stampCol = Color.Lerp(new Color(1.22f, 1.16f, 1.04f, 1f), new Color(1.18f, 0.88f, 1.04f, 1f), t * 0.55f);
                            stampCol.a = stampAlpha * 0.98f;
                            Vector3 stampPos = center + KiraWorldVfx.ResolveCameraPullDir(center) * 0.55f;
                            KiraWorldVfx.DrawGlowingBombMark(
                                stampPos,
                                camRot,
                                Mathf.Lerp(0.62f, 1.00f, easeOut),
                                stampCol,
                                KiraWorldVfx.HdrBrightGold,
                                KiraWorldVfx.HdrMagenta,
                                pulse: 1f - t,
                                phase: ambientPhase + t * 4f,
                                auraScale: 1.58f,
                                rimGlowStrength: 0.82f);
                        }
                        break;
                    }

                    case BurstKind.BubbleKick:
                    {
                        Color cyan = KiraWorldVfx.HdrBubbleCyan;
                        cyan.a = inv * 0.90f;
                        KiraWorldVfx.DrawGlint(center + b.Forward * 0.25f, 1.35f * inv, cyan, roll: 18f, cover: 0.45f, contrast: KiraWorldVfx.InkIndigo);
                        break;
                    }

                    case BurstKind.PropArmAlly:
                    {
                        Vector3 propAnchor = b.Position + Vector3.up * Mathf.Lerp(1.30f, 1.90f, easeOut);
                        Vector3 toCam = KiraWorldVfx.ResolveCameraPullDir(propAnchor);
                        float glintScale = 1.35f * Mathf.Sin(Mathf.PI * t);
                        KiraWorldVfx.DrawGlint(propAnchor + toCam * 0.55f, glintScale, KiraWorldVfx.HdrBrightGold, roll: 20f + 50f * t, cover: 0.52f, contrast: KiraWorldVfx.InkPlum);
                        if (t < 0.85f)
                        {
                            float stampAlpha = Mathf.Sin(Mathf.Clamp01(t / 0.85f) * Mathf.PI);
                            KiraWorldVfx.DrawGlowingBombMark(
                                propAnchor + toCam * 0.60f,
                                camRot,
                                Mathf.Lerp(0.62f, 0.98f, easeOut),
                                new Color(1.18f, 1.12f, 0.98f, stampAlpha * 0.98f),
                                KiraWorldVfx.HdrBrightGold,
                                KiraWorldVfx.HdrMagenta,
                                pulse: 1f - t,
                                phase: ambientPhase + t * 3f,
                                auraScale: 1.60f,
                                rimGlowStrength: 0.82f);
                        }
                        break;
                    }

                    case BurstKind.PropArmSubtle:
                    {
                        KiraWorldVfx.DrawGlint(b.Position + Vector3.up * 0.68f, 0.92f * Mathf.Sin(Mathf.PI * t), KiraWorldVfx.HdrBrightGold, roll: 20f + 45f * t, cover: 0.50f, contrast: KiraWorldVfx.InkPlum);
                        break;
                    }

                    case BurstKind.TouchWhiff:
                    {
                        Color plumeCol = new Color(1.0f, 0.72f, 0.96f, inv * 0.55f);
                        KiraWorldVfx.DrawSwipePlume(center + b.Forward * (0.42f * easeOut), camRot * Quaternion.Euler(0f, 0f, -15f), Vector3.one * Mathf.Lerp(0.75f, 1.25f, easeOut), plumeCol);
                        break;
                    }
                }
            }
        }

        void DrawPrimedContactBombs(UnitViews owner, Simulation world, Unit kira, Unit ownUnit)
        {
            Quaternion camRot = KiraWorldVfx.CameraRotation;
            Vector3 camRight = camRot * Vector3.right;
            Vector3 camUp = camRot * Vector3.up;

            int unitCount = world.Units.Count;
            for (int i = 0; i < unitCount; i++)
            {
                var victim = world.Units[i];
                if (victim == null || !victim.IsAlive || victim.IsHiddenFromMap)
                    continue;

                KiraContactBombModifier bomb = null;
                var mods = victim.Modifiers;
                for (int m = 0; m < mods.Count; m++)
                {
                    if (mods[m] is KiraContactBombModifier cb && cb.Caster == kira)
                    {
                        bomb = cb;
                        break;
                    }
                }
                if (bomb == null) continue;

                if (!UnitViews.IsUnitVisibleInView(world, victim, victim, ownUnit))
                    continue;

                UnitViews.Entry victimEntry = owner != null && (uint)victim.Id < (uint)owner.entries.Count ? owner.entries[victim.Id] : null;
                if (victimEntry != null && victimEntry.HiddenByFog)
                    continue;

                Vector3 victimPos = victimEntry?.Transform != null
                    ? victimEntry.Transform.position
                    : WorldScale.ToWorld(victim.Position);

                int stacks = Mathf.Clamp(bomb.Stacks, 1, KiraContactBombModifier.MaxStacks);
                bool maxStacks = stacks >= KiraContactBombModifier.MaxStacks;
                float endFade = Mathf.Clamp01(bomb.Remaining / 0.25f);
                float pulseSpeed = 4.5f + stacks * 1.4f;
                float pulse = 0.5f + 0.5f * Mathf.Sin(ambientPhase * pulseSpeed + victim.Id * 0.7f);

                // Luminous Killer Queen cat-eared skull bomb mark anchored clearly on the victim's torso without obscuring the hero.
                Vector3 anchorBase = victimPos + Vector3.up * 1.16f;
                Vector3 toCam = KiraWorldVfx.ResolveCameraPullDir(anchorBase);
                Vector3 center = anchorBase + toCam * 0.72f;
                Color skullTint = maxStacks
                    ? Color.Lerp(new Color(1.16f, 1.00f, 0.90f, 1f), new Color(1.32f, 0.82f, 0.72f, 1f), 0.35f + 0.50f * pulse)
                    : Color.Lerp(new Color(1.06f, 1.02f, 0.96f, 1f), new Color(1.20f, 1.14f, 1.00f, 1f), pulse);
                skullTint.a = (0.95f + 0.05f * pulse) * endFade;
                float skullSize = (0.76f + stacks * 0.05f) * (0.96f + 0.08f * pulse);
                Color glowInner = maxStacks
                    ? Color.Lerp(KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrCrimson, 0.30f + 0.35f * pulse)
                    : Color.Lerp(KiraWorldVfx.HdrGold, KiraWorldVfx.HdrBrightGold, pulse);
                Color glowOuter = maxStacks ? KiraWorldVfx.HdrCrimson : KiraWorldVfx.HdrMagenta;
                KiraWorldVfx.DrawGlowingBombMark(
                    center,
                    camRot,
                    skullSize,
                    skullTint,
                    glowInner,
                    glowOuter,
                    pulse,
                    ambientPhase + victim.Id * 0.7f,
                    urgency: maxStacks ? 1f : (stacks > 1 ? 0.35f : 0f),
                    auraScale: maxStacks ? 1.66f : 1.58f,
                    rimGlowStrength: maxStacks ? 0.90f : (0.76f + stacks * 0.05f));

                // Orbiting radiant diamond bomb-charge pips around the Killer Queen skull (1..3 stacks)!
                float orbitSpeed = 2.6f + stacks * 0.9f;
                float orbitRadius = skullSize * 0.56f;
                for (int n = 0; n < stacks; n++)
                {
                    float ang = ambientPhase * orbitSpeed + n * (Mathf.PI * 2f / stacks);
                    Vector3 pipPos = center + (camRight * Mathf.Cos(ang) + camUp * Mathf.Sin(ang)) * orbitRadius + toCam * 0.04f;
                    Color pipCol = maxStacks
                        ? ((n & 1) == 0 ? KiraWorldVfx.HdrBrightGold : KiraWorldVfx.HdrCrimson)
                        : ((n & 1) == 0 ? KiraWorldVfx.HdrBrightGold : KiraWorldVfx.HdrMagenta);
                    pipCol.a = endFade * 0.98f;
                    KiraWorldVfx.DrawGlint(pipPos, 0.36f + 0.08f * pulse, pipCol, roll: ang * Mathf.Rad2Deg, cover: 0.62f, contrast: KiraWorldVfx.InkPlum);
                }
            }
        }
    }
}
