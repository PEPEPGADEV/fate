using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed class BillyKnifeViewState
        {
            public bool Equipped, HasSyncedEquip, InspectHeld, InInspectOutro, LightSwingAlt, HasLastStyle;
            public FirstPersonKnifeStyle LastStyle;
            public BillyVmAction Action;
            public int InspectIndex, LoopSoundParity;
            public float PrevAnimTime, LoopSoundCooldown, DrySwingCooldown, SpinBoostTimer, LastInspectTapTime;
            public float FallbackRevolverDrawTimer, FallbackRevolverDrawDuration, FallbackRevolverInspectTimer;
            public string ActiveDrawClip, ActiveInspectClip;

            public void Reset()
            {
                Equipped = HasSyncedEquip = InspectHeld = InInspectOutro = LightSwingAlt = HasLastStyle = false;
                Action = BillyVmAction.Idle;
                InspectIndex = LoopSoundParity = 0;
                PrevAnimTime = LoopSoundCooldown = DrySwingCooldown = SpinBoostTimer = LastInspectTapTime = 0f;
                FallbackRevolverDrawTimer = FallbackRevolverDrawDuration = FallbackRevolverInspectTimer = 0f;
                ActiveDrawClip = ActiveInspectClip = null;
            }
        }

        readonly BillyKnifeViewState billyKnifeState = new BillyKnifeViewState();

        void PlayBillyKnifeSfx(Unit unit, string clipPath, float volume)
        {
            if (string.IsNullOrEmpty(clipPath)) return;
            if (GameSettings.Current.FirstPersonKnife == FirstPersonKnifeStyle.ShadowDaggers)
            {
                clipPath = clipPath switch
                {
                    "Billy/Knives/knife_slash1" => "Billy/Knives/push_slash1",
                    "Billy/Knives/knife_slash2" => "Billy/Knives/push_slash2",
                    "Billy/Knives/knife_heavy_swing" => "Billy/Knives/push_heavy",
                    _ => clipPath,
                };
            }
            var clip = LoadClip(clipPath, defaultIkkiFolder: false);
            if (clip == null) return;
            if (GameAudioManager.Instance != null) { GameAudioManager.PlayGlobalSfx(clip, volume); return; }
            if (unit != null && (uint)unit.Id < (uint)entries.Count) PlaySound(entries[unit.Id], clipPath, volume);
        }

        static string ResolveKnifeSwingSfx(FirstPersonKnifeStyle style, bool heavy)
        {
            if (style == FirstPersonKnifeStyle.ShadowDaggers)
            {
                return heavy
                    ? "Billy/Knives/push_heavy"
                    : (UnityEngine.Random.value < 0.5f ? "Billy/Knives/push_slash1" : "Billy/Knives/push_slash2");
            }
            return heavy
                ? "Billy/Knives/knife_heavy_swing"
                : (UnityEngine.Random.value < 0.5f ? "Billy/Knives/knife_slash1" : "Billy/Knives/knife_slash2");
        }

        static float ComputeBowieOutroTime(float dur) =>
            dur > 0.8f ? Mathf.Clamp(dur * 0.72f, 0.5f, Mathf.Max(0.5f, dur - 0.55f)) : 0.5f;

        static float ComputeShadowDaggersOutroTime(float dur) =>
            dur > 0.7f ? Mathf.Clamp(dur * 0.70f, 0.4f, Mathf.Max(0.4f, dur - 0.45f)) : 0.4f;

        void JumpInspect(
            Unit unit, RiggedViewmodelRig rig, string clip, float time, float fadeSec, float speed,
            bool inOutro, string sfx = null, float sfxVol = 0.64f)
        {
            var st = billyKnifeState;
            st.InInspectOutro = inOutro;
            st.ActiveInspectClip = clip;
            st.PrevAnimTime = time;
            rig.PlayClipSmooth(clip, fadeSec: fadeSec, startTime: time, speed: speed);
            if (!string.IsNullOrEmpty(sfx)) PlayBillyKnifeSfx(unit, sfx, sfxVol);
        }

        void StartKnifeDraw(Unit unit, FirstPersonKnifeStyle style, bool playSound)
        {
            var st = billyKnifeState;
            var rigs = EnsureBillyFpRigs();
            var rig = rigs.GetKnifeRig(style);
            rigs.DeactivateAll(rig);

            bool useAltDraw = (style == FirstPersonKnifeStyle.Butterfly || style == FirstPersonKnifeStyle.Skeleton)
                && rig != null && rig.HasClip("draw2") && UnityEngine.Random.value < 0.35f;
            string clipName = useAltDraw ? "draw2" : "draw";

            st.Action = BillyVmAction.Draw;
            st.InInspectOutro = false;
            st.ActiveDrawClip = clipName;
            st.ActiveInspectClip = null;
            st.PrevAnimTime = st.LoopSoundCooldown = 0f;

            if (rig != null)
            {
                if (rig.HasClip(clipName)) rig.PlayClip(clipName, fadeSec: 0.06f, startTime: 0f, speed: 1f, forceRestart: true);
                else if (rig.HasClip("idle")) rig.PlayClip("idle", fadeSec: 0.08f);
            }

            if (playSound)
            {
                string drawSfx = style switch
                {
                    FirstPersonKnifeStyle.Butterfly => useAltDraw ? "Billy/Knives/bknife_draw02" : "Billy/Knives/bknife_draw01",
                    FirstPersonKnifeStyle.Karambit => "Billy/Knives/karambit_draw",
                    FirstPersonKnifeStyle.M9Bayonet => "Billy/Knives/m9_draw",
                    FirstPersonKnifeStyle.Talon => "Billy/Knives/talon_draw",
                    FirstPersonKnifeStyle.Skeleton => "Billy/Knives/skeleton_draw",
                    FirstPersonKnifeStyle.Bowie => "Billy/Knives/bowie_draw",
                    FirstPersonKnifeStyle.ShadowDaggers => "Billy/Knives/push_draw",
                    _ => "Billy/Knives/bknife_draw01",
                };
                PlayBillyKnifeSfx(unit, drawSfx, 0.72f);
            }
        }

        void StartRevolverDraw(Unit unit, bool playSound)
        {
            var st = billyKnifeState;
            var rigs = EnsureBillyFpRigs();
            var rig = rigs.GetRevolverRig();
            rigs.DeactivateAll(rig);

            string clipName = rig != null && rig.HasClip("draw2") && UnityEngine.Random.value < 0.30f ? "draw2" : "draw";
            st.Action = BillyVmAction.Draw;
            st.InInspectOutro = false;
            st.ActiveDrawClip = clipName;
            st.ActiveInspectClip = null;
            st.PrevAnimTime = 0f;
            st.FallbackRevolverDrawDuration = st.FallbackRevolverDrawTimer = 0.28f;
            st.FallbackRevolverInspectTimer = 0f;

            if (rig != null)
            {
                if (rig.HasClip(clipName)) rig.PlayClip(clipName, fadeSec: 0.06f, startTime: 0f, speed: 1.08f, forceRestart: true);
                else if (rig.HasClip("idle")) rig.PlayClip("idle", fadeSec: 0.08f);
            }
            if (playSound) PlayBillyKnifeSfx(unit, BillyClickOffSfx, 0.42f);
        }

        internal bool IsFirstPersonInspecting => billyKnifeState.Action == BillyVmAction.Inspect;

        internal void SetFirstPersonInspectHeld(bool held) => billyKnifeState.InspectHeld = held;

        /// <summary>
        /// CS2-authentic R-reload inspect cancel (F -> R -> F -> R): cuts cleanly into each knife's
        /// closing / reverse spin-catch flourish instead of snapping dead to static idle, keeping
        /// IsFirstPersonInspecting true during the outro so rapid R never leaks into gun reload.
        /// </summary>
        internal bool CancelFirstPersonInspectWithReload(Unit unit)
        {
            var st = billyKnifeState;
            bool knifeOut = Simulation.IsFirstPersonSecondaryWeapon(unit);
            st.InspectHeld = false;
            st.SpinBoostTimer = 0f;

            if (knifeOut)
            {
                if (st.Action != BillyVmAction.Inspect) return false;
                var style = GameSettings.Current.FirstPersonKnife;
                var rig = EnsureBillyFpRigs().GetKnifeRig(style);
                if (rig == null) return false;

                // Ignore rapid double-R while already playing the closing flourish; still consume R.
                if (st.InInspectOutro) return true;

                switch (style)
                {
                    case FirstPersonKnifeStyle.Butterfly:
                    {
                        string clip = !string.IsNullOrEmpty(st.ActiveInspectClip) && rig.HasClip(st.ActiveInspectClip)
                            ? st.ActiveInspectClip : "lookat01";
                        float outroT;
                        string outroSfx;
                        if (clip == "lookat02") { outroT = 3.00f; outroSfx = "Billy/Knives/bknife_look02_b"; }
                        else if (clip == "lookat03") { outroT = 3.35f; outroSfx = "Billy/Knives/bknife_look03_b"; }
                        else { clip = "lookat01"; outroT = 2.60f; outroSfx = "Billy/Knives/bknife_look01_b"; }
                        float len = rig.GetClipLength(clip);
                        if (len > 0.5f) outroT = Mathf.Min(outroT, Mathf.Max(0.2f, len - 0.30f));
                        JumpInspect(unit, rig, clip, outroT, 0.055f, 1.15f, inOutro: true, outroSfx, 0.65f);
                        return true;
                    }
                    case FirstPersonKnifeStyle.Karambit:
                        JumpInspect(unit, rig, "lookat01", 3.43f, 0.055f, 1.15f, inOutro: true, "Billy/Knives/karambit_spin", 0.64f);
                        return true;
                    case FirstPersonKnifeStyle.M9Bayonet:
                    {
                        string clip = rig.HasClip("lookat01") ? "lookat01" : "lookat02";
                        float len = rig.GetClipLength(clip);
                        float outroT = len > 1.0f ? Mathf.Min(4.62f, Mathf.Max(0.4f, len - 0.45f)) : 4.62f;
                        JumpInspect(unit, rig, clip, outroT, 0.06f, 1.15f, inOutro: true, "Billy/Knives/m9_spin", 0.62f);
                        return true;
                    }
                    case FirstPersonKnifeStyle.Talon:
                        JumpInspect(unit, rig, "lookat02", 1.833f, 0.05f, 1.08f, inOutro: true, "Billy/Knives/talon_spin_end", 0.62f);
                        return true;
                    case FirstPersonKnifeStyle.Skeleton:
                        JumpInspect(unit, rig, "lookat02", 1.400f, 0.05f, 1.08f, inOutro: true, "Billy/Knives/knife_catch", 0.62f);
                        return true;
                    case FirstPersonKnifeStyle.Bowie:
                        JumpInspect(unit, rig, "lookat01", ComputeBowieOutroTime(rig.GetClipLength("lookat01")),
                            0.055f, 1.15f, inOutro: true, "Billy/Knives/bowie_inspect_end", 0.64f);
                        return true;
                    case FirstPersonKnifeStyle.ShadowDaggers:
                        JumpInspect(unit, rig, "lookat01", ComputeShadowDaggersOutroTime(rig.GetClipLength("lookat01")),
                            0.055f, 1.15f, inOutro: true, "Billy/Knives/push_inspect_end", 0.64f);
                        return true;
                    default:
                        st.Action = BillyVmAction.Idle;
                        st.InInspectOutro = false;
                        st.ActiveInspectClip = null;
                        st.PrevAnimTime = 0f;
                        if (rig.HasClip("idle")) rig.PlayClip("idle", fadeSec: 0.11f);
                        return true;
                }
            }
            else
            {
                if (st.Action != BillyVmAction.Inspect && st.FallbackRevolverInspectTimer <= 0f) return false;
                var rig = EnsureBillyFpRigs().GetRevolverRig();
                if (st.Action == BillyVmAction.Inspect && rig != null && rig.HasClip("lookat01"))
                {
                    if (st.InInspectOutro) return true;
                    if (rig.CurrentTime < 3.50f)
                    {
                        st.FallbackRevolverInspectTimer = 0f;
                        JumpInspect(unit, rig, "lookat01", 3.55f, 0.06f, 1.18f, inOutro: true, BillyClickOffSfx, 0.34f);
                        return true;
                    }
                }
                st.Action = BillyVmAction.Idle;
                st.InInspectOutro = false;
                st.ActiveInspectClip = null;
                st.PrevAnimTime = 0f;
                st.FallbackRevolverInspectTimer = 0f;
                if (rig != null && rig.HasClip("idle"))
                    rig.PlayClip("idle", fadeSec: 0.11f, startTime: 0f, speed: 1f, forceRestart: false);
                PlayBillyKnifeSfx(unit, BillyClickOffSfx, 0.34f);
                return true;
            }
        }

        internal void TriggerFirstPersonInspect(Unit unit, bool freshPress)
        {
            var st = billyKnifeState;
            st.InspectHeld = true;
            if (!freshPress) return;

            st.LastInspectTapTime = Time.unscaledTime;

            bool knifeOut = Simulation.IsFirstPersonSecondaryWeapon(unit);
            if (knifeOut)
            {
                var style = GameSettings.Current.FirstPersonKnife;
                var rig = EnsureBillyFpRigs().GetKnifeRig(style);
                if (rig == null) return;

                // CS2 F -> R -> F -> R juggling & multi-tap F-spam spin behaviors per knife.
                if (st.Action == BillyVmAction.Inspect)
                {
                    float curT = rig.CurrentTime;
                    bool fromOutro = st.InInspectOutro;
                    switch (style)
                    {
                        case FirstPersonKnifeStyle.Butterfly:
                        {
                            if (!fromOutro && curT < 0.10f) return;
                            string nextBf = PickNextKnifeInspectClip(style, rig, ref st.InspectIndex);
                            JumpInspect(unit, rig, nextBf, 0f, 0.055f, 1.10f, inOutro: false);
                            PlayKnifeInspectIntroSfx(unit, style, nextBf);
                            return;
                        }
                        case FirstPersonKnifeStyle.Karambit:
                        {
                            if (!fromOutro && curT < 0.10f) return;
                            float targetT = fromOutro ? 0.02f : (curT < 3.40f ? 3.43f : 0.02f);
                            JumpInspect(unit, rig, "lookat01", targetT, 0.055f, 1.15f, inOutro: false, "Billy/Knives/karambit_spin", 0.64f);
                            return;
                        }
                        case FirstPersonKnifeStyle.M9Bayonet:
                        {
                            if (!fromOutro && curT < 0.10f) return;
                            bool jumpFlip = !fromOutro && st.ActiveInspectClip == "lookat02" && rig.HasClip("lookat01");
                            string nextM9 = jumpFlip ? "lookat01" : (rig.HasClip("lookat02") ? "lookat02" : "lookat01");
                            JumpInspect(unit, rig, nextM9, jumpFlip ? 4.62f : 0.00f, 0.055f, 1.12f, inOutro: false, "Billy/Knives/m9_spin", 0.62f);
                            return;
                        }
                        case FirstPersonKnifeStyle.Talon:
                        case FirstPersonKnifeStyle.Skeleton:
                        {
                            // Tapping F builds continuous finger-ring/hole spin momentum and cancels R outro back into loop!
                            st.InInspectOutro = false;
                            st.SpinBoostTimer = 1.25f;
                            float loopStart = style == FirstPersonKnifeStyle.Talon ? 0.767f : 0.967f;
                            float loopEnd = style == FirstPersonKnifeStyle.Talon ? 1.833f : 1.400f;
                            if (fromOutro || st.ActiveInspectClip != "lookat02" || curT >= loopEnd - 0.04f)
                                JumpInspect(unit, rig, "lookat02", loopStart, 0.055f, 1.0f, inOutro: false);
                            if (st.LoopSoundCooldown <= 0f)
                            {
                                st.LoopSoundParity++;
                                string sfx = style == FirstPersonKnifeStyle.Talon
                                    ? ((st.LoopSoundParity & 1) == 0 ? "Billy/Knives/talon_spin_loop01" : "Billy/Knives/talon_spin_loop02")
                                    : ((st.LoopSoundParity & 1) == 0 ? "Billy/Knives/skeleton_spin01" : "Billy/Knives/skeleton_spin02");
                                PlayBillyKnifeSfx(unit, sfx, 0.58f);
                                st.LoopSoundCooldown = 0.36f;
                            }
                            return;
                        }
                        case FirstPersonKnifeStyle.Bowie:
                        case FirstPersonKnifeStyle.ShadowDaggers:
                        {
                            if (!fromOutro && curT < 0.10f) return;
                            bool bowie = style == FirstPersonKnifeStyle.Bowie;
                            float len = rig.GetClipLength("lookat01");
                            float outroT = bowie ? ComputeBowieOutroTime(len) : ComputeShadowDaggersOutroTime(len);
                            bool toOutro = !fromOutro && curT < outroT - 0.05f;
                            string sfx = bowie
                                ? (toOutro ? "Billy/Knives/bowie_inspect_end" : "Billy/Knives/bowie_inspect_start")
                                : (toOutro ? "Billy/Knives/push_inspect_end" : "Billy/Knives/push_inspect_start");
                            JumpInspect(unit, rig, "lookat01", toOutro ? outroT : 0.00f, 0.055f, 1.12f, inOutro: false, sfx, 0.64f);
                            return;
                        }
                    }
                }

                // Fresh inspect start from idle (smooth blend so opening spin feels liquid).
                string clipName = PickNextKnifeInspectClip(style, rig, ref st.InspectIndex);
                if (rig.HasClip(clipName))
                {
                    st.Action = BillyVmAction.Inspect;
                    st.InInspectOutro = false;
                    st.ActiveInspectClip = clipName;
                    st.SpinBoostTimer = 0f;
                    st.PrevAnimTime = st.LoopSoundCooldown = 0f;
                    rig.PlayClipSmooth(clipName, fadeSec: 0.06f, startTime: 0f, speed: 1.05f);
                    PlayKnifeInspectIntroSfx(unit, style, clipName);
                }
            }
            else
            {
                var rig = EnsureBillyFpRigs().GetRevolverRig();
                st.FallbackRevolverInspectTimer = RevolverInspectFallbackDur;
                if (rig != null && rig.HasClip("lookat01"))
                {
                    bool fromOutro = st.InInspectOutro;
                    float startT = !fromOutro && st.Action == BillyVmAction.Inspect && rig.CurrentTime >= 0.12f && rig.CurrentTime < 3.45f
                        ? 3.55f : 0f;
                    st.Action = BillyVmAction.Inspect;
                    st.InInspectOutro = false;
                    st.ActiveInspectClip = "lookat01";
                    st.PrevAnimTime = startT;
                    rig.PlayClipSmooth("lookat01", fadeSec: 0.06f, startTime: startT, speed: 1.06f);
                }
                PlayBillyKnifeSfx(unit, BillyClickOnSfx, 0.36f);
            }
        }

        /// <summary>Buy-phase local dry-swing fallback (non-authoritative visual + sound).</summary>
        internal void TriggerFirstPersonKnifeSwing(Unit unit, bool heavy)
        {
            var st = billyKnifeState;
            if ((!st.Equipped && !Simulation.IsFirstPersonSecondaryWeapon(unit)) || st.DrySwingCooldown > 0f) return;
            st.DrySwingCooldown = heavy ? 0.65f : 0.36f;
            PlayFirstPersonKnifeCombatSwing(unit, heavy, backstab: false);
            string sfx = ResolveKnifeSwingSfx(GameSettings.Current.FirstPersonKnife, heavy);
            PlayBillyKnifeSfx(unit, sfx, heavy ? 0.78f : 0.68f);
        }

        internal void PlayFirstPersonKnifeCombatSwing(Unit unit, bool heavy, bool backstab = false)
        {
            var st = billyKnifeState;
            if (!st.Equipped && !Simulation.IsFirstPersonSecondaryWeapon(unit)) return;
            var style = GameSettings.Current.FirstPersonKnife;
            var rig = EnsureBillyFpRigs().GetKnifeRig(style);
            if (rig == null) return;

            string clipName;
            float speed;
            if (backstab && rig.HasClip("backstab")) { clipName = "backstab"; speed = 1.10f; st.Action = BillyVmAction.Backstab; }
            else if (heavy && rig.HasClip("heavy")) { clipName = "heavy"; speed = 1.15f; st.Action = BillyVmAction.Slash; }
            else
            {
                st.LightSwingAlt = !st.LightSwingAlt;
                clipName = st.LightSwingAlt && rig.HasClip("light2") ? "light2" : "light1";
                speed = 1.25f;
                st.Action = BillyVmAction.Slash;
            }
            st.InInspectOutro = false;
            st.ActiveInspectClip = null;
            st.PrevAnimTime = 0f;
            rig.PlayClip(clipName, fadeSec: 0.04f, startTime: 0f, speed: speed, forceRestart: true);
            if (backstab && style == FirstPersonKnifeStyle.ShadowDaggers)
                PlayBillyKnifeSfx(unit, "Billy/Knives/push_backstab", 0.78f);
        }

        void TriggerRevolverHandsClip(Unit unit, string preferred, string fallback, BillyVmAction action, float fadeSec, float speed)
        {
            var st = billyKnifeState;
            if (Simulation.IsFirstPersonSecondaryWeapon(unit)) return;
            st.Equipped = false;
            st.HasSyncedEquip = true;
            var rigs = EnsureBillyFpRigs();
            var rig = rigs.GetRevolverRig();
            if (rig == null) return;
            rigs.DeactivateAll(rig);
            string clipName = rig.HasClip(preferred) ? preferred : fallback;
            if (!rig.HasClip(clipName)) return;

            st.Action = action;
            st.InInspectOutro = false;
            st.ActiveInspectClip = null;
            st.PrevAnimTime = 0f;
            rig.PlayClip(clipName, fadeSec: fadeSec, startTime: 0f, speed: speed, forceRestart: true);
        }

        void TriggerRevolverHandsShoot(Unit unit, bool altFire) =>
            TriggerRevolverHandsClip(unit, altFire ? "shoot_alt" : "shoot1", "shoot1", BillyVmAction.Shoot, 0.03f, altFire ? 1.12f : 1.18f);

        void TriggerRevolverHandsReload(Unit unit) =>
            TriggerRevolverHandsClip(unit, "draw2", "draw", BillyVmAction.Reload, 0.06f, 1.24f);

        static string PickNextKnifeInspectClip(FirstPersonKnifeStyle style, RiggedViewmodelRig rig, ref int index)
        {
            var order = KnifeInspectOrders[BillyFpRigCache.StyleIndex(style)];
            for (int tries = 0; tries < order.Length; tries++)
            {
                string cand = order[index % order.Length];
                index = (index + 1) % order.Length;
                if (rig == null || rig.HasClip(cand)) return cand;
            }
            return "lookat01";
        }

        void PlayKnifeInspectIntroSfx(Unit unit, FirstPersonKnifeStyle style, string clipName)
        {
            switch (style)
            {
                case FirstPersonKnifeStyle.Butterfly:
                    string bSfx = clipName == "lookat02" ? "Billy/Knives/bknife_look02_a"
                        : clipName == "lookat03" ? "Billy/Knives/bknife_look03_a"
                        : "Billy/Knives/bknife_look01_a";
                    PlayBillyKnifeSfx(unit, bSfx, 0.65f);
                    break;
                case FirstPersonKnifeStyle.Talon:
                    if (clipName == "lookat01") PlayBillyKnifeSfx(unit, "Billy/Knives/talon_spin_start", 0.62f);
                    break;
                case FirstPersonKnifeStyle.Karambit:
                    PlayBillyKnifeSfx(unit, "Billy/Knives/karambit_spin", 0.65f);
                    break;
                case FirstPersonKnifeStyle.M9Bayonet:
                    if (clipName == "lookat02") PlayBillyKnifeSfx(unit, "Billy/Knives/m9_spin", 0.62f);
                    break;
                case FirstPersonKnifeStyle.Skeleton:
                    if (clipName == "lookat01") PlayBillyKnifeSfx(unit, "Billy/Knives/skeleton_spin01", 0.62f);
                    break;
                case FirstPersonKnifeStyle.Bowie:
                    PlayBillyKnifeSfx(unit, "Billy/Knives/bowie_inspect_start", 0.64f);
                    break;
                case FirstPersonKnifeStyle.ShadowDaggers:
                    PlayBillyKnifeSfx(unit, "Billy/Knives/push_inspect_start", 0.64f);
                    break;
            }
        }

        void SyncAndStepBillyViewmodels(Unit ownUnit, float dt, bool worldPaused)
        {
            var st = billyKnifeState;
            var style = GameSettings.Current.FirstPersonKnife;
            bool coreKnife = Simulation.IsFirstPersonSecondaryWeapon(ownUnit);
            if (!st.HasLastStyle) { st.LastStyle = style; st.HasLastStyle = true; }

            if (!st.HasSyncedEquip)
            {
                st.HasSyncedEquip = true;
                st.Equipped = coreKnife;
                if (coreKnife) StartKnifeDraw(ownUnit, style, playSound: true);
                else StartRevolverDraw(ownUnit, playSound: false);
            }
            else if (st.Equipped != coreKnife)
            {
                st.Equipped = coreKnife;
                if (coreKnife) StartKnifeDraw(ownUnit, style, playSound: true);
                else StartRevolverDraw(ownUnit, playSound: true);
            }
            else if (st.LastStyle != style)
            {
                st.LastStyle = style;
                if (st.Equipped) StartKnifeDraw(ownUnit, style, playSound: true);
            }

            if (dt > 0f && !worldPaused)
            {
                if (st.DrySwingCooldown > 0f) st.DrySwingCooldown = Mathf.Max(0f, st.DrySwingCooldown - dt);
                if (st.LoopSoundCooldown > 0f) st.LoopSoundCooldown = Mathf.Max(0f, st.LoopSoundCooldown - dt);
                if (st.SpinBoostTimer > 0f) st.SpinBoostTimer = Mathf.Max(0f, st.SpinBoostTimer - dt);
                if (st.FallbackRevolverDrawTimer > 0f) st.FallbackRevolverDrawTimer = Mathf.Max(0f, st.FallbackRevolverDrawTimer - dt);
                if (st.FallbackRevolverInspectTimer > 0f) st.FallbackRevolverInspectTimer = Mathf.Max(0f, st.FallbackRevolverInspectTimer - dt);
            }

            var rigs = EnsureBillyFpRigs();
            var activeRig = st.Equipped ? rigs.GetKnifeRig(style) : rigs.GetRevolverRig();
            rigs.DeactivateAll(activeRig);
            if (activeRig == null || !activeRig.IsValid) return;

            activeRig.SetActive(true);
            activeRig.SetPaused(worldPaused);
            if (worldPaused) return;

            if (st.Equipped) StepActiveKnifeRig(ownUnit, style, activeRig);
            else StepActiveRevolverRig(ownUnit, activeRig);
        }

        void StepActiveKnifeRig(Unit ownUnit, FirstPersonKnifeStyle style, RiggedViewmodelRig rig)
        {
            var st = billyKnifeState;
            if (st.Action == BillyVmAction.Idle) return;

            float prevT = st.PrevAnimTime, curT = rig.CurrentTime, dur = rig.CurrentLength;
            if (st.Action == BillyVmAction.Draw)
            {
                if (style == FirstPersonKnifeStyle.Butterfly && Crossed(prevT, curT, 0.62f))
                    PlayBillyKnifeSfx(ownUnit, st.ActiveDrawClip == "draw2" ? "Billy/Knives/bknife_clack02" : "Billy/Knives/bknife_clack01", 0.56f);
                else if (style == FirstPersonKnifeStyle.Skeleton && st.ActiveDrawClip == "draw2" && Crossed(prevT, curT, 0.56f))
                    PlayBillyKnifeSfx(ownUnit, "Billy/Knives/knife_catch", 0.58f);
            }
            else if (st.Action == BillyVmAction.Inspect)
            {
                StepKnifeInspectCuesAndLoop(ownUnit, style, rig, prevT, curT, dur);
                curT = rig.CurrentTime;
                dur = rig.CurrentLength;
            }

            if (dur > 0.01f && curT >= dur - 0.04f)
            {
                st.Action = BillyVmAction.Idle;
                st.InInspectOutro = false;
                st.ActiveInspectClip = null;
                st.PrevAnimTime = 0f;
                if (rig.HasClip("idle")) rig.PlayClip("idle", fadeSec: 0.14f, startTime: 0f, speed: 1f);
                return;
            }
            st.PrevAnimTime = curT;
        }

        void StepFingerSpinLoop(
            Unit ownUnit, RiggedViewmodelRig rig, float prevT, float curT,
            float introAt, float loopCueAt, float loopStart, float loopEnd, float look2EndAt, float loopCd, float loopFade,
            string introSfx, string spinSfx1, string spinSfx2, string endSfx)
        {
            var st = billyKnifeState;
            if (st.InInspectOutro) return;
            bool keepSpinning = st.InspectHeld || st.SpinBoostTimer > 0f;
            if (Crossed(prevT, curT, introAt)) PlayBillyKnifeSfx(ownUnit, introSfx, 0.61f);
            if (Crossed(prevT, curT, loopCueAt) && st.LoopSoundCooldown <= 0f)
            {
                PlayBillyKnifeSfx(ownUnit, spinSfx2, 0.59f);
                st.LoopSoundCooldown = loopCd;
            }
            if (keepSpinning && curT >= loopEnd)
            {
                float overshoot = Mathf.Clamp(curT - loopEnd, 0f, 0.08f);
                float nextT = loopStart + overshoot;
                rig.PlayClipSmooth("lookat02", fadeSec: loopFade, startTime: nextT, speed: 1.0f);
                st.PrevAnimTime = nextT;
                if (st.LoopSoundCooldown <= 0f)
                {
                    st.LoopSoundParity++;
                    PlayBillyKnifeSfx(ownUnit, (st.LoopSoundParity & 1) == 0 ? spinSfx1 : spinSfx2, 0.59f);
                    st.LoopSoundCooldown = loopCd;
                }
                return;
            }
            if (keepSpinning && curT >= loopStart && st.LoopSoundCooldown <= 0f)
            {
                st.LoopSoundParity++;
                PlayBillyKnifeSfx(ownUnit, (st.LoopSoundParity & 1) == 0 ? spinSfx1 : spinSfx2, 0.56f);
                st.LoopSoundCooldown = loopCd;
            }
            if (!keepSpinning && Crossed(prevT, curT, look2EndAt)) PlayBillyKnifeSfx(ownUnit, endSfx, 0.64f);
        }

        void StepKnifeInspectCuesAndLoop(
            Unit ownUnit, FirstPersonKnifeStyle style, RiggedViewmodelRig rig, float prevT, float curT, float dur)
        {
            var st = billyKnifeState;
            // R-cancel outro already played its flourish SFX; let it finish smoothly into idle unless F is tapped again.
            if (st.InInspectOutro) return;

            string clip = st.ActiveInspectClip;
            switch (style)
            {
                case FirstPersonKnifeStyle.Butterfly:
                {
                    float introEnd = clip == "lookat01" ? 1.03f : clip == "lookat02" ? 1.43f : 1.76f;
                    if (clip == "lookat01")
                    {
                        if (Crossed(prevT, curT, 0.37f)) PlayBillyKnifeSfx(ownUnit, "Billy/Knives/bknife_clack01", 0.56f);
                        if (!st.InspectHeld && Crossed(prevT, curT, 2.70f)) PlayBillyKnifeSfx(ownUnit, "Billy/Knives/bknife_look01_b", 0.65f);
                    }
                    else if (clip == "lookat02")
                    {
                        if (Crossed(prevT, curT, 0.27f)) PlayBillyKnifeSfx(ownUnit, "Billy/Knives/bknife_spin01", 0.56f);
                        if (!st.InspectHeld && Crossed(prevT, curT, 3.13f)) PlayBillyKnifeSfx(ownUnit, "Billy/Knives/bknife_look02_b", 0.65f);
                    }
                    else
                    {
                        if (Crossed(prevT, curT, 0.57f)) PlayBillyKnifeSfx(ownUnit, "Billy/Knives/bknife_clack02", 0.58f);
                        if (!st.InspectHeld && Crossed(prevT, curT, 3.46f)) PlayBillyKnifeSfx(ownUnit, "Billy/Knives/bknife_look03_b", 0.65f);
                    }
                    if (st.InspectHeld && curT >= introEnd)
                    {
                        string next = PickNextKnifeInspectClip(style, rig, ref st.InspectIndex);
                        st.ActiveInspectClip = next;
                        st.PrevAnimTime = 0f;
                        rig.PlayClipSmooth(next, fadeSec: 0.08f, startTime: 0f, speed: 1.06f);
                        PlayKnifeInspectIntroSfx(ownUnit, style, next);
                    }
                    break;
                }

                case FirstPersonKnifeStyle.Talon:
                    // Valve lookat02_talon.vnmclip exact WPN_INSPECT_LOOP: frames 23..55 (0.767s -> 1.833s), outro catch 1.833s -> 2.667s.
                    StepFingerSpinLoop(ownUnit, rig, prevT, curT,
                        introAt: 0.16f, loopCueAt: 0.78f,
                        loopStart: 0.767f, loopEnd: 1.833f, look2EndAt: 2.18f, loopCd: 0.44f, loopFade: 0.055f,
                        introSfx: "Billy/Knives/talon_spin_start", spinSfx1: "Billy/Knives/talon_spin_loop01",
                        spinSfx2: "Billy/Knives/talon_spin_loop02", endSfx: "Billy/Knives/talon_spin_end");
                    break;

                case FirstPersonKnifeStyle.Skeleton:
                    // Valve lookat02_skeleton.vnmclip exact WPN_INSPECT_LOOP: frames 29..42 (0.967s -> 1.400s), outro catch 1.400s -> 2.200s.
                    StepFingerSpinLoop(ownUnit, rig, prevT, curT,
                        introAt: 0.48f, loopCueAt: 0.96f,
                        loopStart: 0.967f, loopEnd: 1.400f, look2EndAt: 1.53f, loopCd: 0.34f, loopFade: 0.05f,
                        introSfx: "Billy/Knives/skeleton_spin01", spinSfx1: "Billy/Knives/skeleton_spin01",
                        spinSfx2: "Billy/Knives/skeleton_spin02", endSfx: "Billy/Knives/knife_catch");
                    break;

                case FirstPersonKnifeStyle.Karambit:
                    // Valve lookat01_karambit.vnmclip: intro spin 0.00..1.77s, outro reverse spin 3.43..4.83s.
                    if (!st.InspectHeld && Crossed(prevT, curT, 3.55f))
                        PlayBillyKnifeSfx(ownUnit, "Billy/Knives/karambit_spin", 0.62f);
                    if (st.InspectHeld)
                    {
                        if (curT >= 1.15f && curT < 3.0f)
                        {
                            rig.PlayClipSmooth("lookat01", fadeSec: 0.075f, startTime: 3.43f, speed: 1.08f);
                            st.PrevAnimTime = 3.43f;
                            PlayBillyKnifeSfx(ownUnit, "Billy/Knives/karambit_spin", 0.60f);
                        }
                        else if (curT >= 4.55f)
                        {
                            rig.PlayClipSmooth("lookat01", fadeSec: 0.075f, startTime: 0.02f, speed: 1.08f);
                            st.PrevAnimTime = 0.02f;
                            PlayBillyKnifeSfx(ownUnit, "Billy/Knives/karambit_spin", 0.60f);
                        }
                    }
                    break;

                case FirstPersonKnifeStyle.M9Bayonet:
                    if (!st.InspectHeld && clip == "lookat01" && Crossed(prevT, curT, 4.75f))
                        PlayBillyKnifeSfx(ownUnit, "Billy/Knives/m9_spin", 0.60f);
                    if (st.InspectHeld)
                    {
                        if (clip == "lookat02" && curT >= 1.20f && rig.HasClip("lookat01"))
                        {
                            st.ActiveInspectClip = "lookat01"; st.PrevAnimTime = 4.62f;
                            rig.PlayClipSmooth("lookat01", fadeSec: 0.08f, startTime: 4.62f, speed: 1.06f);
                            PlayBillyKnifeSfx(ownUnit, "Billy/Knives/m9_spin", 0.58f);
                        }
                        else if (clip == "lookat01" && curT >= 5.75f && rig.HasClip("lookat02"))
                        {
                            st.ActiveInspectClip = "lookat02"; st.PrevAnimTime = 0.02f;
                            rig.PlayClipSmooth("lookat02", fadeSec: 0.08f, startTime: 0.02f, speed: 1.06f);
                            PlayBillyKnifeSfx(ownUnit, "Billy/Knives/m9_spin", 0.58f);
                        }
                    }
                    break;

                case FirstPersonKnifeStyle.Bowie:
                    StepTwoPhaseInspectLoop(ownUnit, rig, prevT, curT, dur,
                        ComputeBowieOutroTime(dur), openFrac: 0.28f, minOpen: 0.70f, endPad: 0.22f, fade: 0.075f,
                        "Billy/Knives/bowie_inspect_start", "Billy/Knives/bowie_inspect_end");
                    break;

                case FirstPersonKnifeStyle.ShadowDaggers:
                    StepTwoPhaseInspectLoop(ownUnit, rig, prevT, curT, dur,
                        ComputeShadowDaggersOutroTime(dur), openFrac: 0.30f, minOpen: 0.60f, endPad: 0.18f, fade: 0.07f,
                        "Billy/Knives/push_inspect_start", "Billy/Knives/push_inspect_end");
                    break;
            }
        }

        void StepTwoPhaseInspectLoop(
            Unit ownUnit, RiggedViewmodelRig rig, float prevT, float curT, float dur,
            float outroT, float openFrac, float minOpen, float endPad, float fade, string startSfx, string endSfx)
        {
            var st = billyKnifeState;
            if (!st.InspectHeld && dur > 0.9f && Crossed(prevT, curT, outroT + 0.07f))
                PlayBillyKnifeSfx(ownUnit, endSfx, 0.62f);
            if (!st.InspectHeld || dur <= 1.0f) return;

            float openEnd = Mathf.Clamp(dur * openFrac, minOpen, Mathf.Max(minOpen, outroT - 0.30f));
            float closeEnd = Mathf.Max(outroT + 0.30f, dur - endPad);
            if (curT >= openEnd && curT < outroT - 0.10f)
                JumpInspect(ownUnit, rig, "lookat01", outroT, fade, 1.08f, inOutro: false, endSfx, 0.60f);
            else if (curT >= closeEnd)
                JumpInspect(ownUnit, rig, "lookat01", 0.02f, fade, 1.08f, inOutro: false, startSfx, 0.60f);
        }

        void StepActiveRevolverRig(Unit ownUnit, RiggedViewmodelRig rig)
        {
            var st = billyKnifeState;
            if (st.Action == BillyVmAction.Idle) return;

            float prevT = st.PrevAnimTime, curT = rig.CurrentTime, dur = rig.CurrentLength;
            if (st.Action == BillyVmAction.Inspect && !st.InInspectOutro)
            {
                if (Crossed(prevT, curT, 3.75f)) PlayBillyKnifeSfx(ownUnit, BillyClickOffSfx, 0.34f);
                if (st.InspectHeld && curT >= 5.55f)
                {
                    rig.SetCurrentTime(3.55f);
                    st.PrevAnimTime = 3.55f;
                    PlayBillyKnifeSfx(ownUnit, BillyClickOnSfx, 0.34f);
                    return;
                }
            }
            if (dur > 0.01f && curT >= dur - 0.04f)
            {
                st.Action = BillyVmAction.Idle;
                st.InInspectOutro = false;
                st.ActiveInspectClip = null;
                st.PrevAnimTime = 0f;
                if (rig.HasClip("idle")) rig.PlayClip("idle", fadeSec: 0.14f, startTime: 0f, speed: 1f);
                return;
            }
            st.PrevAnimTime = curT;
        }

        static bool Crossed(float prev, float cur, float mark) => prev < mark && cur >= mark;
        static float Smooth01(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        void GetBillyRevolverFallbackInspectOffsets(out Vector3 posOffset, out Vector3 eulerOffset)
        {
            posOffset = Vector3.zero;
            eulerOffset = Vector3.zero;
            var st = billyKnifeState;
            if (st.FallbackRevolverDrawTimer > 0f && st.FallbackRevolverDrawDuration > 0.01f)
            {
                float rem = Mathf.Clamp01(st.FallbackRevolverDrawTimer / st.FallbackRevolverDrawDuration), rem2 = rem * rem;
                posOffset += new Vector3(0.025f * rem2, -0.175f * rem2, -0.045f * rem);
                eulerOffset += new Vector3(38f * rem2, -12f * rem, -24f * rem);
            }
            if (st.FallbackRevolverInspectTimer > 0f)
            {
                float t = 1f - Mathf.Clamp01(st.FallbackRevolverInspectTimer / RevolverInspectFallbackDur), lift = Mathf.Sin(t * Mathf.PI);
                float bounce = t > 0.84f ? Mathf.Sin((t - 0.84f) / 0.16f * Mathf.PI) * -7f : 0f;
                posOffset += new Vector3(-0.032f * lift, 0.052f * lift, 0.024f * lift);
                eulerOffset += new Vector3(-360f * Smooth01(t / 0.84f) + bounce, 14f * lift, -22f * lift);
            }
        }
    }
}
