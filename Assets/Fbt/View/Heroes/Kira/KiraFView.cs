using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Fbt.View
{
    /// <summary>
    /// Presentation for Yoshikage Kira F (<see cref="KiraF"/> — Second Bomb: Sheer Heart Attack):
    /// drives physical 3D rigid-body jump/dive pitch, windup crouch &amp; impact squash, flipped upside-down
    /// turtle-shell pose with furiously spinning treads, parabolic jump trajectory arc preview + locked landing
    /// zone decal, multi-layered 3D volumetric + ASBR inked anime detonation (3D plasma core, 3D hemispherical
    /// shockwave dome, 3D bouncing molten debris, staggered ASBR flipbook plumes, scorch crater, dynamic light),
    /// counterplay clang/flip/shatter cues, thermal lock-on brackets, and Kira left-hand gravity weight rings.
    /// </summary>
    internal sealed class KiraFView : IKiraAbilityView
    {
        const float TelegraphChatterRate = 2.15f;
        const float FuseChatterRate = 2.85f;
        const float FlippedTreadSpinRate = 2.55f;
        const float DeployPoseDuration = 0.30f;
        const float BlastWaveDuration = 0.82f;
        const float HeavyHandVoiceCooldown = 4.5f;
        const float KocchiVoiceCooldown = 1.85f;
        const float FlippedGroundLift = 0.63f;
        const int LeftTreadRibbonTag = 500;
        const int RightTreadRibbonTag = 501;
        const int PounceLeftRibbonTag = 502;
        const int PounceRightRibbonTag = 503;

        static readonly int IdBlastParams = Shader.PropertyToID("_BlastParams");
        static readonly int IdReticle = Shader.PropertyToID("_Reticle");
        static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int IdSecondColor = Shader.PropertyToID("_SecondColor");
        static readonly int IdInkColor = Shader.PropertyToID("_InkColor");

        static Material shaBlastMat;
        static Material shaExp01Mat;
        static Material shaReticleMat;
        static Mesh domeMesh;
        static Mesh shardMesh;
        static Mesh bottomQuadMesh;
        static Mesh flatXZMesh;
        static MaterialPropertyBlock blastMpb;
        static bool shaAssetsLoaded;
        static bool shaReloadHooked;

        static void EnsureShaAssets()
        {
            if (!shaReloadHooked)
            {
                shaReloadHooked = true;
#if UNITY_EDITOR
                AssemblyReloadEvents.beforeAssemblyReload += DisposeShaAssets;
#endif
            }
            if (!shaAssetsLoaded)
            {
                shaAssetsLoaded = true;
                var shader = Resources.Load<Shader>("Vfx/Kira/ShaBlast");
                if (shader != null)
                {
                    shaBlastMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                    var texExp01 = HudAssets.LoadTexture("Vfx/Kira/exp01");
                    if (texExp01 != null)
                    {
                        shaExp01Mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                        shaExp01Mat.SetTexture("_MainTex", texExp01);
                    }
                }
                var reticleShader = Resources.Load<Shader>("Vfx/Kira/ShaReticle");
                if (reticleShader != null)
                    shaReticleMat = new Material(reticleShader) { hideFlags = HideFlags.HideAndDontSave };
            }
            if (domeMesh == null) domeMesh = BuildHemisphereMesh("FbtShaShockDome", 28, 12);
            if (shardMesh == null) shardMesh = BuildShardMesh("FbtShaDebrisShard");
            if (bottomQuadMesh == null) bottomQuadMesh = BuildBottomAnchoredQuad("FbtShaBottomQuad");
            if (flatXZMesh == null) flatXZMesh = BuildFlatXZQuad("FbtShaFlatXZ");
        }

        internal static void DisposeShaAssets()
        {
            shaAssetsLoaded = false;
            ViewRuntimeUtils.DestroySafe(ref shaBlastMat);
            ViewRuntimeUtils.DestroySafe(ref shaExp01Mat);
            ViewRuntimeUtils.DestroySafe(ref shaReticleMat);
            ViewRuntimeUtils.DestroySafe(ref domeMesh);
            ViewRuntimeUtils.DestroySafe(ref shardMesh);
            ViewRuntimeUtils.DestroySafe(ref bottomQuadMesh);
            ViewRuntimeUtils.DestroySafe(ref flatXZMesh);
            blastMpb = null;
        }

        static void DrawReticleQuad(Vector3 center, float radius, float yawDeg, Vector4 reticleParams, Color primary, Color secondary, Color ink)
        {
            EnsureShaAssets();
            if (shaReticleMat == null || flatXZMesh == null || radius <= 0.01f || primary.a <= 0.004f)
                return;
            blastMpb ??= new MaterialPropertyBlock();
            blastMpb.Clear();
            blastMpb.SetVector(IdReticle, reticleParams);
            blastMpb.SetColor(IdBaseColor, primary);
            blastMpb.SetColor(IdSecondColor, secondary);
            blastMpb.SetColor(IdInkColor, ink);
            Camera camOverride = KiraWorldVfx.ActiveCamera != Camera.main ? KiraWorldVfx.ActiveCamera : null;
            float d = radius * 2f;
            Graphics.DrawMesh(
                flatXZMesh,
                Matrix4x4.TRS(center, Quaternion.Euler(0f, yawDeg, 0f), new Vector3(d, 1f, d)),
                shaReticleMat, 0, camOverride, 0, blastMpb, ShadowCastingMode.Off, receiveShadows: false);
        }

        internal static void DrawShaBlastReticle(Vector3 landGround, float blastMeters, float attackProgress, bool locked, float phase)
        {
            Color primary = locked ? new Color(1.05f, 0.20f, 0.22f, 0.96f) : new Color(0.95f, 0.72f, 0.24f, 0.86f);
            Color brass = new Color(1.02f, 0.80f, 0.34f, 1.0f);
            Color ink = new Color(0.05f, 0.02f, 0.07f, 1.0f);
            DrawReticleQuad(
                landGround + Vector3.up * 0.045f,
                blastMeters,
                yawDeg: locked ? 0f : phase * 18f,
                new Vector4(0f, attackProgress, locked ? 1f : 0f, phase),
                primary, brass, ink);
        }

        internal static void DrawShaFlippedSeal(Vector3 groundPos, float phase)
        {
            // Gunmetal-brass Killer Queen broken armor-gear palette (never neon Tron cyan!)
            Color brassGold = new Color(0.96f, 0.74f, 0.28f, 0.94f);
            Color sparkAmber = new Color(1.25f, 0.92f, 0.38f, 1.0f);
            Color ink = new Color(0.05f, 0.03f, 0.07f, 1.0f);
            DrawReticleQuad(
                groundPos + Vector3.up * 0.042f,
                0.92f,
                yawDeg: 0f,
                new Vector4(1f, phase, 0f, 0f),
                brassGold, sparkAmber, ink);
        }

        internal static void DrawKiraGravityCrater(Vector3 handPos, Vector3 handGround, float phase)
        {
            // Echoes Act 3 "3 FREEZE" shattered asphalt crater + bold dark-ink downward gravity speed-lines!
            Color fissurePlum = new Color(0.56f, 0.22f, 0.78f, 0.96f);
            Color stoneHighlight = new Color(0.72f, 0.56f, 0.82f, 1.0f);
            Color ink = new Color(0.04f, 0.02f, 0.07f, 1.0f);
            DrawReticleQuad(
                handGround + Vector3.up * 0.042f,
                0.94f,
                yawDeg: 0f,
                new Vector4(2f, phase, 1f, 0f),
                fissurePlum, stoneHighlight, ink);

            // 5 crisp dark-ink downward manga gravity speed-lines slamming Kira's left side into the cracked concrete!
            for (int i = 0; i < 5; i++)
            {
                float drop = Mathf.Repeat(phase * 2.1f + i * 0.20f, 1f);
                float ang = i * 1.2566f + 0.4f;
                float rOff = 0.20f + (i % 2) * 0.14f;
                Vector3 side = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * rOff;
                Vector3 top = handGround + side + Vector3.up * Mathf.Lerp(1.65f, 0.35f, drop);
                Vector3 bot = top - Vector3.up * 0.46f;
                Color lineCol = new Color(0.46f, 0.18f, 0.68f, Mathf.Sin(drop * Mathf.PI) * 0.90f);
                KiraWorldVfx.DrawStreak(bot, top, 0.072f, lineCol, KiraWorldVfx.InkPlum, cover: 0.92f);
            }
        }

        internal static void DrawThermalLockBrackets(Vector3 groundPos, bool isFocused, float pulse, float phase)
        {
            Color crimson = new Color(1.08f, 0.22f, 0.24f, isFocused ? 0.94f : 0.72f);
            Color brass = new Color(0.98f, 0.78f, 0.30f, 1.0f);
            Color ink = new Color(0.05f, 0.02f, 0.07f, 1.0f);
            float radius = isFocused ? 0.92f : 0.72f;
            float yaw = isFocused ? 45f : 0f;
            DrawReticleQuad(
                groundPos + Vector3.up * 0.045f,
                radius,
                yawDeg: yaw,
                new Vector4(3f, isFocused ? 1f : 0f, pulse, phase),
                crimson, brass, ink);
        }

        internal static void DrawMangaShockwave(Vector3 groundPos, float radius, float age, float seed, Color primary, Color secondary)
        {
            Color ink = new Color(0.06f, 0.02f, 0.07f, 1.0f);
            DrawReticleQuad(
                groundPos + Vector3.up * 0.058f,
                radius,
                yawDeg: seed * 29f,
                new Vector4(4f, Mathf.Clamp01(age), seed, 1f),
                primary, secondary, ink);
        }

        struct ActiveBlastWave
        {
            public Vector3 Center;
            public float BlastMeters;
            public float Elapsed;
            public float Duration;
            public BlastKind Kind;
            public float Seed;
        }

        enum BlastKind : byte
        {
            Detonation = 0,
            Deploy = 1,
            Recall = 2,
            Impact = 3,
            FlipBurst = 4,
            Shatter = 5,
        }

        struct ShaCrater
        {
            public Vector3 Center;
            public float Radius;
            public float Elapsed;
            public float Duration;
            public float Seed;
        }

        struct DebrisChunk
        {
            public Vector3 Pos;
            public Vector3 Vel;
            public Vector3 Axis;
            public float Angle;
            public float Spin;
            public float Scale;
            public float Age;
            public float Life;
            public bool Metallic;
        }

        readonly BrunoKatakanaVfx katakana;
        readonly KiraRibbonSystem ribbons;
        readonly List<ActiveBlastWave> activeBlasts = new List<ActiveBlastWave>(8);
        readonly List<ShaCrater> craters = new List<ShaCrater>(4);
        readonly List<DebrisChunk> debris = new List<DebrisChunk>(40);

        ShaStage lastObservedStage = ShaStage.Idle;
        bool wasShaChattering;
        bool spawnedTelegraphKata;
        bool hasPrevShaPos;
        int lastShaUnitId = -1;
        System.Numerics.Vector2 prevShaSimPos;
        float shaSmoothedSpeed;
        float treadSparkAccum;
        float flipSparkAccum;
        float hitFlashTimer;
        float lastInterceptDamage;
        float lastShaHp = -1f;

        bool wasLeftHandWeighted;
        float heavyHandVoiceCd;
        float kocchiVoiceCd;
        float heroVisualPhase;
        bool deployVoiceToggle;

        public KiraFView(BrunoKatakanaVfx katakana, KiraRibbonSystem ribbons)
            : this(null, katakana, ribbons) { }

        public KiraFView(KiraExplosionVfx _, BrunoKatakanaVfx katakana, KiraRibbonSystem ribbons)
        {
            this.katakana = katakana;
            this.ribbons = ribbons;
        }

        public void Clear()
        {
            activeBlasts.Clear();
            craters.Clear();
            debris.Clear();
            ResetShaTracking();
            wasLeftHandWeighted = false;
            heavyHandVoiceCd = 0f;
            kocchiVoiceCd = 0f;
            heroVisualPhase = 0f;
        }

        public void Dispose()
        {
            Clear();
        }

        void ResetShaTracking()
        {
            lastObservedStage = ShaStage.Idle;
            wasShaChattering = false;
            spawnedTelegraphKata = false;
            hasPrevShaPos = false;
            lastShaUnitId = -1;
            shaSmoothedSpeed = 0f;
            treadSparkAccum = 0f;
            flipSparkAccum = 0f;
            hitFlashTimer = 0f;
            lastInterceptDamage = 0f;
            lastShaHp = -1f;
            DetachAllShaRibbons();
        }

        void DetachAllShaRibbons()
        {
            ribbons?.Detach(LeftTreadRibbonTag);
            ribbons?.Detach(RightTreadRibbonTag);
            ribbons?.Detach(PounceLeftRibbonTag);
            ribbons?.Detach(PounceRightRibbonTag);
        }

        public bool StepHero(UnitViews owner, UnitViews.Entry e, Simulation world, Unit kira, bool hidden, float dt)
        {
            if (heavyHandVoiceCd > 0f)
                heavyHandVoiceCd = Mathf.Max(0f, heavyHandVoiceCd - dt);
            if (kocchiVoiceCd > 0f)
                kocchiVoiceCd = Mathf.Max(0f, kocchiVoiceCd - dt);

            if (kira == null || !kira.IsAlive)
            {
                wasLeftHandWeighted = false;
                return false;
            }

            bool weighted = kira.FindModifier<KiraLeftHandWeightModifier>() != null;
            if (weighted && !wasLeftHandWeighted && !hidden && heavyHandVoiceCd <= 0f)
            {
                heavyHandVoiceCd = HeavyHandVoiceCooldown;
                KiraAudioBank.PlayVoice(e, KiraAudioBank.VoiceFHeavyHand, KiraAudioBank.DefaultVoiceVolume * 0.92f);
            }
            wasLeftHandWeighted = weighted;
            return false;
        }

        public bool StepShaUnit(UnitViews owner, UnitViews.Entry e, Simulation world, Unit sha, bool hidden, float dt)
        {
            if (sha == null || !sha.IsAlive || hidden || e == null)
            {
                if (wasShaChattering && e?.Animation != null && e.Animation["attack_1"] is AnimationState prevSt)
                    prevSt.wrapMode = WrapMode.Once;
                ResetShaTracking();
                return false;
            }

            if (hitFlashTimer > 0f && dt > 0f)
                hitFlashTimer = Mathf.Max(0f, hitFlashTimer - dt);

            var curPos = sha.Position;
            if (hasPrevShaPos && lastShaUnitId == sha.Id)
            {
                float dist = System.Numerics.Vector2.Distance(curPos, prevShaSimPos);
                if (dt > 1e-4f)
                    shaSmoothedSpeed = Mathf.Lerp(shaSmoothedSpeed, dist / dt, Mathf.Clamp01(dt * 18f));
                if (lastShaHp > 0f && sha.Health < lastShaHp - 1f)
                    hitFlashTimer = 0.16f;
            }
            else
            {
                shaSmoothedSpeed = sha.MoveTarget.HasValue && !Simulation.IsEffectivelyStunned(sha) ? sha.CurrentMoveSpeed : 0f;
                hasPrevShaPos = true;
                lastShaUnitId = sha.Id;
                lastInterceptDamage = 0f;
            }
            prevShaSimPos = curPos;
            lastShaHp = sha.Health;

            var shaAb = SheerHeartAttackAbility.Of(sha);
            ShaStage stage = shaAb != null ? shaAb.Stage : ShaStage.Chasing;
            if (shaAb != null && shaAb.InterceptDamageTaken > lastInterceptDamage + 1f)
                hitFlashTimer = 0.22f;
            lastInterceptDamage = shaAb?.InterceptDamageTaken ?? 0f;

            bool stunned = Simulation.IsEffectivelyStunned(sha);
            bool knocked = sha.Knockback != null;
            float speedFrac = shaAb != null ? shaAb.SpeedFraction : 0f;
            bool chasingMarked = (shaAb != null && shaAb.IsChasingMarkedTarget(world)) || sha.CurrentMoveSpeed >= 470f;

            if (dt > 0f)
                UpdateShaTrailsAndSparks(e, sha, stage, stunned, knocked, chasingMarked, speedFrac, dt);

            lastObservedStage = stage;

            // 1. Flipped upside-down: treads churn helplessly in the air at high speed!
            if (stage == ShaStage.Flipped)
            {
                ClearChatterState(e);
                if (e.Animation != null)
                {
                    string spinClip = KiraLoadoutView.ResolveExactClip(e.Animation, "dash", "walk");
                    if (spinClip != null && e.Animation[spinClip] is AnimationState spinSt)
                    {
                        if (e.Clip != spinClip || !e.Animation.IsPlaying(spinClip))
                        {
                            e.Clip = spinClip;
                            spinSt.wrapMode = WrapMode.Loop;
                            e.Animation.CrossFade(spinClip, 0.05f);
                        }
                        spinSt.speed = (stunned ? 0.35f : FlippedTreadSpinRate) * sha.TimeScale;
                        return true;
                    }
                }
                return false;
            }

            // 2. Windup / Pouncing / Fuse: jaws chatter furiously!
            bool chattering = stage == ShaStage.Windup || stage == ShaStage.Pouncing || stage == ShaStage.Fuse;
            if (chattering)
            {
                float rate = stage == ShaStage.Fuse ? FuseChatterRate : TelegraphChatterRate;
                if (e.Animation != null)
                {
                    string atkClip = KiraLoadoutView.ResolveExactClip(e.Animation, "attack_1");
                    if (atkClip != null)
                    {
                        if (!wasShaChattering || e.Clip != atkClip || !e.Animation.IsPlaying(atkClip))
                        {
                            e.ActionBaseRate = rate;
                            e.ActionRemaining = Mathf.Max(0.14f, (shaAb?.TelegraphRemaining ?? 0.3f) + 0.08f);
                            UnitViews.PlayFromStart(e, atkClip, rate * sha.TimeScale, sha.TimeScale, fadeOverride: 0.04f);
                            e.ActionIgnoresInterrupt = true;
                        }
                        e.ActionBaseRate = stunned ? 0f : rate;
                        e.ActionRemaining = Mathf.Max(0.10f, (shaAb?.TelegraphRemaining ?? 0.2f) + 0.05f);
                        if (e.Animation[atkClip] is AnimationState st)
                        {
                            st.wrapMode = WrapMode.Loop;
                            st.speed = e.ActionBaseRate * sha.TimeScale;
                        }
                    }
                }
                wasShaChattering = true;
                return true;
            }

            ClearChatterState(e);

            // 3. Airborne hops or normal driving: spin treads dynamically.
            bool isHopping = stage == ShaStage.DeployHop || stage == ShaStage.RecoilHop || stage == ShaStage.RightingHop;
            bool isMoving = isHopping || (!stunned && !knocked && (shaSmoothedSpeed > 28f || sha.MoveTarget.HasValue));
            if (!isMoving) return false;

            if (e.Animation != null)
            {
                bool overdrive = chasingMarked || speedFrac >= 0.55f || isHopping;
                string moveClip = KiraLoadoutView.ResolveExactClip(e.Animation, overdrive ? "dash" : "walk", "walk");
                if (moveClip != null && e.Animation[moveClip] is AnimationState moveSt)
                {
                    float treadRate = isHopping
                        ? 2.05f
                        : Mathf.Lerp(0.72f, 2.25f, Mathf.Clamp01((sha.CurrentMoveSpeed - 180f) / 380f));
                    if (e.Clip != moveClip || !e.Animation.IsPlaying(moveClip))
                    {
                        e.Clip = moveClip;
                        moveSt.wrapMode = WrapMode.Loop;
                        e.Animation.CrossFade(moveClip, 0.08f);
                    }
                    moveSt.speed = treadRate * sha.TimeScale;
                    return true;
                }
            }

            return false;
        }

        void ClearChatterState(UnitViews.Entry e)
        {
            if (!wasShaChattering) return;
            wasShaChattering = false;
            spawnedTelegraphKata = false;
            if (e?.Animation != null && e.Animation["attack_1"] is AnimationState atkSt)
                atkSt.wrapMode = WrapMode.Once;
            UnitViews.ClearActionClip(e);
        }

        void UpdateShaTrailsAndSparks(
            UnitViews.Entry e,
            Unit sha,
            ShaStage stage,
            bool stunned,
            bool knocked,
            bool chasingMarked,
            float speedFrac,
            float dt)
        {
            Vector3 basePos = e.Transform != null ? e.Transform.position : WorldScale.ToWorld(sha.Position);
            Vector3 fwd = KiraLoadoutView.ResolveFlatForward(sha, e.Transform);
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            else right.Normalize();

            // Airborne pounce / deploy comet ribbons!
            if (stage == ShaStage.Pouncing || stage == ShaStage.DeployHop)
            {
                ribbons?.Detach(LeftTreadRibbonTag);
                ribbons?.Detach(RightTreadRibbonTag);
                Color arcCol = stage == ShaStage.Pouncing
                    ? new Color(1.0f, 0.56f, 0.22f, 1.0f)
                    : new Color(1.0f, 0.82f, 0.36f, 0.92f);
                float hw = stage == ShaStage.Pouncing ? 0.24f : 0.15f;
                Vector3 tail = basePos - fwd * 0.26f + Vector3.up * 0.20f;
                ribbons?.PushPoint(PounceLeftRibbonTag, tail - right * 0.22f, KiraRibbonStyle.GoldCoin, hw, 0.36f, arcCol, cover: 0.88f, boost: 1.75f, minStep: 0.05f);
                ribbons?.PushPoint(PounceRightRibbonTag, tail + right * 0.22f, KiraRibbonStyle.StandMagenta, hw, 0.36f, new Color(1.0f, 0.28f, 0.45f, 1.0f), cover: 0.88f, boost: 1.70f, minStep: 0.05f);

                treadSparkAccum += dt;
                if (treadSparkAccum >= 0.025f)
                {
                    treadSparkAccum = 0f;
                    float sideSign = (Time.frameCount & 1) == 0 ? -1f : 1f;
                    ribbons?.EmitStreakSpark(
                        tail + right * (sideSign * 0.22f),
                        -fwd * 3.8f + Vector3.down * 0.9f + right * (sideSign * 0.65f),
                        0.10f, 0.36f, 0.24f,
                        KiraWorldVfx.HdrBrightGold, KiraWorldVfx.InkCrimson, drag: 1.8f, gravity: 4.0f);
                }
                return;
            }

            ribbons?.Detach(PounceLeftRibbonTag);
            ribbons?.Detach(PounceRightRibbonTag);

            // Windup revving sparks behind treads!
            if (stage == ShaStage.Windup && !stunned)
            {
                ribbons?.Detach(LeftTreadRibbonTag);
                ribbons?.Detach(RightTreadRibbonTag);
                float gy = WorldScale.GroundY(basePos.x, basePos.z) + 0.06f;
                Vector3 rear = new Vector3(basePos.x, gy, basePos.z) - fwd * 0.26f;
                treadSparkAccum += dt;
                if (treadSparkAccum >= 0.040f)
                {
                    treadSparkAccum = 0f;
                    float sideSign = (Time.frameCount & 1) == 0 ? -1f : 1f;
                    ribbons?.EmitStreakSpark(
                        rear + right * (sideSign * 0.25f),
                        -fwd * 4.4f + Vector3.up * 2.2f + right * (sideSign * 0.8f),
                        0.075f, 0.26f, 0.20f,
                        KiraWorldVfx.HdrBrightGold, KiraWorldVfx.InkCrimson, drag: 2.2f, gravity: 7.5f);
                }
                return;
            }

            // Flipped upside-down short-circuit sparks!
            if (stage == ShaStage.Flipped)
            {
                ribbons?.Detach(LeftTreadRibbonTag);
                ribbons?.Detach(RightTreadRibbonTag);
                flipSparkAccum += dt;
                if (flipSparkAccum >= 0.085f)
                {
                    flipSparkAccum = 0f;
                    float ang = heroVisualPhase * 7.3f + Time.frameCount * 1.7f;
                    Vector3 outDir = new Vector3(Mathf.Cos(ang), 0.85f, Mathf.Sin(ang)).normalized;
                    ribbons?.EmitStreakSpark(
                        basePos + Vector3.up * 0.36f,
                        outDir * 3.1f,
                        0.07f, 0.24f, 0.24f,
                        KiraWorldVfx.HdrBubbleCyan, KiraWorldVfx.InkIndigo, drag: 2.6f, gravity: 7.0f);
                }
                return;
            }

            // Grounded tread ribbons while driving — heat & spark cadence ramp dramatically with real acceleration!
            if (stage == ShaStage.Chasing && shaSmoothedSpeed > 28f && !stunned && !knocked)
            {
                float gy = WorldScale.GroundY(basePos.x, basePos.z) + 0.055f;
                Vector3 rear = new Vector3(basePos.x, gy, basePos.z) - fwd * 0.24f;
                float heat = Mathf.Clamp01(speedFrac * 0.85f + (chasingMarked ? 0.25f : 0f));
                Color treadTint = Color.Lerp(new Color(0.95f, 0.78f, 0.45f, 0.45f), new Color(1.0f, 0.34f, 0.24f, 0.96f), heat);
                float hw = Mathf.Lerp(0.068f, 0.125f, heat);
                ribbons?.PushPoint(LeftTreadRibbonTag, rear - right * 0.25f, KiraRibbonStyle.GoldCoin, hw, Mathf.Lerp(0.18f, 0.30f, heat), treadTint, cover: 0.72f, boost: Mathf.Lerp(0.75f, 1.55f, heat), minStep: 0.08f);
                ribbons?.PushPoint(RightTreadRibbonTag, rear + right * 0.25f, KiraRibbonStyle.GoldCoin, hw, Mathf.Lerp(0.18f, 0.30f, heat), treadTint, cover: 0.72f, boost: Mathf.Lerp(0.75f, 1.55f, heat), minStep: 0.08f);

                treadSparkAccum += dt;
                float interval = Mathf.Lerp(0.19f, 0.042f, heat);
                if (treadSparkAccum >= interval)
                {
                    treadSparkAccum = 0f;
                    float sideSign = (Time.frameCount & 1) == 0 ? -1f : 1f;
                    ribbons?.EmitStreakSpark(
                        rear + right * (sideSign * 0.25f),
                        -fwd * Mathf.Lerp(1.6f, 4.2f, heat) + Vector3.up * Mathf.Lerp(1.0f, 2.0f, heat) + right * (sideSign * 0.55f),
                        Mathf.Lerp(0.055f, 0.095f, heat), Mathf.Lerp(0.16f, 0.32f, heat), 0.20f,
                        heat > 0.6f ? KiraWorldVfx.HdrCrimson : KiraWorldVfx.HdrBrightGold,
                        KiraWorldVfx.InkCrimson,
                        drag: 2.3f, gravity: 6.5f);
                }
            }
            else
            {
                ribbons?.Detach(LeftTreadRibbonTag);
                ribbons?.Detach(RightTreadRibbonTag);
            }
        }

        public void DrawShaLate(UnitViews owner, Simulation world, Unit sha, Unit ownUnit, bool hidden, float phase)
        {
            if (hidden || owner == null || sha == null || !sha.IsAlive) return;
            if (world != null && !UnitViews.IsUnitVisibleInView(world, sha, ownUnit)) return;

            KiraWorldVfx.EnsureSharedAssets();
            EnsureShaAssets();

            UnitViews.Entry shaEntry = (uint)sha.Id < (uint)owner.entries.Count ? owner.entries[sha.Id] : null;
            Vector3 basePos = shaEntry?.Transform != null ? shaEntry.Transform.position : WorldScale.ToWorld(sha.Position);
            Vector3 fwd = KiraLoadoutView.ResolveFlatForward(sha, shaEntry?.Transform);
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            else right.Normalize();

            Unit ownerHero = world != null ? world.GetUnit(sha.OwnerUnitId) : null;
            var kiraF = KiraF.Of(ownerHero);
            var shaAb = SheerHeartAttackAbility.Of(sha);
            ShaStage stage = shaAb != null ? shaAb.Stage : ShaStage.Chasing;
            float prog = shaAb != null ? shaAb.StageProgress : 0f;
            bool stunned = Simulation.IsEffectivelyStunned(sha);
            bool knocked = sha.Knockback != null;

            float groundY = WorldScale.GroundY(basePos.x, basePos.z);
            float heightAboveGround = Mathf.Max(0f, basePos.y - groundY);

            // 1. Dynamic 3D Rigid-Body Pose: Jump Pitch, Windup Crouch, Impact Squash, Knockback Tumble & Flipped Upside-Down!
            Vector3 renderPos = basePos;
            Quaternion baseRot = Quaternion.LookRotation(fwd, Vector3.up);
            Quaternion poseRot = baseRot;
            Vector3 poseScale = Vector3.one;

            switch (stage)
            {
                case ShaStage.DeployHop:
                {
                    float pitch = Mathf.Lerp(-30f, 26f, prog);
                    poseRot = baseRot * Quaternion.Euler(pitch, 0f, 0f);
                    float stretch = Mathf.Sin(prog * Mathf.PI);
                    poseScale = new Vector3(1f - 0.05f * stretch, 1f + 0.06f * stretch, 1f + 0.09f * stretch);
                    break;
                }
                case ShaStage.Windup:
                {
                    float coil = Mathf.SmoothStep(0f, 1f, prog);
                    float jitterAmp = Mathf.Lerp(0.014f, 0.032f, coil);
                    if (!stunned)
                    {
                        renderPos += new Vector3(
                            Mathf.Sin(phase * 86f) * jitterAmp,
                            Mathf.Abs(Mathf.Cos(phase * 104f)) * (jitterAmp * 0.4f),
                            Mathf.Cos(phase * 94f) * jitterAmp);
                    }
                    poseRot = baseRot * Quaternion.Euler(Mathf.Lerp(-4f, -18f, coil), 0f, 0f);
                    poseScale = new Vector3(
                        Mathf.Lerp(1.0f, 1.15f, coil),
                        Mathf.Lerp(1.0f, 0.76f, coil),
                        Mathf.Lerp(1.0f, 1.12f, coil));
                    if (!spawnedTelegraphKata && !stunned)
                    {
                        spawnedTelegraphKata = true;
                        SpawnTelegraphKatakana(basePos, fwd);
                    }
                    break;
                }
                case ShaStage.Pouncing:
                {
                    // Dramatic upward launch -> apex level -> steep nose-down slam dive!
                    float pitch = Mathf.Lerp(-44f, 50f, prog);
                    poseRot = baseRot * Quaternion.Euler(pitch, 0f, 0f);
                    float airArc = Mathf.Sin(prog * Mathf.PI);
                    poseScale = new Vector3(1f - 0.07f * airArc, 1f + 0.09f * airArc, 1f + 0.14f * airArc);
                    break;
                }
                case ShaStage.Fuse:
                {
                    float impactSquash = Mathf.Exp(-prog * 5.0f);
                    float swell = prog * prog * 0.18f;
                    float jitterAmp = Mathf.Lerp(0.025f, 0.048f, prog);
                    renderPos += new Vector3(
                        Mathf.Sin(phase * 118f) * jitterAmp,
                        Mathf.Abs(Mathf.Cos(phase * 136f)) * (jitterAmp * 0.5f),
                        Mathf.Cos(phase * 124f) * jitterAmp);
                    poseScale = new Vector3(
                        1f + 0.22f * impactSquash + swell,
                        1f - 0.28f * impactSquash + swell * 0.85f,
                        1f + 0.20f * impactSquash + swell);
                    break;
                }
                case ShaStage.RecoilHop:
                {
                    float pitch = Mathf.Lerp(-36f, 14f, prog);
                    poseRot = baseRot * Quaternion.Euler(pitch, 0f, 0f);
                    break;
                }
                case ShaStage.Flipped:
                {
                    if (knocked && sha.Knockback != null)
                    {
                        float kProg = sha.Knockback.Duration > 1e-4f
                            ? Mathf.Clamp01(sha.Knockback.Elapsed / sha.Knockback.Duration)
                            : 1f;
                        // Tumble onto its back through the air!
                        float roll = Mathf.Lerp(0f, 180f, Mathf.SmoothStep(0f, 1f, kProg));
                        float pitch = -Mathf.Sin(kProg * Mathf.PI) * 58f;
                        renderPos.y += Mathf.Lerp(0f, FlippedGroundLift, kProg);
                        poseRot = baseRot * Quaternion.Euler(pitch, 0f, roll);
                    }
                    else
                    {
                        // Completely inverted on its turtle shell, rocking helplessly!
                        float rock = Mathf.Sin(phase * 14f) * 14f;
                        float pitchRock = Mathf.Cos(phase * 10.5f) * 7f;
                        renderPos.y = groundY + FlippedGroundLift + Mathf.Abs(Mathf.Sin(phase * 14f)) * 0.03f;
                        poseRot = baseRot * Quaternion.Euler(pitchRock, 0f, 180f + rock);
                    }
                    break;
                }
                case ShaStage.RightingHop:
                {
                    float roll = Mathf.Lerp(180f, 0f, Mathf.SmoothStep(0f, 1f, prog));
                    float lift = Mathf.Lerp(FlippedGroundLift, 0f, prog);
                    renderPos.y += lift;
                    poseRot = baseRot * Quaternion.Euler(0f, 0f, roll);
                    break;
                }
                default:
                {
                    if (knocked && sha.Knockback != null)
                    {
                        float kProg = sha.Knockback.Duration > 1e-4f
                            ? Mathf.Clamp01(sha.Knockback.Elapsed / sha.Knockback.Duration)
                            : 1f;
                        // Punched / punted backward flip-tumble!
                        float tumblePitch = -kProg * 360f;
                        poseRot = baseRot * Quaternion.Euler(tumblePitch, 0f, Mathf.Sin(kProg * Mathf.PI) * 24f);
                    }
                    else if (shaSmoothedSpeed > 28f && !stunned)
                    {
                        float spdFrac = shaAb != null ? shaAb.SpeedFraction : 0f;
                        float bobAmp = Mathf.Lerp(0.010f, 0.032f, spdFrac);
                        float freq = Mathf.Lerp(10f, 24f, spdFrac);
                        float bob = Mathf.Abs(Mathf.Sin(phase * freq)) * bobAmp;
                        renderPos.y += bob;
                        // Aggressive nose-down lean builds visibly as SHA accelerates to top overdrive speed!
                        poseRot = baseRot * Quaternion.Euler(Mathf.Lerp(1.5f, 10.5f, spdFrac), 0f, Mathf.Sin(phase * freq) * Mathf.Lerp(1.5f, 3.8f, spdFrac));
                    }
                    break;
                }
            }

            if (shaEntry?.Transform != null)
            {
                shaEntry.Transform.SetPositionAndRotation(renderPos, poseRot);
                shaEntry.Transform.localScale = poseScale;
            }

            // 2. Crisp Ground Drop Shadow whenever SHA is airborne (makes leap height unmistakable!)
            if (heightAboveGround > 0.06f)
            {
                float shadowScale = Mathf.Lerp(0.68f, 0.34f, Mathf.Clamp01(heightAboveGround / 1.8f));
                float shadowAlpha = Mathf.Lerp(0.62f, 0.24f, Mathf.Clamp01(heightAboveGround / 1.8f));
                KiraWorldVfx.DrawGroundShadow(new Vector3(basePos.x, groundY + 0.025f, basePos.z), shadowScale, shadowAlpha);
            }

            // 3. Bone-calibrated HDR Crimson-Gold Skull Eyes + Hit / Poise Flash!
            bool isAttacking = shaAb != null && shaAb.IsAttackingStage;
            bool chasingMarked = shaAb != null && shaAb.IsChasingMarkedTarget(world);
            float attackProgress = 0f;
            if (isAttacking && kiraF != null)
                attackProgress = Mathf.Clamp01(1f - shaAb.TelegraphRemaining / Mathf.Max(0.15f, kiraF.TelegraphDuration));

            if (stage != ShaStage.Flipped)
            {
                float spdFrac = shaAb != null ? shaAb.SpeedFraction : 0f;
                float eyePulse = stunned ? 0.35f : isAttacking
                    ? 1.0f
                    : Mathf.Lerp(0.68f, 1.0f, spdFrac) * (0.90f + 0.10f * Mathf.Sin(phase * Mathf.Lerp(7f, 18f, spdFrac)));
                var eyeColor = Color.Lerp(KiraWorldVfx.HdrCrimson, KiraWorldVfx.HdrBrightGold, Mathf.Max(attackProgress * 0.85f, spdFrac * 0.45f));
                eyeColor.a = Mathf.Clamp01(eyePulse);
                Vector3 headPos = KiraWorldVfx.ResolveShaHeadPos(shaEntry, renderPos, fwd) + fwd * 0.08f + Vector3.up * 0.04f;
                float eyeSz = 0.22f + spdFrac * 0.14f + attackProgress * 0.36f;
                for (int side = -1; side <= 1; side += 2)
                    KiraWorldVfx.DrawGlint(headPos + right * (0.105f * side), eyeSz, eyeColor, roll: side * 12f, cover: 0.55f, contrast: KiraWorldVfx.InkCrimson);
            }
            else
            {
                // Flipped upside-down cracked asphalt seal & broken mechanical gear arcs!
                Vector3 groundPos = new Vector3(basePos.x, groundY, basePos.z);
                DrawShaFlippedSeal(groundPos, phase);
                // Crisp angled comic electric sparks snapping off the upturned treads
                Color sparkCol = Color.Lerp(KiraWorldVfx.HdrBubbleCyan, KiraWorldVfx.HdrBrightGold, 0.5f + 0.5f * Mathf.Sin(phase * 14f));
                for (int d = 0; d < 2; d++)
                {
                    float a = phase * 6.5f + d * Mathf.PI;
                    Vector3 orb = new Vector3(basePos.x + Mathf.Cos(a) * 0.40f, groundY + 0.74f, basePos.z + Mathf.Sin(a) * 0.40f);
                    KiraWorldVfx.DrawGlint(orb, 0.24f, sparkCol, roll: a * Mathf.Rad2Deg, cover: 0.45f, contrast: KiraWorldVfx.InkIndigo);
                }
            }

            if (hitFlashTimer > 0f)
            {
                float hf = hitFlashTimer / 0.22f;
                Color flashCol = new Color(2.4f, 2.2f, 1.8f, Mathf.Clamp01(hf));
                KiraWorldVfx.DrawGlint(renderPos + Vector3.up * 0.32f, 0.85f * (0.5f + 0.5f * hf), flashCol, roll: phase * 120f, cover: 0.4f, contrast: KiraWorldVfx.InkCrimson);
            }

            // 4. Windup / Pouncing / Fuse: Stylized JoJo Bomb-Sight Reticle + 3D Parabolic Jump Arc!
            if (isAttacking && shaAb != null)
            {
                float blastSimRadius = kiraF != null ? shaAb.EffectiveBlastRadius(ownerHero, kiraF) : 340f;
                float blastMeters = blastSimRadius * WorldScale.MetersPerUnit;
                Vector3 startWorld = WorldScale.ToWorld(shaAb.StartPosition);
                Vector3 landWorld = WorldScale.ToWorld(shaAb.LandPosition);
                Vector3 landGround = new Vector3(landWorld.x, WorldScale.GroundY(landWorld.x, landWorld.z), landWorld.z);
                float peakMeters = (kiraF != null ? kiraF.PounceHeight : 160f) * WorldScale.MetersPerUnit;
                bool locked = shaAb.TrajectoryLocked || stage != ShaStage.Windup;

                // Bespoke black-inked optical bomb-sight reticle with Killer Queen skull seal & diagonal hatch band!
                DrawShaBlastReticle(landGround, blastMeters, attackProgress, locked, phase);

                // Draw parabolic 3D jump trajectory arc during Windup and Pouncing!
                if (stage == ShaStage.Windup || (stage == ShaStage.Pouncing && prog < 0.88f))
                {
                    float startT = stage == ShaStage.Pouncing ? prog : 0f;
                    DrawPounceArcPreview(startWorld, landGround, peakMeters, startT, locked, phase);
                }
                if (stage == ShaStage.Pouncing && prog > 0.04f)
                {
                    DrawPounceWakeStreaks(startWorld, landGround, peakMeters, prog, phase);
                }

                // During Fuse: violent inward sparks + swelling bright core flare on SHA right before detonation!
                if (stage == ShaStage.Fuse)
                {
                    float fuseR = Mathf.Lerp(blastMeters * 0.48f, 0.16f, prog);
                    for (int i = 0; i < 6; i++)
                    {
                        var ray = Quaternion.Euler(0f, i * 60f + prog * 70f, 0f) * Vector3.forward;
                        var sp = landGround + ray * fuseR + Vector3.up * (0.14f + prog * 0.28f);
                        KiraWorldVfx.DrawStreak(sp, sp + ray * 0.48f, 0.15f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.InkCrimson, cover: 0.78f);
                    }
                    KiraWorldVfx.DrawGlint(renderPos + Vector3.up * 0.34f, Mathf.Lerp(0.75f, 1.85f, prog), KiraWorldVfx.HdrBrightGold, roll: prog * 95f, cover: 0.65f, contrast: KiraWorldVfx.InkCrimson);
                }
            }
        }

        internal static void DrawPounceArcPreview(Vector3 startPos, Vector3 landGround, float peakMeters, float startT, bool locked, float phase)
        {
            const int Segments = 8;
            float span = Mathf.Max(0.05f, 0.98f - startT);
            float scroll = Mathf.Repeat(phase * (locked ? 1.20f : 0.75f), 1f);
            Color baseCol = locked ? new Color(1.22f, 0.22f, 0.22f, 0.96f) : new Color(1.10f, 0.78f, 0.26f, 0.80f);
            Color tipCol = new Color(1.42f, 0.90f, 0.28f, 0.98f);

            for (int i = 0; i < Segments; i++)
            {
                float u0 = (i + scroll * 0.35f) / Segments;
                float u1 = (i + 0.68f + scroll * 0.35f) / Segments;
                if (u0 >= 0.98f) continue;
                u1 = Mathf.Min(0.99f, u1);
                if (u1 <= u0 + 0.02f) continue;

                float t0 = startT + span * u0;
                float t1 = startT + span * u1;
                Vector3 p0 = EvalArcPoint(startPos, landGround, peakMeters, t0);
                Vector3 p1 = EvalArcPoint(startPos, landGround, peakMeters, t1);

                // Bold ink-outlined manga trajectory darts clearly readable in both bright daylight and night!
                float arcEnv = Mathf.Sin(Mathf.Clamp01((u0 + u1) * 0.5f) * Mathf.PI);
                float width = (locked ? 0.19f : 0.135f) * (0.72f + 0.42f * arcEnv);
                Color segCol = Color.Lerp(baseCol, tipCol, Mathf.Pow(u1, 1.25f) * (locked ? 0.82f : 0.40f));
                segCol.a = locked ? 0.96f : 0.76f;
                KiraWorldVfx.DrawStreak(p1, p0, width, segCol, KiraWorldVfx.InkCrimson, cover: 0.94f);
            }
        }

        internal static void DrawPounceWakeStreaks(Vector3 startPos, Vector3 landGround, float peakMeters, float currentT, float phase)
        {
            const int WakeSegs = 6;
            float tailStart = Mathf.Max(0f, currentT - 0.48f);
            for (int i = 0; i < WakeSegs; i++)
            {
                float f0 = i / (float)WakeSegs;
                float f1 = (i + 1) / (float)WakeSegs;
                float t0 = Mathf.Lerp(tailStart, currentT, f0);
                float t1 = Mathf.Lerp(tailStart, currentT, f1);
                Vector3 p0 = EvalArcPoint(startPos, landGround, peakMeters, t0);
                Vector3 p1 = EvalArcPoint(startPos, landGround, peakMeters, t1);
                Color col = Color.Lerp(KiraWorldVfx.HdrCrimson, KiraWorldVfx.HdrBrightGold, f1);
                col.a = f1 * 0.95f;
                KiraWorldVfx.DrawStreak(p1, p0, Mathf.Lerp(0.10f, 0.30f, f1), col, KiraWorldVfx.InkCrimson, cover: 0.80f);
            }
            Vector3 jetPos = EvalArcPoint(startPos, landGround, peakMeters, Mathf.Max(0f, currentT - 0.04f));
            KiraWorldVfx.DrawGlint(jetPos, 0.68f, KiraWorldVfx.HdrBrightGold, roll: phase * 140f, cover: 0.60f, contrast: KiraWorldVfx.InkCrimson);
        }

        static Vector3 EvalArcPoint(Vector3 startPos, Vector3 landGround, float peakMeters, float t)
        {
            Vector3 p = Vector3.Lerp(startPos, landGround, t);
            float baseGround = Mathf.Lerp(startPos.y, landGround.y, t);
            p.y = baseGround + 0.24f + 4f * peakMeters * t * (1f - t);
            return p;
        }

        public void DrawHeroLate(UnitViews owner, UnitViews.Entry e, Simulation world, Unit kira, Unit ownUnit, float dt, bool paused)
        {
            if (owner == null || world == null || kira == null) return;
            float stepDt = paused ? 0f : dt;
            heroVisualPhase += stepDt;

            var kiraF = KiraF.Of(kira);
            var sha = kiraF?.GetActiveSha(world);
            int focusedId = sha != null && UnitViews.IsUnitVisibleInView(world, sha, ownUnit)
                ? kiraF.FocusedTargetId : -1;

            // 1. Heat Mark (rising thermal seal) & Active Prey Lock-On reticle!
            if (kira.IsAlive)
            {
                for (int i = 0; i < world.Units.Count; i++)
                {
                    var target = world.Units[i];
                    if (target == null || !target.IsAlive || !world.AreHostile(kira, target) || target.SharesOwnerHealth)
                        continue;

                    var heatMark = KiraHeatMarkModifier.Of(target);
                    bool marked = heatMark != null && (heatMark.Caster == null || heatMark.Caster.Id == kira.Id);
                    bool isFocused = target.Id == focusedId;
                    if (!marked && !isFocused)
                        continue;

                    if (!UnitViews.IsUnitVisibleInView(world, target, ownUnit))
                        continue;

                    Vector3 targetPos = (uint)target.Id < (uint)owner.entries.Count && owner.entries[target.Id]?.Transform != null
                        ? owner.entries[target.Id].Transform.position
                        : WorldScale.ToWorld(target.Position);
                    Vector3 groundPos = new Vector3(targetPos.x, WorldScale.GroundY(targetPos.x, targetPos.z) + 0.042f, targetPos.z);

                    float pulseRate = isFocused ? 9.5f : 4.0f;
                    float pulse = 0.5f + 0.5f * Mathf.Sin(heroVisualPhase * pulseRate + target.Id * 0.9f);
                    if (isFocused)
                        DrawThermalLockBrackets(groundPos, isFocused: true, pulse: pulse, phase: heroVisualPhase);
                    else if (marked)
                        DrawThermalLockBrackets(groundPos, isFocused: false, pulse: pulse, phase: heroVisualPhase);
                }
            }

            // 2. Left-Hand Gravity Weight Crater (Echoes Act 3 shattered concrete + downward ink force lines!)
            if (kira.IsAlive && e != null && !e.HiddenByFog && kira.FindModifier<KiraLeftHandWeightModifier>() != null)
            {
                Vector3 fwd = KiraLoadoutView.ResolveFlatForward(kira, e.Transform);
                Vector3 leftHand = KiraWorldVfx.ResolveLeftHandPos(e, kira, fwd);
                Vector3 handGround = new Vector3(leftHand.x, WorldScale.GroundY(leftHand.x, leftHand.z), leftHand.z);
                DrawKiraGravityCrater(leftHand, handGround, heroVisualPhase);
            }

            // 3. Scorch craters, 3D molten debris & multi-layered volumetric SHA detonations!
            for (int i = craters.Count - 1; i >= 0; i--)
            {
                var c = craters[i];
                c.Elapsed += stepDt;
                if (c.Elapsed >= c.Duration) { craters.RemoveAt(i); continue; }
                craters[i] = c;
                KiraWorldVfx.DrawScorchCrater(c.Center, c.Radius, c.Elapsed / c.Duration, c.Seed, 1.75f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrCrimson);
            }

            StepAndDrawDebris(stepDt);
            StepAndDrawBlastWaves(stepDt);
        }

        void StepAndDrawDebris(float dt)
        {
            if (debris.Count == 0) return;
            EnsureShaAssets();
            if (shaBlastMat == null || shardMesh == null) return;

            blastMpb ??= new MaterialPropertyBlock();
            Camera camOverride = KiraWorldVfx.ActiveCamera != Camera.main ? KiraWorldVfx.ActiveCamera : null;

            for (int i = debris.Count - 1; i >= 0; i--)
            {
                var d = debris[i];
                d.Age += dt;
                if (d.Age >= d.Life)
                {
                    debris.RemoveAt(i);
                    continue;
                }
                if (dt > 0f)
                {
                    d.Vel.y -= 16.5f * dt;
                    d.Pos += d.Vel * dt;
                    d.Angle += d.Spin * dt;
                    float gy = WorldScale.GroundY(d.Pos.x, d.Pos.z) + d.Scale * 0.45f;
                    if (d.Pos.y < gy && d.Vel.y < 0f)
                    {
                        d.Pos.y = gy;
                        d.Vel.y = -d.Vel.y * 0.38f;
                        d.Vel.x *= 0.62f;
                        d.Vel.z *= 0.62f;
                        d.Spin *= 0.65f;
                    }
                }
                debris[i] = d;

                if (FogOfWarView.IsActive && FogOfWarView.SampleSmoothVisibility(WorldScale.ToSim(d.Pos)) <= 0.03f)
                    continue;

                float t = Mathf.Clamp01(d.Age / Mathf.Max(0.05f, d.Life));
                blastMpb.Clear();
                blastMpb.SetVector(IdBlastParams, new Vector4(2f, t, i * 0.73f, d.Metallic ? 1.85f : 2.35f));
                blastMpb.SetColor(IdBaseColor, d.Metallic ? KiraWorldVfx.HdrBubbleCyan : KiraWorldVfx.HdrBrightGold);
                blastMpb.SetColor(IdSecondColor, d.Metallic ? KiraWorldVfx.HdrViolet : KiraWorldVfx.HdrCrimson);
                blastMpb.SetColor(IdInkColor, d.Metallic ? new Color(0.10f, 0.18f, 0.30f, 1f) : new Color(0.09f, 0.04f, 0.06f, 1f));
                Quaternion rot = Quaternion.AngleAxis(d.Angle, d.Axis);
                Graphics.DrawMesh(
                    shardMesh,
                    Matrix4x4.TRS(d.Pos, rot, new Vector3(d.Scale * 1.15f, d.Scale * 0.72f, d.Scale * 1.35f)),
                    shaBlastMat, 0, camOverride, 0, blastMpb, ShadowCastingMode.Off, receiveShadows: false);
            }
        }

        void StepAndDrawBlastWaves(float dt)
        {
            if (activeBlasts.Count == 0) return;

            for (int i = activeBlasts.Count - 1; i >= 0; i--)
            {
                var b = activeBlasts[i];
                b.Elapsed += dt;
                if (b.Elapsed >= b.Duration)
                {
                    activeBlasts.RemoveAt(i);
                    continue;
                }
                activeBlasts[i] = b;

                float t = Mathf.Clamp01(b.Elapsed / Mathf.Max(0.05f, b.Duration));
                if (FogOfWarView.IsActive && FogOfWarView.SampleSmoothVisibility(WorldScale.ToSim(b.Center)) <= 0.03f)
                    continue;

                switch (b.Kind)
                {
                    case BlastKind.Detonation:
                        DrawFullShaDetonation(b.Center, b.BlastMeters, t, b.Seed);
                        break;

                    case BlastKind.Deploy:
                    case BlastKind.Recall:
                    {
                        float inv = 1f - t;
                        float ease = 1f - inv * inv;
                        bool recall = b.Kind == BlastKind.Recall;
                        Color col = recall ? new Color(0.82f, 0.34f, 0.96f, inv * 0.95f) : new Color(1.02f, 0.78f, 0.32f, inv * 0.95f);
                        DrawMangaShockwave(b.Center, recall ? Mathf.Lerp(1.05f, 0.20f, ease) : Mathf.Lerp(0.22f, 1.15f, ease), t, b.Seed, col, KiraWorldVfx.HdrBrightGold);
                        KiraWorldVfx.DrawGlint(b.Center + Vector3.up * 0.34f, 1.25f * Mathf.Sin(t * Mathf.PI), col, roll: 24f * t, cover: 0.55f, contrast: KiraWorldVfx.InkPlum);
                        break;
                    }

                    case BlastKind.Impact:
                    {
                        float inv = 1f - t;
                        float ease = 1f - inv * inv;
                        Color col = Color.Lerp(new Color(1.05f, 0.78f, 0.30f, 1f), new Color(1.05f, 0.24f, 0.22f, 1f), t);
                        col.a = inv * 0.90f;
                        DrawMangaShockwave(b.Center, Mathf.Lerp(0.26f, 1.35f, ease), t, b.Seed, col, KiraWorldVfx.HdrBrightGold);
                        break;
                    }

                    case BlastKind.FlipBurst:
                    {
                        float inv = 1f - t;
                        float ease = 1f - inv * inv;
                        Color col = Color.Lerp(new Color(0.45f, 0.82f, 1.05f, 1f), new Color(1.05f, 0.84f, 0.34f, 1f), t);
                        col.a = inv * 0.96f;
                        DrawMangaShockwave(b.Center, Mathf.Lerp(0.28f, 1.85f, ease), t, b.Seed, col, KiraWorldVfx.HdrBrightGold);
                        if (t < 0.55f)
                            KiraWorldVfx.DrawGlint(b.Center + Vector3.up * 0.45f, 1.95f * (1f - t / 0.55f), col, roll: b.Seed * 23f, cover: 0.65f, contrast: KiraWorldVfx.InkIndigo);
                        break;
                    }

                    case BlastKind.Shatter:
                    {
                        float inv = 1f - t;
                        float ease = 1f - inv * inv;
                        Vector3 groundPos = new Vector3(b.Center.x, WorldScale.GroundY(b.Center.x, b.Center.z), b.Center.z);
                        Color ringCol = Color.Lerp(new Color(0.48f, 0.84f, 1.08f, 1f), new Color(0.95f, 0.32f, 0.75f, 1f), t);
                        ringCol.a = inv * 0.95f;
                        DrawMangaShockwave(groundPos, Mathf.Lerp(0.28f, 2.25f, ease), t, b.Seed, ringCol, KiraWorldVfx.HdrBrightGold);
                        KiraWorldVfx.DrawExplosionAir(groundPos + Vector3.up * (0.55f + ease * 0.55f), 2.35f, t, hdrBoost: 1.55f, rollDeg: b.Seed * 17f, tint: new Color(0.68f, 0.85f, 1.15f, 0.90f));
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Renders Sheer Heart Attack's signature multi-layered 3D volumetric + ASBR inked manga detonation.
        /// Exposed internally so the Unity Editor visual audit harness can inspect exact frames at any age.
        /// </summary>
        internal static void DrawFullShaDetonation(Vector3 center, float blastMeters, float t, float seed)
        {
            KiraWorldVfx.EnsureSharedAssets();
            EnsureShaAssets();

            float inv = 1f - t;
            float ease = 1f - inv * inv;
            float fastEase = 1f - inv * inv * inv;
            Vector3 groundPos = new Vector3(center.x, WorldScale.GroundY(center.x, center.z), center.z);
            Camera camOverride = KiraWorldVfx.ActiveCamera != Camera.main ? KiraWorldVfx.ActiveCamera : null;
            Quaternion camRot = KiraWorldVfx.CameraRotation;

            // Layer 1: Tight Volcanic 3D Plasma Ignition Heart (t = 0.00..0.24) — punchy early 3D volume, zero white washout!
            if (t < 0.25f && shaBlastMat != null && KiraWorldVfx.SphereMesh != null)
            {
                float ct = t / 0.25f;
                float cEase = 1f - (1f - ct) * (1f - ct);
                float coreDiameter = Mathf.Lerp(0.55f, blastMeters * 1.10f, cEase);
                blastMpb ??= new MaterialPropertyBlock();
                blastMpb.Clear();
                blastMpb.SetVector(IdBlastParams, new Vector4(0f, ct, seed, 1.85f));
                blastMpb.SetColor(IdBaseColor, new Color(1.95f, 1.05f, 0.26f, 0.95f));
                blastMpb.SetColor(IdSecondColor, new Color(1.65f, 0.20f, 0.52f, 0.95f));
                blastMpb.SetColor(IdInkColor, new Color(0.14f, 0.02f, 0.08f, 1.0f));
                Vector3 corePos = groundPos + Vector3.up * (coreDiameter * 0.34f + cEase * 0.16f);
                Graphics.DrawMesh(
                    KiraWorldVfx.SphereMesh,
                    Matrix4x4.TRS(corePos, Quaternion.Euler(0f, seed * 41f + ct * 42f, 0f), new Vector3(coreDiameter, coreDiameter * 0.85f, coreDiameter)),
                    shaBlastMat, 0, camOverride, 0, blastMpb, ShadowCastingMode.Off, receiveShadows: false);
            }

            // Layer 2: Crystal-Clear 3D Hemispherical Shockwave Rim Dome (t = 0.00..0.36) — transparent interior, sharp ground Mach lip!
            if (t < 0.38f && shaBlastMat != null && domeMesh != null)
            {
                float dtNorm = t / 0.38f;
                float dEase = 1f - Mathf.Pow(1f - dtNorm, 2.6f);
                float domeR = Mathf.Lerp(0.45f, blastMeters * 1.04f, dEase);
                float domeH = domeR * Mathf.Lerp(0.62f, 0.44f, dEase);
                blastMpb ??= new MaterialPropertyBlock();
                blastMpb.Clear();
                blastMpb.SetVector(IdBlastParams, new Vector4(1f, dtNorm, seed * 1.3f, 1.40f));
                blastMpb.SetColor(IdBaseColor, new Color(1.65f, 0.88f, 0.26f, 0.72f));
                blastMpb.SetColor(IdSecondColor, new Color(1.38f, 0.18f, 0.44f, 0.72f));
                blastMpb.SetColor(IdInkColor, new Color(0.16f, 0.02f, 0.07f, 1.0f));
                Graphics.DrawMesh(
                    domeMesh,
                    Matrix4x4.TRS(groundPos + Vector3.up * 0.03f, Quaternion.Euler(0f, seed * 29f, 0f), new Vector3(domeR, domeH, domeR)),
                    shaBlastMat, 0, camOverride, 0, blastMpb, ShadowCastingMode.Off, receiveShadows: false);
            }

            // Layer 3: Camera-Aligned ASBR exp01 Wide Ground Fire Spread (ZERO edge-on pancake under 52° game camera!)
            if (shaExp01Mat != null && bottomQuadMesh != null)
            {
                float groundW = blastMeters * Mathf.Lerp(1.55f, 2.35f, fastEase);
                float groundH = groundW * 0.62f;
                blastMpb ??= new MaterialPropertyBlock();
                blastMpb.Clear();
                blastMpb.SetVector(IdBlastParams, new Vector4(3f, t, seed, 2.15f));
                blastMpb.SetColor(IdBaseColor, Color.white);
                Graphics.DrawMesh(
                    bottomQuadMesh,
                    Matrix4x4.TRS(groundPos + Vector3.up * 0.08f, camRot, new Vector3(groundW, groundH, 1f)),
                    shaExp01Mat, 0, camOverride, 0, blastMpb, ShadowCastingMode.Off, receiveShadows: false);
            }

            // Layer 4: Sculpted 5-Lobe 3D Cluster of Staggered ASBR Fireball/Smoke Plumes (exp02.png) filling full 340u blast!
            // 4a: Tall central rising fiery crown -> inked manga smoke mushroom
            float mainDia = blastMeters * Mathf.Lerp(1.28f, 2.08f, ease);
            Vector3 mainPos = groundPos + Vector3.up * (0.76f + ease * 1.65f);
            KiraWorldVfx.DrawExplosionAir(mainPos, mainDia, age: t, hdrBoost: 2.15f, rollDeg: seed * 27f);

            // 4b..4e: Four 90°-spaced flanking ground-hugging fire lobes for huge asymmetric 3D volume!
            float baseYaw = seed * 1.618f;
            for (int k = 0; k < 4; k++)
            {
                float delay = 0.025f * (k + 1);
                if (t <= delay) continue;
                float subT = Mathf.Clamp01((t - delay) / (1f - delay));
                float subEase = 1f - (1f - subT) * (1f - subT);
                float ang = baseYaw + k * (Mathf.PI * 0.5f) + 0.35f;
                Vector3 sideOff = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * (blastMeters * (0.34f + 0.24f * subEase));
                Vector3 subPos = groundPos + sideOff + Vector3.up * (0.45f + subEase * 0.85f);
                float subDia = blastMeters * Mathf.Lerp(0.86f, 1.38f, subEase);
                KiraWorldVfx.DrawExplosionAir(
                    subPos, subDia, age: subT, hdrBoost: 1.95f,
                    rollDeg: (k * 93f - 55f) + seed * 19f,
                    tint: new Color(1.0f, 0.92f, 0.96f, 0.90f));
            }

            // Layer 5: Asymmetric Radial Manga Pressure & Dust Burst (NO wavy orange hoop — grounds the fireball cleanly by t = 0.28!)
            if (t < 0.28f)
            {
                float rt = t / 0.28f;
                float rEase = 1f - Mathf.Pow(1f - rt, 2.4f);
                DrawMangaShockwave(
                    groundPos,
                    Mathf.Lerp(0.65f, blastMeters * 0.98f, rEase),
                    rt,
                    seed,
                    new Color(1.08f, 0.24f, 0.20f, 0.94f),
                    new Color(1.28f, 0.82f, 0.26f, 1.0f));
            }

            // Layer 6: Sharp Inked Manga Impact Spikes (t = 0.00..0.22, NO goofy solid yellow hoop!)
            if (t < 0.22f && shaBlastMat != null && KiraWorldVfx.QuadXYMesh != null)
            {
                float st = t / 0.22f;
                float spikeDia = blastMeters * Mathf.Lerp(1.45f, 2.45f, 1f - (1f - st) * (1f - st));
                blastMpb ??= new MaterialPropertyBlock();
                blastMpb.Clear();
                blastMpb.SetVector(IdBlastParams, new Vector4(4f, st, seed, 2.15f));
                blastMpb.SetColor(IdBaseColor, new Color(2.15f, 1.38f, 0.38f, 1.0f));
                blastMpb.SetColor(IdSecondColor, new Color(1.85f, 0.24f, 0.56f, 1.0f));
                blastMpb.SetColor(IdInkColor, new Color(0.14f, 0.02f, 0.08f, 1.0f));
                Graphics.DrawMesh(
                    KiraWorldVfx.QuadXYMesh,
                    Matrix4x4.TRS(groundPos + Vector3.up * 0.85f, camRot * Quaternion.AngleAxis(seed * 19f, Vector3.forward), new Vector3(spikeDia, spikeDia, 1f)),
                    shaBlastMat, 0, camOverride, 0, blastMpb, ShadowCastingMode.Off, receiveShadows: false);
            }
        }

        internal static void DrawPreviewDebrisRing(Vector3 groundPos, float t, float seed)
        {
            EnsureShaAssets();
            if (shaBlastMat == null || shardMesh == null) return;
            blastMpb ??= new MaterialPropertyBlock();
            Camera camOverride = KiraWorldVfx.ActiveCamera != Camera.main ? KiraWorldVfx.ActiveCamera : null;

            const int Count = 10;
            for (int i = 0; i < Count; i++)
            {
                float ang = (i / (float)Count) * Mathf.PI * 2f + seed * 0.7f;
                float spd = Mathf.Lerp(3.8f, 8.2f, ((i * 37) % 10) / 10f);
                float vUp = Mathf.Lerp(4.8f, 8.2f, ((i * 53) % 10) / 10f);
                float dt = t * 0.75f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 pos = groundPos + dir * (0.30f + spd * dt) + Vector3.up * Mathf.Max(0.10f, 0.25f + vUp * dt - 8.2f * dt * dt);
                float scale = Mathf.Lerp(0.13f, 0.24f, ((i * 19) % 10) / 10f);

                blastMpb.Clear();
                blastMpb.SetVector(IdBlastParams, new Vector4(2f, t, i * 0.73f, 2.35f));
                blastMpb.SetColor(IdBaseColor, KiraWorldVfx.HdrBrightGold);
                blastMpb.SetColor(IdSecondColor, KiraWorldVfx.HdrCrimson);
                blastMpb.SetColor(IdInkColor, new Color(0.09f, 0.04f, 0.06f, 1f));
                Quaternion rot = Quaternion.AngleAxis(dt * 480f + i * 35f, new Vector3(Mathf.Sin(ang), 0.5f, Mathf.Cos(ang)).normalized);
                Graphics.DrawMesh(
                    shardMesh,
                    Matrix4x4.TRS(pos, rot, new Vector3(scale * 1.15f, scale * 0.72f, scale * 1.35f)),
                    shaBlastMat, 0, camOverride, 0, blastMpb, ShadowCastingMode.Off, receiveShadows: false);
            }
        }

        void SpawnDebrisBurst(Vector3 groundPos, int count, float minSpeed, float maxSpeed, bool metallic)
        {
            for (int i = 0; i < count; i++)
            {
                if (debris.Count >= 40) debris.RemoveAt(0);
                float ang = (i / (float)count) * Mathf.PI * 2f + ((Time.frameCount * 0.37f + i * 0.71f) % 0.65f);
                float spd = Mathf.Lerp(minSpeed, maxSpeed, ((i * 37 + Time.frameCount * 13) % 100) / 100f);
                float up = Mathf.Lerp(4.2f, 8.8f, ((i * 53 + Time.frameCount * 7) % 100) / 100f);
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                debris.Add(new DebrisChunk
                {
                    Pos = groundPos + dir * 0.25f + Vector3.up * 0.28f,
                    Vel = dir * spd + Vector3.up * up,
                    Axis = new Vector3(Mathf.Sin(ang * 1.7f), 0.4f, Mathf.Cos(ang * 1.3f)).normalized,
                    Angle = ang * Mathf.Rad2Deg,
                    Spin = (i % 2 == 0 ? 1f : -1f) * Mathf.Lerp(320f, 680f, (i % 5) * 0.2f),
                    Scale = Mathf.Lerp(0.11f, 0.22f, ((i * 19) % 10) / 10f),
                    Age = 0f,
                    Life = Mathf.Lerp(0.55f, 0.92f, ((i * 29) % 10) / 10f),
                    Metallic = metallic,
                });
            }
        }

        public void OnCastStart(UnitViews owner, UnitViews.Entry e, Unit kira, Ability ability, bool hidden)
        {
            if (hidden || e == null || kira == null || !(ability is KiraF kiraF)) return;
            if (!kiraF.IsToggleOn(kira))
                TryPlayStandingDeployClip(e, kira);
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
                case KiraCue.ShaDeploy:
                {
                    spawnedTelegraphKata = false;
                    kocchiVoiceCd = 0f;
                    if (!hidden && e != null)
                    {
                        TryPlayStandingDeployClip(e, kira);
                        string voice = deployVoiceToggle ? KiraAudioBank.VoiceFShaDeploy2 : KiraAudioBank.VoiceFShaDeploy1;
                        deployVoiceToggle = !deployVoiceToggle;
                        KiraAudioBank.PlayVoice(e, voice);
                        KiraAudioBank.PlaySfx(e, KiraAudioBank.SfxStandAppear, 0.85f);
                    }
                    if (cuePosVisible && owner != null)
                    {
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxWind, worldPos, kira, 0.72f, pitchScale: 1.18f);
                        activeBlasts.Add(new ActiveBlastWave { Center = worldPos, Duration = 0.24f, Kind = BlastKind.Deploy });
                        ribbons?.EmitBurstSparks(
                            worldPos + Vector3.up * 0.25f, Vector3.up, 10, 2.0f, 5.0f, 1.0f,
                            0.085f, 0.26f, 0.16f, 0.28f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrCrimson, KiraWorldVfx.InkPlum, gravity: 6.5f);
                        KiraWorldVfx.FlashLight(worldPos + Vector3.up * 0.45f, new Color(1.0f, 0.72f, 0.30f), 5.5f, 4.2f, 0.14f);
                    }
                    return true;
                }

                case KiraCue.ShaTelegraph:
                {
                    spawnedTelegraphKata = true;
                    if (cuePosVisible && owner != null)
                    {
                        var world = owner.boundClient?.World;
                        Unit shaUnit = KiraF.Of(kira)?.GetActiveSha(world);
                        if (kocchiVoiceCd <= 0f)
                        {
                            kocchiVoiceCd = KocchiVoiceCooldown;
                            UnitViews.Entry shaEntry = shaUnit != null && (uint)shaUnit.Id < (uint)owner.entries.Count
                                ? owner.entries[shaUnit.Id]
                                : null;
                            if (shaEntry?.VoiceAudio != null && shaEntry.VoiceAudio.isActiveAndEnabled)
                                KiraAudioBank.PlayVoice(shaEntry, KiraAudioBank.VoiceFShaKocchi1, 1.0f);
                            else
                                KiraAudioBank.PlayPositional(owner, KiraAudioBank.VoiceFShaKocchi1, worldPos, shaUnit ?? kira, 1.0f);
                        }
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxStandGuard, worldPos, shaUnit ?? kira, 0.92f, pitchScale: 1.28f);
                        SpawnTelegraphKatakana(worldPos, casterFwd);
                    }
                    return true;
                }

                case KiraCue.ShaPounce:
                {
                    if (cuePosVisible && owner != null)
                    {
                        var world = owner.boundClient?.World;
                        Unit shaUnit = KiraF.Of(kira)?.GetActiveSha(world) ?? kira;
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxWind, worldPos, shaUnit, 0.92f, pitchScale: 1.25f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxGroundHit, worldPos, shaUnit, 0.65f, pitchScale: 1.15f);
                        Vector3 gp = new Vector3(worldPos.x, WorldScale.GroundY(worldPos.x, worldPos.z), worldPos.z);
                        activeBlasts.Add(new ActiveBlastWave { Center = gp, Duration = 0.24f, Kind = BlastKind.Impact, Seed = Time.frameCount % 17 });
                        ribbons?.EmitBurstSparks(
                            gp + Vector3.up * 0.18f, Vector3.up, 12, 2.4f, 6.2f, 1.1f,
                            0.085f, 0.32f, 0.16f, 0.28f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrCrimson, KiraWorldVfx.InkCrimson, gravity: 7.5f);
                    }
                    return true;
                }

                case KiraCue.ShaImpact:
                {
                    if (cuePosVisible && owner != null)
                    {
                        var world = owner.boundClient?.World;
                        Unit shaUnit = KiraF.Of(kira)?.GetActiveSha(world) ?? kira;
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxGroundHit, worldPos, shaUnit, 0.82f, pitchScale: 0.92f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxCoinLand, worldPos, shaUnit, 0.72f, pitchScale: 0.78f);
                        Vector3 gp = new Vector3(worldPos.x, WorldScale.GroundY(worldPos.x, worldPos.z), worldPos.z);
                        activeBlasts.Add(new ActiveBlastWave { Center = gp, Duration = 0.22f, Kind = BlastKind.Impact, Seed = Time.frameCount % 19 });
                        ribbons?.EmitBurstSparks(
                            gp + Vector3.up * 0.15f, Vector3.up, 14, 2.8f, 6.8f, 1.25f,
                            0.09f, 0.34f, 0.14f, 0.26f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrCrimson, KiraWorldVfx.InkCrimson, gravity: 8.5f);
                    }
                    return true;
                }

                case KiraCue.ShaPunted:
                {
                    hitFlashTimer = 0.20f;
                    if (cuePosVisible && owner != null)
                    {
                        var world = owner.boundClient?.World;
                        Unit shaUnit = KiraF.Of(kira)?.GetActiveSha(world) ?? kira;
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxCoinRicochet, worldPos, shaUnit, 0.86f, pitchScale: 0.88f);
                        ribbons?.EmitBurstSparks(
                            worldPos + Vector3.up * 0.32f, Vector3.up, 10, 3.0f, 7.2f, 1.2f,
                            0.085f, 0.30f, 0.14f, 0.24f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrBubbleCyan, KiraWorldVfx.InkIndigo, gravity: 8.0f);
                    }
                    return true;
                }

                case KiraCue.ShaFlipped:
                {
                    spawnedTelegraphKata = false;
                    hitFlashTimer = 0.24f;
                    StopShaVoice(owner, kira);
                    if (cuePosVisible && owner != null)
                    {
                        var world = owner.boundClient?.World;
                        Unit shaUnit = KiraF.Of(kira)?.GetActiveSha(world) ?? kira;
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxStandGuard, worldPos, shaUnit, 0.96f, pitchScale: 0.85f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxCoinRicochet, worldPos, shaUnit, 0.92f, pitchScale: 0.76f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxSpark1, worldPos, shaUnit, 0.80f, pitchScale: 1.10f);
                        Vector3 gp = new Vector3(worldPos.x, WorldScale.GroundY(worldPos.x, worldPos.z), worldPos.z);
                        activeBlasts.Add(new ActiveBlastWave { Center = gp, Duration = 0.34f, Kind = BlastKind.FlipBurst, Seed = Time.frameCount % 23 });
                        ribbons?.EmitBurstSparks(
                            worldPos + Vector3.up * 0.36f, Vector3.up, 18, 3.8f, 9.5f, 1.3f,
                            0.10f, 0.42f, 0.20f, 0.36f, KiraWorldVfx.HdrBubbleCyan, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.InkIndigo, gravity: 8.5f);
                        KiraWorldVfx.FlashLight(worldPos + Vector3.up * 0.55f, new Color(0.55f, 0.85f, 1.0f), 8.5f, 5.2f, 0.18f);
                    }
                    return true;
                }

                case KiraCue.ShaDestroyed:
                {
                    spawnedTelegraphKata = false;
                    DetachAllShaRibbons();
                    StopShaVoice(owner, kira);
                    if (!hidden && e != null)
                        KiraAudioBank.PlayVoice(e, KiraAudioBank.VoiceFHeavyHand, KiraAudioBank.DefaultVoiceVolume);
                    if (cuePosVisible && owner != null)
                    {
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxStandDisappear, worldPos, kira, 0.92f, pitchScale: 0.84f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxCoinRicochet, worldPos, kira, 0.95f, pitchScale: 0.72f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxSpark2, worldPos, kira, 0.88f, pitchScale: 0.95f);
                        Vector3 gp = new Vector3(worldPos.x, WorldScale.GroundY(worldPos.x, worldPos.z), worldPos.z);
                        activeBlasts.Add(new ActiveBlastWave { Center = gp, Duration = 0.54f, Kind = BlastKind.Shatter, Seed = Time.frameCount % 29 });
                        SpawnDebrisBurst(gp, count: 10, minSpeed: 3.5f, maxSpeed: 8.2f, metallic: true);
                        ribbons?.EmitBurstSparks(
                            gp + Vector3.up * 0.45f, Vector3.up, 22, 4.0f, 10.5f, 1.35f,
                            0.10f, 0.44f, 0.22f, 0.42f, KiraWorldVfx.HdrBubbleCyan, KiraWorldVfx.HdrMagenta, KiraWorldVfx.InkIndigo, gravity: 9.0f);
                        KiraWorldVfx.FlashLight(gp + Vector3.up * 0.65f, new Color(0.58f, 0.75f, 1.0f), 10.5f, 6.5f, 0.22f);
                    }
                    return true;
                }

                case KiraCue.ShaExplode:
                {
                    spawnedTelegraphKata = false;
                    if (cuePosVisible && owner != null)
                    {
                        var kiraF = KiraF.Of(kira);
                        var shaUnit = kiraF?.GetActiveSha(owner.boundClient?.World);
                        var shaAb = SheerHeartAttackAbility.Of(shaUnit);
                        float blastSimRadius = shaAb != null && kiraF != null
                            ? shaAb.EffectiveBlastRadius(kira, kiraF)
                            : (kiraF?.BlastRadius ?? 340f);
                        float blastMeters = blastSimRadius * WorldScale.MetersPerUnit;
                        Vector3 groundPos = new Vector3(worldPos.x, WorldScale.GroundY(worldPos.x, worldPos.z), worldPos.z);

                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFireHit, worldPos, kira, 1.0f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxFire1, worldPos, kira, 0.95f, pitchScale: 0.90f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxShockwaveL, worldPos, kira, 0.92f, pitchScale: 0.85f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxGroundHit, worldPos, kira, 0.76f, pitchScale: 0.72f);

                        if (activeBlasts.Count >= 8) activeBlasts.RemoveAt(0);
                        activeBlasts.Add(new ActiveBlastWave
                        {
                            Center = groundPos,
                            BlastMeters = blastMeters,
                            Elapsed = 0f,
                            Duration = BlastWaveDuration,
                            Kind = BlastKind.Detonation,
                            Seed = Time.frameCount % 19,
                        });

                        if (craters.Count >= 4) craters.RemoveAt(0);
                        craters.Add(new ShaCrater
                        {
                            Center = groundPos,
                            Radius = blastMeters * 0.96f,
                            Elapsed = 0f,
                            Duration = 2.60f,
                            Seed = (Time.frameCount * 0.37f) % 9f,
                        });

                        SpawnDebrisBurst(groundPos, count: 14, minSpeed: 4.6f, maxSpeed: 11.2f, metallic: false);

                        ribbons?.EmitBurstSparks(
                            groundPos + Vector3.up * 0.75f,
                            Vector3.up,
                            count: 34,
                            speedMin: 5.5f,
                            speedMax: 16.5f,
                            spread: 1.30f,
                            width: 0.135f,
                            length: 0.72f,
                            lifeMin: 0.28f,
                            lifeMax: 0.58f,
                            primary: KiraWorldVfx.HdrBrightGold,
                            secondary: KiraWorldVfx.HdrCrimson,
                            contrast: KiraWorldVfx.InkCrimson,
                            gravity: 9.5f);
                        KiraWorldVfx.FlashLight(groundPos + Vector3.up * 1.45f, new Color(1.0f, 0.42f, 0.18f), 17.5f, blastMeters * 3.8f, 0.34f);

                        float shakeStrength = own ? 3.6f : 0f;
                        if (!own && Camera.main != null)
                        {
                            float camDist = Vector3.Distance(Camera.main.transform.position, groundPos);
                            if (camDist < 24f)
                                shakeStrength = Mathf.Lerp(2.8f, 0.5f, camDist / 24f);
                        }
                        if (shakeStrength > 0.2f)
                            FollowCamera.Shake(shakeStrength, 0.16f);

                        katakana?.SpawnGlyph(
                            BrunoKatakanaVfx.Glyph.Do,
                            worldPos + Vector3.up * 1.15f,
                            new Vector3(0.20f, 1.65f, -0.14f),
                            BrunoKatakanaVfx.Palette.ZipperGold,
                            size: 0.92f,
                            duration: 0.58f,
                            tiltDeg: -10f,
                            tremorAmp: 0.040f,
                            outerRimAlpha: 1.0f,
                            gravity: 0.45f,
                            drag: 2.5f);
                    }
                    return true;
                }

                case KiraCue.ShaRecall:
                {
                    spawnedTelegraphKata = false;
                    wasShaChattering = false;
                    DetachAllShaRibbons();
                    StopShaVoice(owner, kira);
                    if (!hidden && e != null)
                    {
                        KiraAudioBank.PlayVoice(e, KiraAudioBank.VoiceRecall2);
                        KiraAudioBank.PlaySfx(e, KiraAudioBank.SfxStandDisappear, 0.80f);
                    }
                    if (cuePosVisible && owner != null)
                    {
                        activeBlasts.Add(new ActiveBlastWave { Center = worldPos, Duration = 0.22f, Kind = BlastKind.Recall });
                    }
                    return true;
                }

                case KiraCue.SeveredHandEscape:
                {
                    if (cuePosVisible && owner != null)
                    {
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxDetonatorClick, worldPos, kira, 1.0f, pitchScale: 0.90f);
                        KiraAudioBank.PlayPositional(owner, KiraAudioBank.SfxShockwaveM, worldPos, kira, 0.78f, pitchScale: 1.12f);
                        ribbons?.EmitBurstSparks(
                            worldPos + Vector3.up * 0.85f, Vector3.up, 18, 2.8f, 7.2f, 1.2f,
                            0.09f, 0.32f, 0.18f, 0.34f, KiraWorldVfx.HdrCrimson, KiraWorldVfx.HdrMagenta, KiraWorldVfx.InkPlum, gravity: 4.5f);
                        KiraWorldVfx.FlashLight(worldPos + Vector3.up * 0.95f, new Color(1.0f, 0.28f, 0.42f), 8.2f, 5.2f, 0.18f);
                    }
                    return true;
                }
            }
            return false;
        }

        void StopShaVoice(UnitViews owner, Unit kira)
        {
            if (owner == null || kira == null) return;
            var kiraF = KiraF.Of(kira);
            int shaId = kiraF != null && kiraF.ActiveShaUnitId >= 0 ? kiraF.ActiveShaUnitId : lastShaUnitId;
            if ((uint)shaId >= (uint)owner.entries.Count) return;
            var shaEntry = owner.entries[shaId];
            if (shaEntry?.LoadoutView is KiraLoadoutView shaView)
                shaView.Voice.Clear(shaEntry.VoiceAudio);
            else if (shaEntry?.VoiceAudio != null)
                shaEntry.VoiceAudio.Stop();
        }

        void SpawnTelegraphKatakana(Vector3 worldPos, Vector3 fwd)
        {
            if (katakana == null) return;
            Vector3 safeFwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, safeFwd);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            else right.Normalize();

            katakana.SpawnGlyph(
                BrunoKatakanaVfx.Glyph.Go,
                worldPos + right * 0.28f + Vector3.up * 0.56f,
                right * 0.75f + Vector3.up * 1.15f,
                BrunoKatakanaVfx.Palette.ZipperGold,
                size: 0.76f,
                duration: 0.55f,
                tiltDeg: -11f,
                tremorAmp: 0.034f,
                outerRimAlpha: 1.0f,
                gravity: 0.2f,
                drag: 2.4f);
        }

        static void TryPlayStandingDeployClip(UnitViews.Entry e, Unit kira)
        {
            if (e?.Animation == null || kira == null || !kira.IsAlive) return;
            if (kira.Dash != null || kira.MoveTarget.HasValue || Simulation.IsEffectivelyStunned(kira)) return;
            string clip = KiraLoadoutView.ResolveExactClip(e.Animation, "sha_deploy", "coin_toss");
            if (clip == null) return;
            if (e.Clip == clip && e.ActionRemaining > 0.05f && e.Animation.IsPlaying(clip)) return;

            float clipLen = e.Animation[clip] != null ? e.Animation[clip].length : DeployPoseDuration;
            float rate = Mathf.Clamp(clipLen / DeployPoseDuration, 0.85f, 1.85f);
            e.ActionBaseRate = rate;
            e.ActionRemaining = DeployPoseDuration;
            e.PlayOutRate = -1f;
            UnitViews.PlayFromStart(e, clip, rate * kira.TimeScale, kira.TimeScale);
        }

        static Mesh BuildHemisphereMesh(string name, int lonSegs, int latSegs)
        {
            var verts = new Vector3[(lonSegs + 1) * (latSegs + 1)];
            var norms = new Vector3[verts.Length];
            var tris = new int[lonSegs * latSegs * 6];
            int vi = 0;
            for (int lat = 0; lat <= latSegs; lat++)
            {
                float phi = (lat / (float)latSegs) * (Mathf.PI * 0.5f); // 0 = top pole, PI/2 = equator y=0
                float sp = Mathf.Sin(phi), cp = Mathf.Cos(phi);
                for (int lon = 0; lon <= lonSegs; lon++)
                {
                    float theta = (lon / (float)lonSegs) * Mathf.PI * 2f;
                    var dir = new Vector3(sp * Mathf.Cos(theta), cp, sp * Mathf.Sin(theta));
                    norms[vi] = dir;
                    verts[vi++] = dir;
                }
            }
            int ti = 0, stride = lonSegs + 1;
            for (int lat = 0; lat < latSegs; lat++)
            {
                for (int lon = 0; lon < lonSegs; lon++)
                {
                    int a = lat * stride + lon, b = a + stride;
                    tris[ti++] = a; tris[ti++] = a + 1; tris[ti++] = b;
                    tris[ti++] = a + 1; tris[ti++] = b + 1; tris[ti++] = b;
                }
            }
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts;
            m.normals = norms;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildFlatXZQuad(string name)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3(-0.5f, 0f,  0.5f),
            };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildBottomAnchoredQuad(string name)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.10f, 0f),
                new Vector3( 0.5f, -0.10f, 0f),
                new Vector3( 0.5f,  0.90f, 0f),
                new Vector3(-0.5f,  0.90f, 0f),
            };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildShardMesh(string name)
        {
            // Asymmetric jagged octahedron for explosive debris / armor shards.
            var p = new[]
            {
                new Vector3( 0.00f,  0.55f,  0.04f), // 0 top
                new Vector3( 0.02f, -0.45f, -0.04f), // 1 bottom
                new Vector3( 0.52f,  0.05f,  0.10f), // 2 right
                new Vector3(-0.46f, -0.04f,  0.14f), // 3 left
                new Vector3( 0.08f,  0.08f,  0.58f), // 4 front
                new Vector3(-0.06f, -0.06f, -0.48f), // 5 back
            };
            int[] idx =
            {
                0, 4, 2,  0, 2, 5,  0, 5, 3,  0, 3, 4,
                1, 2, 4,  1, 5, 2,  1, 3, 5,  1, 4, 3,
            };
            var verts = new Vector3[idx.Length];
            var norms = new Vector3[idx.Length];
            var tris = new int[idx.Length];
            for (int i = 0; i < idx.Length; i += 3)
            {
                Vector3 a = p[idx[i]], b = p[idx[i + 1]], c = p[idx[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                verts[i] = a; verts[i + 1] = b; verts[i + 2] = c;
                norms[i] = n; norms[i + 1] = n; norms[i + 2] = n;
                tris[i] = i; tris[i + 1] = i + 1; tris[i + 2] = i + 2;
            }
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = verts;
            m.normals = norms;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }
    }
}
