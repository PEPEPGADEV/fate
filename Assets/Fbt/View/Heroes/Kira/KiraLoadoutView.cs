using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    internal enum KiraViewRole : byte
    {
        Hero = 0,
        Stand = 1,
        SheerHeartAttack = 2,
    }

    /// <summary>
    /// Modular loadout coordinator for Yoshikage Kira (<see cref="Loadouts.Kira"/>),
    /// Killer Queen (<see cref="Loadouts.KiraStand"/>), and Sheer Heart Attack (<see cref="Loadouts.SheerHeartAttack"/>).
    /// Dispatches per-ability presentation cleanly to <c>KiraQView..KiraComboView</c> and drives shared
    /// 3D volumetric ASBR explosions (<see cref="KiraExplosionVfx"/>).
    /// </summary>
    internal sealed class KiraLoadoutView : UnitViews.IUnitLoadoutView
    {
        static readonly Color KiraProxyTint = new Color(0.86f, 0.74f, 0.98f, 1f);
        static readonly Color KillerQueenAuraTint = new Color(1.00f, 0.93f, 0.98f, 1f);
        static readonly Color ShaProxyTint = new Color(0.24f, 0.48f, 0.86f, 1f);

        readonly KiraViewRole configuredRole;
        readonly BrunoKatakanaVfx katakana;
        readonly KiraRibbonSystem ribbons;
        readonly KiraExplosionVfx explosions;
        readonly KiraQView qView;
        readonly KiraWView wView;
        readonly KiraEView eView;
        readonly KiraDView dView;
        readonly KiraFView fView;
        readonly KiraRView rView;
        readonly KiraTView tView;
        readonly KiraComboView comboView;
        readonly IKiraAbilityView[] abilityViews;

        KiraStandAction lastStandAction;
        long lastSeenAttackTick = -1;
        int attackCycle;
        int standHitCycle;
        int lastSwingIdx = -1;
        int lastVoiceIdx = -1;
        float hoverPhase;
        float lungeOffset;
        float pitchDeg;
        float bubbleReleaseElapsed;
        float lastBubbleCoreRemaining;
        bool bellyHatchOpen;

        public bool PreserveAcrossModelSwap => configuredRole == KiraViewRole.Hero;
        public bool IsComboMusicActive => comboView != null && comboView.IsComboMusicActive;
        internal BrunoKatakanaVfx Katakana => katakana;
        internal KiraRibbonSystem Ribbons => ribbons;
        internal KiraExplosionVfx Explosions => explosions;
        internal KiraFView FView => fView;
        internal readonly KiraAudioBank.VoiceChannel Voice = new KiraAudioBank.VoiceChannel();

        public KiraLoadoutView(KiraViewRole role = KiraViewRole.Hero)
        {
            configuredRole = role;
            if (role == KiraViewRole.Hero)
            {
                katakana = new BrunoKatakanaVfx();
                ribbons = new KiraRibbonSystem();
                explosions = new KiraExplosionVfx();
                qView = new KiraQView(explosions, katakana, ribbons);
                wView = new KiraWView(katakana, ribbons);
                eView = new KiraEView(katakana, ribbons);
                dView = new KiraDView(explosions, katakana, ribbons);
                fView = new KiraFView(explosions, katakana, ribbons);
                rView = new KiraRView(explosions, katakana, ribbons);
                tView = new KiraTView(explosions, katakana, ribbons);
                comboView = new KiraComboView(explosions, katakana, ribbons);
                abilityViews = new IKiraAbilityView[] { qView, wView, eView, dView, fView, rView, tView, comboView };
            }
        }

        KiraViewRole RoleOf(Unit unit)
        {
            if (unit != null)
            {
                if (unit.Loadout == Loadouts.KiraStand) return KiraViewRole.Stand;
                if (unit.Loadout == Loadouts.SheerHeartAttack) return KiraViewRole.SheerHeartAttack;
                if (unit.Loadout == Loadouts.Kira) return KiraViewRole.Hero;
            }
            return configuredRole;
        }

        public void MarkSeen(Simulation drawnWorld, Unit unit, UnitViews.Entry e, bool resetActive)
        {
            comboView?.OnMarkSeen(unit, e, resetActive);
            if (!resetActive) return;
            Voice.Clear(e?.VoiceAudio);
            lastStandAction = KiraStandAction.Idle;
            lastSeenAttackTick = e != null ? e.SeenAttackTick : -1;
            attackCycle = 0;
            standHitCycle = 0;
            hoverPhase = 0f;
            lungeOffset = 0f;
            pitchDeg = 0f;
            bubbleReleaseElapsed = 0f;
            lastBubbleCoreRemaining = 0f;
            if (bellyHatchOpen)
            {
                KiraWorldVfx.SetBellyHatchOpen(e, false);
                bellyHatchOpen = false;
            }
            explosions?.Clear();
            katakana?.Clear();
            ribbons?.Clear();
            if (abilityViews != null)
                for (int i = 0; i < abilityViews.Length; i++)
                    abilityViews[i].Clear();
        }

        public void Cleanup(UnitViews owner, UnitViews.Entry e, int entryIndex, bool dropTimed)
        {
            if (e?.Transform != null)
                e.Transform.localScale = Vector3.one;
            comboView?.OnCleanup(e, entryIndex);
            Voice.Clear(e?.VoiceAudio);
            lastStandAction = KiraStandAction.Idle;
            lastSeenAttackTick = -1;
            attackCycle = 0;
            standHitCycle = 0;
            hoverPhase = 0f;
            lungeOffset = 0f;
            pitchDeg = 0f;
            bubbleReleaseElapsed = 0f;
            lastBubbleCoreRemaining = 0f;
            if (bellyHatchOpen)
            {
                KiraWorldVfx.SetBellyHatchOpen(e, false);
                bellyHatchOpen = false;
            }
            if (abilityViews != null)
                for (int i = 0; i < abilityViews.Length; i++)
                    abilityViews[i].Dispose();
            explosions?.Dispose();
            ribbons?.Dispose();
            katakana?.Dispose();
        }

        public GameObject ResolveModelPrefab(UnitViews owner, Simulation world, Unit unit)
        {
            if (owner == null || unit == null || RoleOf(unit) != KiraViewRole.Hero)
                return null;
            return unit.HasItem(ItemId.KiraRelic) ? owner.ResolveKiraKosakuModel() : null;
        }

        public void OnModelSwapped(UnitViews owner, UnitViews.Entry prev, UnitViews.Entry next)
        {
            if (prev?.VoiceAudio != null && next?.VoiceAudio != null && prev.VoiceAudio.isPlaying)
                Voice.Clear(prev.VoiceAudio);
            if (next?.Transform != null && RoleOf(next.CurrentUnit) == KiraViewRole.Hero)
            {
                Vector3 pos = next.Transform.position + Vector3.up * 1.0f;
                ribbons?.EmitBurstSparks(
                    pos, Vector3.up, 14, 1.8f, 4.6f, 0.9f,
                    0.08f, 0.28f, 0.24f, 0.42f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrViolet, KiraWorldVfx.InkPlum, gravity: 1.8f);
            }
        }

        public void OnPauseChanged(UnitViews owner, UnitViews.Entry e, bool paused) =>
            comboView?.OnPauseChanged(e, paused);

        public bool SnapsTurn(Unit unit)
        {
            var role = RoleOf(unit);
            if (role != KiraViewRole.Hero) return true;
            return unit != null && (unit.Dash != null || KiraR.Of(unit)?.IsBarraging == true);
        }

        public bool TryGetDissolveVisual(Unit unit, out float alphaScale, out Color tint)
        {
            var role = RoleOf(unit);
            switch (role)
            {
                case KiraViewRole.Stand:
                {
                    var core = KiraStandCore.Of(unit);
                    float a = 0.92f;
                    if (core != null && core.Action == KiraStandAction.Returning)
                        a = 0.56f;
                    alphaScale = a;
                    tint = KillerQueenAuraTint;
                    return true;
                }
                case KiraViewRole.SheerHeartAttack:
                {
                    if (!UnitViews.HasDedicatedKiraPrefab(Loadouts.SheerHeartAttack))
                    {
                        alphaScale = 1f;
                        tint = ShaProxyTint;
                        return true;
                    }
                    alphaScale = 1f;
                    tint = Color.white;
                    return false;
                }
                default:
                {
                    if (!UnitViews.HasDedicatedKiraPrefab(Loadouts.Kira))
                    {
                        alphaScale = 1f;
                        tint = KiraProxyTint;
                        return true;
                    }
                    alphaScale = 1f;
                    tint = Color.white;
                    return false;
                }
            }
        }

        public bool TryGetComboProtectedStyle(Unit unit, out Color fill, out Color rim, out float rimPower)
        {
            if (RoleOf(unit) == KiraViewRole.Hero && KiraCombo.Of(unit) is KiraCombo g && g.Stage == KiraBtdStage.Cinematic)
            {
                float pulse = 0.86f + 0.14f * Mathf.Sin(Time.time * 9.5f);
                fill = new Color(0.96f, 0.72f, 0.24f, 0.08f * pulse);
                rim = new Color(1.00f, 0.86f, 0.34f, 0.94f * pulse);
                rimPower = 2.1f;
                return true;
            }
            fill = rim = default;
            rimPower = 0f;
            return false;
        }

        public bool TryGetActiveStatusStyle(Unit unit, out Color fill, out Color rim, out float rimPower)
        {
            var role = RoleOf(unit);
            if (role == KiraViewRole.Hero)
            {
                if (comboView != null && comboView.TryGetRewindStatusStyle(out fill, out rim, out rimPower))
                    return true;
                var g = KiraCombo.Of(unit);
                if (g != null && g.Stage == KiraBtdStage.FateLoop)
                {
                    float pulse = 0.86f + 0.14f * Mathf.Sin(Time.time * 7.5f);
                    fill = new Color(0.88f, 0.36f, 0.92f, 0.05f * pulse);
                    rim = new Color(1.00f, 0.84f, 0.32f, 0.86f * pulse);
                    rimPower = 2.3f;
                    return true;
                }
                if (KiraT.Of(unit)?.IsJuggling == true || KiraR.Of(unit)?.IsBarraging == true)
                {
                    fill = new Color(0.92f, 0.36f, 0.86f, 0.05f);
                    rim = new Color(1.00f, 0.56f, 0.88f, 0.82f);
                    rimPower = 2.2f;
                    return true;
                }
            }
            else if (role == KiraViewRole.Stand)
            {
                float pulse = 0.88f + 0.12f * Mathf.Sin(Time.time * 5.2f);
                fill = new Color(0.98f, 0.48f, 0.86f, 0.04f * pulse);
                rim = new Color(1.00f, 0.76f, 0.92f, 0.78f * pulse);
                rimPower = 2.3f;
                return true;
            }
            else if (role == KiraViewRole.SheerHeartAttack)
            {
                fill = new Color(0.24f, 0.54f, 0.98f, 0.04f);
                rim = new Color(1.00f, 0.78f, 0.28f, 0.78f);
                rimPower = 2.2f;
                return true;
            }

            fill = rim = default;
            rimPower = 0f;
            return false;
        }

        public bool TryResolveBasicAttackAnim(Unit unit, Animation anim, bool toggle, out string clip, out float rate, out float duration)
        {
            int step = attackCycle % 3;
            attackCycle = (attackCycle + 1) % 3;
            bool isStand = RoleOf(unit) == KiraViewRole.Stand;

            string want = step == 0 ? "attack_1" : (step == 1 ? "attack_2" : "attack_3");
            clip = ResolveExactClip(anim, want) ?? ResolveExactClip(anim, "attack_1");
            if (clip == null)
            {
                rate = 1.20f;
                duration = 0.56f;
                return false;
            }

            // Calibrated to actual ASBR clip lengths (kira_stand: 0.37 / 0.53 / 0.87s; kira: 0.37 / 0.63 / 0.87s)
            // so the strike extension lands cleanly on Simulation.HeroAttackPoint without awkward slow-mo or rushed snaps.
            float clipLen = anim[clip] != null ? anim[clip].length : 0.60f;
            if (isStand)
            {
                rate = step switch
                {
                    0 => 0.96f, // 11-frame crisp jab
                    1 => 1.08f, // 16-frame snappy cross/chop
                    _ => 1.24f, // 26-frame heavy palm/kick follow-through
                };
            }
            else
            {
                rate = step switch
                {
                    0 => 1.00f,
                    1 => 1.18f,
                    _ => 1.26f,
                };
            }
            duration = Mathf.Clamp(clipLen / rate, 0.36f, 0.86f);
            return true;
        }

        public void OnAttackStart(UnitViews owner, Unit unit, int variant, float pace)
        {
            if (owner == null || unit == null || (uint)unit.Id >= (uint)owner.entries.Count) return;
            var e = owner.entries[unit.Id];
            if (e == null || e.HiddenByFog) return;

            var role = RoleOf(unit);
            if (role == KiraViewRole.Stand)
            {
                // Play crisp Stand swing whoosh on swing start (real punch impact plays on KiraCue.StandBasicHit!).
                KiraAudioBank.PlaySfx(e, UnitViews.PickRandomNoRepeat(KiraAudioBank.BasicSwingSfx, ref lastSwingIdx), 0.78f);
                lungeOffset = 0.22f;
                return;
            }
            if (role == KiraViewRole.Hero)
            {
                KiraAudioBank.PlaySfx(e, UnitViews.PickRandomNoRepeat(KiraAudioBank.BasicSwingSfx, ref lastSwingIdx), 0.72f);
                if (attackCycle == 0)
                    KiraAudioBank.PlayVoice(e, UnitViews.PickRandomNoRepeat(KiraAudioBank.BasicAttackVoices, ref lastVoiceIdx), KiraAudioBank.DefaultVoiceVolume * 0.85f);
            }
        }

        public bool StepHeroView(
            UnitViews owner, UnitViews.Entry e, int entryIndex,
            Simulation drawnWorld, Unit unit, bool hidden, bool ownHeroUnit, Unit ownUnit, float unitSpeed)
        {
            if (e == null || unit == null) return false;
            var role = RoleOf(unit);
            bool paused = drawnWorld != null && drawnWorld.Paused;
            float dt = !paused ? Mathf.Min(Time.deltaTime, 0.1f) * Mathf.Max(0f, unit.TimeScale) : 0f;
            hoverPhase += dt;
            if (dt > 0f)
                lungeOffset = Mathf.MoveTowards(lungeOffset, 0f, dt * 2.1f);

            ApplyProxyRigScale(e, role);

            if (role == KiraViewRole.Stand)
                return StepKillerQueenStand(e, drawnWorld, unit, hidden, dt);

            if (role == KiraViewRole.SheerHeartAttack)
            {
                if (hidden || !unit.IsAlive)
                    Voice.Clear(e.VoiceAudio);
                else
                    Voice.Step(e.VoiceAudio, dt);
                var ownerHero = ResolveHeroView(owner, drawnWorld, unit);
                return ownerHero?.fView != null
                    ? ownerHero.fView.StepShaUnit(owner, e, drawnWorld, unit, hidden, dt)
                    : (unit.IsAlive && !hidden);
            }

            if (hidden || !unit.IsAlive)
                Voice.Clear(e.VoiceAudio);
            else
                Voice.Step(e.VoiceAudio, dt);

            bool holdsAnim = false;
            if (abilityViews != null)
            {
                for (int i = 0; i < abilityViews.Length; i++)
                {
                    if (abilityViews[i].StepHero(owner, e, drawnWorld, unit, hidden, dt))
                        holdsAnim = true;
                }
            }
            return holdsAnim;
        }

        public void OnLateUpdate(UnitViews owner, UnitViews.Entry e, int entryIndex)
        {
            if (e == null || e.Transform == null || e.CurrentUnit == null) return;
            var unit = e.CurrentUnit;
            var role = RoleOf(unit);
            var world = owner?.boundClient?.World;
            var ownUnit = world != null && owner.boundClient != null ? world.GetUnit(owner.boundClient.OwnUnitId) : null;
            bool paused = world != null && world.Paused;

            if (role == KiraViewRole.Stand && unit.IsAlive && !e.HiddenByFog)
            {
                float bob = 0.14f + 0.06f * Mathf.Sin(hoverPhase * 3.5f);
                var fwd = ResolveFlatForward(unit, e.Transform);
                e.Transform.position += Vector3.up * bob + fwd * lungeOffset;
                if (Mathf.Abs(pitchDeg) > 0.1f)
                    e.Transform.rotation = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(pitchDeg, 0f, 0f);

                if (bellyHatchOpen)
                {
                    KiraWorldVfx.EnsureSharedAssets();
                    float u = Mathf.Clamp01(bubbleReleaseElapsed / 0.79f);
                    float popIn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.20f, u));
                    float popOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.70f, 0.84f, u));
                    float pop = Mathf.Clamp01(popIn * popOut);
                    if (pop > 0.02f)
                    {
                        float puffBounce = Mathf.Sin(Mathf.Clamp01((u - 0.18f) / 0.24f) * Mathf.PI) * 0.032f;
                        Vector3 bellyPos = KiraWorldVfx.ResolveBellyPos(e, unit, fwd) + fwd * (0.015f + 0.045f * pop + puffBounce);
                        Quaternion catRot = Quaternion.Slerp(Quaternion.LookRotation(-fwd, Vector3.up), KiraWorldVfx.CameraRotation, 0.50f);
                        float catSize = Mathf.Lerp(0.11f, 0.22f, pop) + puffBounce * 0.30f;
                        Color catTint = new Color(0.92f, 0.95f, 0.94f, Mathf.Clamp01(pop * 1.15f));
                        KiraWorldVfx.DrawStrayCat(bellyPos, catRot, catSize, catTint);
                    }
                }
            }
            else if (role == KiraViewRole.SheerHeartAttack && unit.IsAlive)
            {
                var ownerHero = ResolveHeroView(owner, world, unit);
                ownerHero?.fView?.DrawShaLate(owner, world, unit, ownUnit, e.HiddenByFog, hoverPhase);
            }
            else if (role == KiraViewRole.Hero && abilityViews != null)
            {
                KiraWorldVfx.EnsureSharedAssets();
                float dt = Mathf.Min(Time.deltaTime, 0.1f) * Mathf.Max(0.1f, unit.TimeScale);
                float stepDt = paused ? 0f : dt;
                for (int i = 0; i < abilityViews.Length; i++)
                    abilityViews[i].DrawHeroLate(owner, e, world, unit, ownUnit, dt, paused);
                explosions?.StepAndDraw(stepDt, paused);
                ribbons?.StepAndDraw(stepDt, hoverPhase);
                katakana?.Step(stepDt);
                KiraWorldVfx.StepLights(stepDt);
            }
        }

        public void OnCastStart(UnitViews owner, UnitViews.Entry e, Unit unit, int abilityIndex, bool hidden)
        {
            if (hidden || unit == null || e == null) return;
            if ((uint)abilityIndex >= (uint)unit.Abilities.Count) return;
            var ability = unit.Abilities[abilityIndex];
            if (abilityViews == null) return;
            for (int i = 0; i < abilityViews.Length; i++)
                abilityViews[i].OnCastStart(owner, e, unit, ability, hidden);
        }

        public void OnAbilityCue(UnitViews owner, UnitViews.Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (unit == null) return;
            var world = owner?.boundClient?.World;
            var ownUnit = world != null && owner.boundClient != null ? world.GetUnit(owner.boundClient.OwnUnitId) : null;
            var heroView = ResolveHeroView(owner, world, unit);
            if (heroView == null) return;

            bool cuePosVisible = !FogOfWarView.IsActive || FogOfWarView.SampleSmoothVisibility(ev.Position) > 0.03f
                || (ownUnit != null && ownUnit.Team == unit.Team);
            var worldPos = WorldScale.ToWorld(ev.Position);
            var casterFwd = ResolveFlatForward(unit, e?.Transform);

            if (ev.SecondaryId == KiraCue.StandSummon)
            {
                if (!hidden)
                {
                    KiraAudioBank.PlaySfx(e, KiraAudioBank.SfxStandAppear, 0.88f);
                    heroView.katakana?.SpawnMenacingAura(worldPos, radius: 0.78f, count: 2, scale: 0.90f,
                        paletteOverride: BrunoKatakanaVfx.Palette.MenacingPurple);
                    heroView.ribbons?.EmitBurstSparks(
                        worldPos + Vector3.up * 1.15f, Vector3.up, 8, 1.4f, 3.2f, 0.9f,
                        0.08f, 0.28f, 0.20f, 0.36f, KiraWorldVfx.HdrMagenta, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.InkPlum, gravity: 1.5f);
                }
                return;
            }
            if (ev.SecondaryId == KiraCue.StandBasicHit)
            {
                if (cuePosVisible)
                {
                    int idx = heroView.standHitCycle % KiraAudioBank.StandHitSfx.Length;
                    heroView.standHitCycle++;
                    float pitch = 0.96f + idx * 0.04f;
                    KiraAudioBank.PlayPositional(owner, KiraAudioBank.StandHitSfx[idx], worldPos, unit, 0.88f + idx * 0.04f, pitchScale: pitch);

                    Vector3 hitPos = worldPos + Vector3.up * 1.04f;
                    float roll = (idx % 2 == 0) ? -28f : 30f;
                    heroView.explosions?.SpawnStandSlash(hitPos, casterFwd, scale: 1.42f + idx * 0.16f, duration: 0.18f, rollDeg: roll, goldTint: idx == 2);
                    heroView.ribbons?.EmitBurstSparks(
                        hitPos, casterFwd, 8 + idx * 2, 2.8f, 6.2f, 0.82f,
                        0.085f, 0.30f, 0.12f, 0.24f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrMagenta, KiraWorldVfx.InkPlum, gravity: 4.5f);
                    KiraWorldVfx.FlashLight(hitPos, new Color(1.0f, 0.56f, 0.88f), 5.5f + idx * 1.2f, 4.2f, 0.10f);
                }
                return;
            }

            if (heroView.abilityViews != null)
            {
                for (int i = 0; i < heroView.abilityViews.Length; i++)
                {
                    if (heroView.abilityViews[i].OnCue(owner, e, unit, in ev, own, hidden, cuePosVisible, worldPos, casterFwd))
                        break;
                }
            }
        }

        bool StepKillerQueenStand(UnitViews.Entry e, Simulation world, Unit stand, bool hidden, float dt)
        {
            if (!stand.IsAlive)
            {
                lastStandAction = KiraStandAction.Idle;
                lastSeenAttackTick = e.SeenAttackTick;
                pitchDeg = 0f;
                lungeOffset = 0f;
                bubbleReleaseElapsed = 0f;
                lastBubbleCoreRemaining = 0f;
                if (bellyHatchOpen)
                {
                    KiraWorldVfx.SetBellyHatchOpen(e, false);
                    bellyHatchOpen = false;
                }
                return false;
            }
            if (hidden || e.Animation == null)
            {
                lastSeenAttackTick = e.SeenAttackTick;
                var hiddenCore = KiraStandCore.Of(stand);
                lastStandAction = hiddenCore != null ? hiddenCore.Action : KiraStandAction.Idle;
                pitchDeg = 0f;
                if (bellyHatchOpen)
                {
                    KiraWorldVfx.SetBellyHatchOpen(e, false);
                    bellyHatchOpen = false;
                }
                return false;
            }

            bool basicStarted = e.SeenAttackTick != lastSeenAttackTick;
            lastSeenAttackTick = e.SeenAttackTick;

            var core = KiraStandCore.Of(stand);
            if (core == null) return false;

            var action = core.Action;
            bool changed = action != lastStandAction;
            lastStandAction = action;

            float targetPitch = action switch
            {
                KiraStandAction.RushDash => 16f,
                KiraStandAction.TouchStrike => 12f,
                KiraStandAction.StandRushBarrage => 8f,
                KiraStandAction.StandRushFinisher => 16f,
                KiraStandAction.SuperUppercut => 10f,
                KiraStandAction.Returning => 12f,
                _ => 0f,
            };
            pitchDeg = dt > 0f ? Mathf.MoveTowards(pitchDeg, targetPitch, dt * 260f) : targetPitch;

            if (action != KiraStandAction.BubbleRelease && bellyHatchOpen)
            {
                KiraWorldVfx.SetBellyHatchOpen(e, false);
                bellyHatchOpen = false;
                bubbleReleaseElapsed = 0f;
                lastBubbleCoreRemaining = 0f;
            }

            if (action == KiraStandAction.BubbleRelease)
            {
                bool retriggered = changed || core.ActionRemaining > lastBubbleCoreRemaining + 0.15f;
                lastBubbleCoreRemaining = core.ActionRemaining;
                if (retriggered)
                {
                    bubbleReleaseElapsed = 0f;
                    float dur = Mathf.Max(0.76f, core.ActionRemaining);
                    PlayStandClip(e, stand, 1.30f, dur, false, "4klq02_spa_01_01", "bubble_release", "touch_plant");
                }
                else
                {
                    bubbleReleaseElapsed += dt;
                    e.ActionRemaining = Mathf.Max(e.ActionRemaining, core.ActionRemaining);
                }

                float u = Mathf.Clamp01(bubbleReleaseElapsed / 0.79f);
                lungeOffset = 0.16f * Mathf.Sin(Mathf.Clamp01(u / 0.85f) * Mathf.PI);
                bool wantOpen = u >= 0.08f && u <= 0.84f;
                if (wantOpen != bellyHatchOpen)
                {
                    bellyHatchOpen = wantOpen;
                    KiraWorldVfx.SetBellyHatchOpen(e, wantOpen);
                }
                return core.ActionRemaining > 0f;
            }

            if (action == KiraStandAction.Idle)
            {
                if (changed && !basicStarted)
                {
                    e.ActionRemaining = 0f;
                    e.PlayOutRate = -1f;
                }
                return false;
            }

            // Sustained per-frame Stand Rush choreography so Killer Queen visibly drives into the victim
            // and never decays back to zero offset or stalls out of its flurry loop mid-rush.
            if (action == KiraStandAction.RushDash)
            {
                lungeOffset = 0.22f;
                string dashClip = ResolveExactClip(e.Animation, "dash", "spa_04_st", "walk");
                if (dashClip != null)
                {
                    if (e.Animation[dashClip] is AnimationState ds) ds.wrapMode = WrapMode.Loop;
                    if (changed || e.Clip != dashClip || !e.Animation.IsPlaying(dashClip))
                        PlayStandClip(e, stand, 1.65f, Mathf.Max(0.26f, core.ActionRemaining), true, dashClip);
                    else
                        e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.14f);
                }
                return core.ActionRemaining > 0f;
            }

            if (action == KiraStandAction.StandRushBarrage)
            {
                lungeOffset = 0.10f + 0.09f * Mathf.Abs(Mathf.Sin(hoverPhase * 36f));
                string flurryClip = ResolveExactClip(e.Animation, "spa_04_lp", "spa_02_lp", "attack_1");
                if (flurryClip != null)
                {
                    if (e.Animation[flurryClip] is AnimationState fs) fs.wrapMode = WrapMode.Loop;
                    if (changed || e.Clip != flurryClip || !e.Animation.IsPlaying(flurryClip))
                        PlayStandClip(e, stand, 2.45f, Mathf.Max(0.24f, core.ActionRemaining), true, flurryClip);
                    else
                        e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.16f);
                }
                return core.ActionRemaining > 0f;
            }

            if (action == KiraStandAction.StandRushFinisher)
            {
                var ownerR = KiraR.Of(world?.GetHero(stand));
                if (changed)
                {
                    float finDur = Mathf.Max(0.45f, core.ActionRemaining);
                    PlayStandClip(e, stand, 2.48f, finDur, false, "barrage_end", "attack_3", "attack_2");
                }
                else
                {
                    e.ActionRemaining = Mathf.Max(e.ActionRemaining, 0.16f);
                }

                if (ownerR != null && ownerR.Phase == KiraRPhase.Finisher)
                {
                    float windT = Mathf.Clamp01(ownerR.PhaseElapsed / Mathf.Max(0.06f, ownerR.FinisherWindupDuration));
                    float drive = windT * windT;
                    lungeOffset = Mathf.Lerp(-0.04f, 0.34f, drive);
                    pitchDeg = Mathf.Lerp(2f, 18f, drive);
                }
                else
                {
                    lungeOffset = Mathf.Max(lungeOffset, 0.24f);
                    pitchDeg = 16f;
                }
                return core.ActionRemaining > 0f;
            }

            if (changed)
            {
                float dur = Mathf.Max(0.24f, core.ActionRemaining);
                switch (action)
                {
                    case KiraStandAction.Summon:
                        PlayStandClip(e, stand, 1.25f, dur, false, "summon", "stand");
                        break;
                    case KiraStandAction.TouchStrike:
                        lungeOffset = 0.28f;
                        PlayStandClip(e, stand, 1.45f, dur, false, "touch_plant", "attack_3", "attack_1");
                        break;
                    case KiraStandAction.SuperUppercut:
                        lungeOffset = 0.24f;
                        PlayStandClip(e, stand, 1.65f, dur, false, "hha_start", "touch_plant", "dash");
                        if (e.Clip == "hha_start" && e.Animation["hha_start"] is AnimationState hhaSt)
                            hhaSt.time = Mathf.Min(0.42f, hhaSt.length * 0.22f);
                        break;
                    case KiraStandAction.SuperDetonating:
                        PlayStandClip(e, stand, 1.0f, dur, false, "thumb_click", "hha_thumb_click", "stand");
                        break;
                    case KiraStandAction.ThumbClick:
                        lungeOffset = 0.10f;
                        PlayStandClip(e, stand, 1.45f, dur, false, "thumb_click", "hha_thumb_click", "attack_1");
                        break;
                    case KiraStandAction.Returning:
                        PlayStandClip(e, stand, 1.35f, 0.26f, false, "dismiss", "dash", "walk");
                        break;
                }
            }
            return core.ActionRemaining > 0f || action == KiraStandAction.Returning;
        }

        static void ApplyProxyRigScale(UnitViews.Entry e, KiraViewRole role)
        {
            if (e?.Transform == null) return;
            Vector3 desired = role switch
            {
                KiraViewRole.Stand => UnitViews.HasDedicatedKiraPrefab(Loadouts.KiraStand)
                    ? Vector3.one
                    : new Vector3(1.06f, 1.06f, 1.06f),
                KiraViewRole.SheerHeartAttack => UnitViews.HasDedicatedKiraPrefab(Loadouts.SheerHeartAttack)
                    ? Vector3.one
                    : new Vector3(0.42f, 0.38f, 0.42f),
                _ => Vector3.one,
            };
            if ((e.Transform.localScale - desired).sqrMagnitude > 1e-6f)
                e.Transform.localScale = desired;
        }

        KiraLoadoutView ResolveHeroView(UnitViews owner, Simulation world, Unit sourceUnit)
        {
            if (abilityViews != null) return this;
            if (owner == null || world == null || sourceUnit == null) return null;
            for (int i = 0; i < world.Units.Count; i++)
            {
                var u = world.Units[i];
                if (u == null || u.Loadout != Loadouts.Kira || u.Team != sourceUnit.Team) continue;
                if ((uint)u.Id < (uint)owner.entries.Count && owner.entries[u.Id].LoadoutView is KiraLoadoutView kv && kv.abilityViews != null)
                    return kv;
            }
            return null;
        }

        internal static Vector3 ResolveStandOrHeroOrigin(UnitViews owner, Simulation world, Unit kira, UnitViews.Entry heroEntry)
        {
            if (owner != null && world != null && KiraStandController.Of(kira) is KiraStandController ctrl)
            {
                var stand = ctrl.GetActiveStand(world);
                if (stand != null && stand.IsAlive && (uint)stand.Id < (uint)owner.entries.Count && owner.entries[stand.Id].Transform != null)
                    return owner.entries[stand.Id].Transform.position;
            }
            return heroEntry?.Transform != null ? heroEntry.Transform.position : WorldScale.ToWorld(kira.Position);
        }

        internal static Vector3 ResolveFlatForward(Unit unit, Transform tr)
        {
            if (unit != null)
            {
                var f = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
                if (f.sqrMagnitude > 1e-4f) return f.normalized;
            }
            if (tr != null)
            {
                var f = tr.forward;
                f.y = 0f;
                if (f.sqrMagnitude > 1e-4f) return f.normalized;
            }
            return Vector3.forward;
        }

        static void PlayStandClip(UnitViews.Entry e, Unit stand, float rate, float duration, bool loop, params string[] candidates)
        {
            string clip = ResolveExactClip(e.Animation, candidates);
            if (clip == null) return;
            e.ActionBaseRate = rate;
            e.ActionRemaining = duration;
            e.PlayOutRate = -1f;
            UnitViews.PlayFromStart(e, clip, rate * stand.TimeScale, stand.TimeScale);
            if (loop && e.Animation[clip] is AnimationState st)
                st.wrapMode = WrapMode.Loop;
        }

        internal static string ResolveExactClip(Animation anim, params string[] names)
        {
            if (anim == null || names == null) return null;
            for (int i = 0; i < names.Length; i++)
            {
                string n = names[i];
                if (!string.IsNullOrEmpty(n) && anim[n] != null)
                    return n;
            }
            return null;
        }
    }
}
