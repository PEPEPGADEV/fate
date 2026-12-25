using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Procedural Sumi-E VFX engine for Okada Izo's two Red Capstones:
    /// - Red 13 (Steel Rhythm): multi-stage Sekiro Deathblow execution (dark Sumi-E veil, giant crimson Deathblow seal,
    ///   colossal 3D bisecting slashes, delayed 7-pillar arterial BloodSpire eruption, dual shockwaves, scorched ground scar),
    ///   Posture Break shatter, Mikiri clash burst, and live Crimson Deathblow reticle.
    /// - Red 12 (Phantom Iaido): smart-W clone hover selection halo + swap tether, chain trap tension lines, and sync lunges.
    /// Reuses <see cref="OkadaVfxEngine"/>'s shared shaders, meshes, lights, and disposal lifecycle with zero extra GPU assets.
    /// </summary>
    internal static class OkadaTalentVfx
    {
        enum BurstKind : byte
        {
            Slash220,
            BloodSpire,
            SpaceTear,
            ParryStar,
            ShockRing,
            DeathblowOrb,
            DarkVeil,
            InkMist,
            Spark,
        }

        struct BurstElem
        {
            public BurstKind Kind;
            public float Age, Duration, Phase, PhaseSpeed;
            public Vector3 Pos, Vel, StartScale, EndScale;
            public Quaternion Rot;
            public float Drag, Gravity, Intensity, SpinZDeg;
            public Color Core, Mid, Edge, Ink;
            public bool Billboard;
            public bool TwoPass;
        }

        struct DeathblowSeq
        {
            public Vector3 Origin, VictimPos;
            public Quaternion FacingRot;
            public float Age;
            public bool FiredBeat1;
            public bool FiredBeat2;
        }

        const int MaxBursts = 220;
        static readonly List<BurstElem> bursts = new List<BurstElem>(160);
        static readonly List<DeathblowSeq> deathblowSeqs = new List<DeathblowSeq>(4);
        static MaterialPropertyBlock mpb;
        static Material matDashAddAlways, matDashInkAlways, matSlashAddAlways, matSlashInkAlways;
        static bool alwaysMatsReady;

        static readonly int IdZTest = Shader.PropertyToID("_ZTest");

        static readonly int IdCoreColor = Shader.PropertyToID("_CoreColor");
        static readonly int IdMidColor = Shader.PropertyToID("_MidColor");
        static readonly int IdEdgeColor = Shader.PropertyToID("_EdgeColor");
        static readonly int IdInkColor = Shader.PropertyToID("_InkColor");
        static readonly int IdProgress = Shader.PropertyToID("_Progress");
        static readonly int IdPhase = Shader.PropertyToID("_Phase");
        static readonly int IdIntensity = Shader.PropertyToID("_Intensity");
        static readonly int IdPassMode = Shader.PropertyToID("_PassMode");
        static readonly int IdWaveMode = Shader.PropertyToID("_WaveMode");
        static readonly int IdMode = Shader.PropertyToID("_Mode");

        static readonly Color PostureCore = new Color(3.8f, 3.0f, 1.4f, 1f);
        static readonly Color PostureMid = new Color(2.4f, 1.05f, 0.16f, 1f);
        static readonly Color PostureEdge = new Color(1.2f, 0.30f, 0.05f, 1f);
        static readonly Color PostureInk = new Color(0.03f, 0.015f, 0.008f, 0.88f);

        static readonly Color DeathblowCore = new Color(4.6f, 2.2f, 1.5f, 1f);
        static readonly Color DeathblowMid = new Color(2.9f, 0.09f, 0.07f, 1f);
        static readonly Color DeathblowEdge = new Color(1.25f, 0.01f, 0.05f, 1f);
        static readonly Color DeathblowInk = new Color(0.015f, 0.002f, 0.004f, 0.96f);

        static readonly Color SteelCore = new Color(3.4f, 3.6f, 4.1f, 1f);
        static readonly Color SteelMid = new Color(0.92f, 1.25f, 1.90f, 1f);
        static readonly Color SteelEdge = new Color(0.30f, 0.42f, 0.85f, 1f);
        static readonly Color SteelInk = new Color(0.025f, 0.034f, 0.068f, 0.84f);

        static readonly Color SwapHoverCore = new Color(3.8f, 3.6f, 2.6f, 1f);
        static readonly Color SwapHoverMid = new Color(1.85f, 1.55f, 0.65f, 1f);
        static readonly Color SwapHoverEdge = new Color(0.90f, 0.55f, 0.18f, 1f);

        static void Push(in BurstElem el)
        {
            if (bursts.Count >= MaxBursts) bursts.RemoveAt(0);
            bursts.Add(el);
        }

        static void EnsureAlwaysMaterials()
        {
            if (alwaysMatsReady && matDashAddAlways != null && matSlashAddAlways != null)
                return;
            var baseDashAdd = OkadaVfxEngine.DashAddMat;
            var baseDashInk = OkadaVfxEngine.DashInkMat;
            var baseSlashAdd = OkadaVfxEngine.SlashAddMat;
            var baseSlashInk = OkadaVfxEngine.SlashInkMat;
            if (baseDashAdd == null || baseSlashAdd == null) return;

            alwaysMatsReady = true;
            if (matDashInkAlways == null && baseDashInk != null)
                matDashInkAlways = CloneAlways(baseDashInk, "OkadaTalentDashInkAlways", 3090);
            if (matDashAddAlways == null)
                matDashAddAlways = CloneAlways(baseDashAdd, "OkadaTalentDashAddAlways", 3091);
            if (matSlashInkAlways == null && baseSlashInk != null)
                matSlashInkAlways = CloneAlways(baseSlashInk, "OkadaTalentSlashInkAlways", 3092);
            if (matSlashAddAlways == null)
                matSlashAddAlways = CloneAlways(baseSlashAdd, "OkadaTalentSlashAddAlways", 3093);
        }

        static Material CloneAlways(Material src, string name, int queue)
        {
            var m = new Material(src) { name = name, hideFlags = HideFlags.HideAndDontSave, renderQueue = queue };
            m.SetFloat(IdZTest, (float)CompareFunction.Always);
            return m;
        }

        public static void Clear()
        {
            bursts.Clear();
            deathblowSeqs.Clear();
            ViewRuntimeUtils.DestroySafe(ref matDashAddAlways);
            ViewRuntimeUtils.DestroySafe(ref matDashInkAlways);
            ViewRuntimeUtils.DestroySafe(ref matSlashAddAlways);
            ViewRuntimeUtils.DestroySafe(ref matSlashInkAlways);
            alwaysMatsReady = false;
        }

        // ── Sekiro Mikiri Counter Burst ─────────────────────────────────────

        public static void SpawnMikiriClash(int unitId, Vector3 victimPos, Quaternion facingRot)
        {
            OkadaVfxEngine.SpawnParryClash(unitId, victimPos, facingRot, crimson: true);
            OkadaVfxEngine.TriggerFlashLight(victimPos + Vector3.up * 1.1f, new Color(1f, 0.58f, 0.16f), 13f, 13f, 0.24f);

            // Giant 4-point Sekiro Mikiri clash star
            Push(new BurstElem
            {
                Kind = BurstKind.ParryStar,
                Duration = 0.34f,
                Pos = victimPos + Vector3.up * 0.95f,
                Rot = Quaternion.identity,
                StartScale = new Vector3(1.2f, 1.2f, 1f),
                EndScale = new Vector3(3.4f, 3.4f, 1f),
                Intensity = 3.0f,
                SpinZDeg = 42f,
                Core = PostureCore, Mid = PostureMid, Edge = DeathblowEdge, Ink = PostureInk,
                Billboard = true, TwoPass = true,
            });

            // Ground Mikiri blade-stomp shockwave ring
            Push(new BurstElem
            {
                Kind = BurstKind.ShockRing,
                Duration = 0.38f,
                Pos = victimPos + Vector3.up * 0.12f,
                Rot = Quaternion.Euler(90f, 0f, 0f),
                StartScale = new Vector3(0.8f, 0.8f, 1f),
                EndScale = new Vector3(4.6f, 4.6f, 1f),
                Intensity = 2.4f,
                Core = PostureCore, Mid = PostureMid, Edge = DeathblowMid, Ink = PostureInk,
                TwoPass = true,
            });

            // Heavy low diagonal katana stomp crescent
            Push(new BurstElem
            {
                Kind = BurstKind.Slash220,
                Duration = 0.32f,
                Pos = victimPos + Vector3.up * 0.70f,
                Rot = facingRot * Quaternion.Euler(18f, 0f, -22f),
                StartScale = Vector3.one * 1.55f,
                EndScale = Vector3.one * 2.45f,
                Intensity = 2.6f,
                PhaseSpeed = 3.2f,
                Core = PostureCore, Mid = DeathblowMid, Edge = DeathblowEdge, Ink = DeathblowInk,
                TwoPass = true,
            });

            SpawnRadialSparks(victimPos + Vector3.up * 0.85f, 18, speedMin: 7f, speedMax: 16f, PostureCore, PostureMid, DeathblowMid);
        }

        // ── Sekiro Posture Break Shatter ────────────────────────────────────

        public static void SpawnPostureBreak(int unitId, Vector3 victimPos, Quaternion facingRot)
        {
            OkadaVfxEngine.SpawnParryClash(unitId, victimPos, facingRot, crimson: true);
            OkadaVfxEngine.TriggerFlashLight(victimPos + Vector3.up * 1.2f, new Color(1f, 0.24f, 0.10f), 16f, 16f, 0.34f);

            // Expanding golden-crimson Posture Shatter ground ring
            Push(new BurstElem
            {
                Kind = BurstKind.ShockRing,
                Duration = 0.48f,
                Pos = victimPos + Vector3.up * 0.14f,
                Rot = Quaternion.Euler(90f, 0f, 0f),
                StartScale = new Vector3(1.0f, 1.0f, 1f),
                EndScale = new Vector3(6.2f, 6.2f, 1f),
                Intensity = 2.8f,
                Core = PostureCore, Mid = DeathblowMid, Edge = DeathblowEdge, Ink = DeathblowInk,
                TwoPass = true,
            });

            // Giant shattering Deathblow star eruption on torso
            Push(new BurstElem
            {
                Kind = BurstKind.ParryStar,
                Duration = 0.45f,
                Pos = victimPos + Vector3.up * 1.15f,
                Rot = Quaternion.identity,
                StartScale = new Vector3(1.6f, 1.6f, 1f),
                EndScale = new Vector3(4.2f, 4.2f, 1f),
                Intensity = 3.2f,
                SpinZDeg = -65f,
                Core = DeathblowCore, Mid = DeathblowMid, Edge = DeathblowEdge, Ink = DeathblowInk,
                Billboard = true, TwoPass = true,
            });

            // Twin intersecting shatter arcs
            for (int i = 0; i < 2; i++)
            {
                Push(new BurstElem
                {
                    Kind = BurstKind.Slash220,
                    Duration = 0.36f,
                    Pos = victimPos + Vector3.up * 1.05f,
                    Rot = facingRot * Quaternion.Euler(i == 0 ? 32f : -32f, i * 180f, i == 0 ? -38f : 38f),
                    StartScale = Vector3.one * 1.6f,
                    EndScale = Vector3.one * 2.5f,
                    Intensity = 2.6f,
                    PhaseSpeed = 3.5f,
                    Core = PostureCore, Mid = DeathblowMid, Edge = DeathblowEdge, Ink = DeathblowInk,
                    TwoPass = true,
                });
            }

            SpawnRadialSparks(victimPos + Vector3.up * 1.05f, 22, speedMin: 8f, speedMax: 18f, PostureCore, DeathblowMid, DeathblowEdge);
        }

        // ── SEKIRO DEATHBLOW («КАЗНЬ») — Multi-Stage Signature Execution! ──

        public static void SpawnDeathblowExecution(int unitId, Vector3 originPos, Vector3 victimPos, Quaternion facingRot)
        {
            if (deathblowSeqs.Count >= 4) deathblowSeqs.RemoveAt(0);
            deathblowSeqs.Add(new DeathblowSeq
            {
                Origin = originPos,
                VictimPos = victimPos,
                FacingRot = facingRot,
                Age = 0f,
                FiredBeat1 = false,
                FiredBeat2 = false,
            });

            // BEAT 0 (t = 0.00 s): Instant Sekiro pierce, dark Sumi-E contrast veil, colossal bisecting cut & Deathblow seal slam!
            OkadaVfxEngine.TriggerFlashLight(victimPos + Vector3.up * 1.25f, new Color(1.0f, 0.14f, 0.10f), 20f, 20f, 0.38f);

            // 1. Massive obsidian Sumi-E contrast veil draped onto the arena floor so white-crimson steel & blood POP!
            Push(new BurstElem
            {
                Kind = BurstKind.DarkVeil,
                Duration = 0.85f,
                Pos = victimPos,
                Rot = Quaternion.identity,
                StartScale = Vector3.one * 5.2f,
                EndScale = Vector3.one * 7.4f,
                Intensity = 1.6f,
                Core = DeathblowCore, Mid = DeathblowMid, Edge = DeathblowEdge, Ink = DeathblowInk,
                TwoPass = true,
            });

            // 2. Iconic Giant Sekiro Crimson Deathblow Seal exploding right on the victim's chest!
            Push(new BurstElem
            {
                Kind = BurstKind.DeathblowOrb,
                Duration = 0.55f,
                Pos = victimPos + Vector3.up * 1.18f,
                Rot = Quaternion.identity,
                StartScale = new Vector3(1.8f, 1.8f, 1f),
                EndScale = new Vector3(4.6f, 4.6f, 1f),
                Intensity = 3.8f,
                SpinZDeg = 28f,
                Core = DeathblowCore, Mid = DeathblowMid, Edge = DeathblowEdge, Ink = DeathblowInk,
                Billboard = true, TwoPass = true,
            });
            Push(new BurstElem
            {
                Kind = BurstKind.ParryStar,
                Duration = 0.42f,
                Pos = victimPos + Vector3.up * 1.18f,
                Rot = Quaternion.identity,
                StartScale = new Vector3(1.5f, 1.5f, 1f),
                EndScale = new Vector3(5.6f, 5.6f, 1f),
                Intensity = 4.0f,
                SpinZDeg = -48f,
                Core = DeathblowCore, Mid = DeathblowMid, Edge = DeathblowEdge, Ink = DeathblowInk,
                Billboard = true, TwoPass = true,
            });

            // 3. Colossal bisecting blade-line tearing straight from Okada's start through the victim and far beyond!
            Vector3 cutDir = victimPos - originPos;
            cutDir.y = 0f;
            float cutDist = cutDir.magnitude;
            if (cutDist < 0.5f)
            {
                cutDir = facingRot * Vector3.forward;
                cutDir.y = 0f;
                cutDist = 3.0f;
            }
            cutDir.Normalize();
            Vector3 beamStart = victimPos - cutDir * Mathf.Clamp(cutDist, 2.5f, 6.5f) + Vector3.up * 1.05f;
            float beamLen = Mathf.Clamp(cutDist + 4.2f, 6.5f, 11.5f);
            Quaternion beamRot = Quaternion.LookRotation(cutDir, Vector3.up);
            Push(new BurstElem
            {
                Kind = BurstKind.SpaceTear,
                Duration = 0.48f,
                Pos = beamStart,
                Rot = beamRot,
                StartScale = new Vector3(0.85f, 0.85f, beamLen),
                EndScale = new Vector3(0.06f, 0.06f, beamLen * 1.15f),
                Intensity = 3.8f,
                PhaseSpeed = 5.5f,
                Core = DeathblowCore, Mid = DeathblowMid, Edge = DeathblowEdge, Ink = DeathblowInk,
                TwoPass = true,
            });
            // Perpendicular cross-bisection tear right through victim torso
            Vector3 perpDir = new Vector3(-cutDir.z, 0.25f, cutDir.x).normalized;
            Push(new BurstElem
            {
                Kind = BurstKind.SpaceTear,
                Duration = 0.42f,
                Pos = victimPos - perpDir * 3.2f + Vector3.up * 1.0f,
                Rot = Quaternion.LookRotation(perpDir, Vector3.up),
                StartScale = new Vector3(0.58f, 0.58f, 6.4f),
                EndScale = new Vector3(0.05f, 0.05f, 7.6f),
                Intensity = 3.2f,
                PhaseSpeed = 5.0f,
                Core = PostureCore, Mid = DeathblowMid, Edge = DeathblowEdge, Ink = DeathblowInk,
                TwoPass = true,
            });

            // 4. Three colossal tilted 3D curved slash crescents carving the victim in a brutal X + cleave!
            float[] pitchDeg = { -8f, 36f, -34f };
            float[] rollDeg = { 12f, -44f, 46f };
            float[] scaleMul = { 2.65f, 2.35f, 2.45f };
            for (int i = 0; i < 3; i++)
            {
                Push(new BurstElem
                {
                    Kind = BurstKind.Slash220,
                    Duration = 0.42f + i * 0.04f,
                    Pos = victimPos + Vector3.up * (0.90f + i * 0.14f),
                    Rot = beamRot * Quaternion.Euler(pitchDeg[i], i * 45f - 45f, rollDeg[i]),
                    StartScale = Vector3.one * (scaleMul[i] * 0.72f),
                    EndScale = Vector3.one * (scaleMul[i] * 1.32f),
                    Intensity = 3.2f,
                    PhaseSpeed = 3.8f,
                    Core = i == 0 ? DeathblowCore : PostureCore,
                    Mid = DeathblowMid,
                    Edge = DeathblowEdge,
                    Ink = DeathblowInk,
                    TwoPass = true,
                });
            }

            // 5. High-velocity radial molten sparks & ink shards
            SpawnRadialSparks(victimPos + Vector3.up * 1.05f, 30, speedMin: 9f, speedMax: 24f, DeathblowCore, DeathblowMid, PostureMid);
        }

        static void FireDeathblowBeat1(in DeathblowSeq seq)
        {
            // BEAT 1 (t = 0.09 s): On-enemy arterial eruption — 7 jagged BloodSpire shards bursting out of the torso wound,
            // a towering vertical crimson-black severing light pillar shooting skyward through the enemy, and shockwaves!
            Vector3 vp = seq.VictimPos;
            Vector3 chest = vp + Vector3.up * 1.15f;
            OkadaVfxEngine.TriggerFlashLight(chest, new Color(0.95f, 0.08f, 0.08f), 17f, 18f, 0.48f);

            // Vertical severed-fate crimson pillar shooting straight UP through the victim's body!
            Push(new BurstElem
            {
                Kind = BurstKind.SpaceTear,
                Duration = 0.62f,
                Pos = vp + Vector3.up * 0.15f,
                Rot = Quaternion.LookRotation(Vector3.up, Vector3.forward),
                StartScale = new Vector3(1.15f, 1.15f, 5.2f),
                EndScale = new Vector3(0.10f, 0.10f, 8.6f),
                Intensity = 3.4f,
                PhaseSpeed = 5.5f,
                Core = DeathblowCore, Mid = DeathblowMid, Edge = DeathblowEdge, Ink = DeathblowInk,
                TwoPass = true,
            });

            for (int i = 0; i < 7; i++)
            {
                float ang = i * (360f / 7f) + 18f;
                Vector3 radial = new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad), 0f, Mathf.Sin(ang * Mathf.Deg2Rad));
                Quaternion spireRot = i == 0
                    ? Quaternion.Euler(0f, ang, 0f)
                    : Quaternion.LookRotation(radial, Vector3.up) * Quaternion.Euler(30f + (i % 3) * 12f, 0f, 0f);
                float h = i == 0 ? 4.2f : 2.4f + (i % 3) * 0.65f;
                float w = i == 0 ? 0.66f : 0.38f + (i % 2) * 0.14f;
                Push(new BurstElem
                {
                    Kind = BurstKind.BloodSpire,
                    Duration = 0.62f + (i % 3) * 0.08f,
                    Pos = chest + radial * 0.20f,
                    Rot = spireRot,
                    StartScale = new Vector3(w * 0.55f, 0.30f, w * 0.55f),
                    EndScale = new Vector3(w * 1.25f, h, w * 1.25f),
                    Intensity = 2.9f,
                    Phase = i * 0.7f,
                    PhaseSpeed = 3.2f,
                    Core = DeathblowCore, Mid = DeathblowMid, Edge = DeathblowEdge, Ink = DeathblowInk,
                    TwoPass = true,
                });
            }

            // Tight swirling arterial rings wrapping around the victim's torso!
            for (int k = 0; k < 2; k++)
            {
                Push(new BurstElem
                {
                    Kind = BurstKind.Slash220,
                    Duration = 0.50f,
                    Pos = chest + Vector3.up * (k == 0 ? -0.15f : 0.25f),
                    Rot = seq.FacingRot * Quaternion.Euler(k == 0 ? 12f : -16f, k * 170f, k == 0 ? -20f : 24f),
                    StartScale = Vector3.one * 1.55f,
                    EndScale = Vector3.one * 2.85f,
                    Intensity = 3.2f,
                    PhaseSpeed = k == 0 ? 4.2f : -4.2f,
                    Core = DeathblowCore, Mid = DeathblowMid, Edge = DeathblowEdge, Ink = DeathblowInk,
                    TwoPass = true,
                });
            }

            // Expanding ground shockwave ring
            Push(new BurstElem
            {
                Kind = BurstKind.ShockRing,
                Duration = 0.56f,
                Pos = vp + Vector3.up * 0.15f,
                Rot = Quaternion.Euler(90f, 0f, 0f),
                StartScale = new Vector3(1.2f, 1.2f, 1f),
                EndScale = new Vector3(6.8f, 6.8f, 1f),
                Intensity = 2.9f,
                Core = DeathblowCore, Mid = DeathblowMid, Edge = DeathblowEdge, Ink = DeathblowInk,
                TwoPass = true,
            });

            SpawnRadialSparks(chest, 22, speedMin: 6f, speedMax: 20f, DeathblowCore, DeathblowMid, DeathblowEdge);
        }

        static void FireDeathblowBeat2(in DeathblowSeq seq)
        {
            // BEAT 2 (t = 0.18 s): On-enemy lingering crimson wound & billowing Sumi-E blood mist rising off the victim's torso (NO ground X-crack!)
            Vector3 chest = seq.VictimPos + Vector3.up * 1.15f;

            // Lingering burning crimson wound X-sigil right on the victim's chest
            Push(new BurstElem
            {
                Kind = BurstKind.DeathblowOrb,
                Duration = 1.35f,
                Pos = chest,
                Rot = Quaternion.identity,
                StartScale = new Vector3(2.2f, 2.2f, 1f),
                EndScale = new Vector3(1.5f, 1.5f, 1f),
                Intensity = 3.1f,
                PhaseSpeed = 2.8f,
                Core = DeathblowCore, Mid = DeathblowMid, Edge = DeathblowEdge, Ink = DeathblowInk,
                Billboard = true, TwoPass = true,
            });

            // 6 billowing crimson-obsidian Sumi-E blood-mist puffs rising off the victim's body
            for (int i = 0; i < 6; i++)
            {
                float ang = i * (360f / 6f) * Mathf.Deg2Rad;
                Vector3 drift = new Vector3(Mathf.Cos(ang) * 1.4f, 2.2f + (i % 3) * 0.7f, Mathf.Sin(ang) * 1.4f);
                Push(new BurstElem
                {
                    Kind = BurstKind.InkMist,
                    Duration = 0.85f + (i % 3) * 0.18f,
                    Pos = chest + new Vector3(Mathf.Cos(ang) * 0.35f, -0.25f + (i % 2) * 0.35f, Mathf.Sin(ang) * 0.35f),
                    Vel = drift,
                    Drag = 1.6f,
                    Gravity = -0.8f,
                    StartScale = new Vector3(1.1f, 1.1f, 1f),
                    EndScale = new Vector3(2.8f, 2.8f, 1f),
                    Intensity = 1.5f,
                    Phase = i * 0.9f,
                    PhaseSpeed = 1.4f,
                    Core = DeathblowCore, Mid = DeathblowMid, Edge = DeathblowEdge, Ink = DeathblowInk,
                    Billboard = true, TwoPass = true,
                });
            }

            // Upward rising crimson ember-blood droplets floating off the severed wound
            SpawnRadialSparks(chest, 16, speedMin: 3f, speedMax: 10f, DeathblowCore, DeathblowMid, PostureMid);
        }

        static void SpawnRadialSparks(Vector3 origin, int count, float speedMin, float speedMax, Color core, Color mid, Color edge)
        {
            for (int i = 0; i < count; i++)
            {
                float h = Mathf.Sin(i * 12.9898f + origin.x * 3.1f) * 43758.5453f;
                float u1 = h - Mathf.Floor(h);
                float h2 = Mathf.Sin(i * 78.233f + origin.z * 5.7f) * 23421.631f;
                float u2 = h2 - Mathf.Floor(h2);
                float az = (i / (float)count) * Mathf.PI * 2f + (u1 - 0.5f) * 0.45f;
                float el = Mathf.Lerp(0.12f, 0.85f, u2);
                Vector3 dir = new Vector3(Mathf.Cos(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(az) * Mathf.Cos(el));
                float spd = Mathf.Lerp(speedMin, speedMax, u1);
                Push(new BurstElem
                {
                    Kind = BurstKind.Spark,
                    Duration = Mathf.Lerp(0.28f, 0.62f, u2),
                    Pos = origin + dir * 0.25f,
                    Vel = dir * spd,
                    Drag = 3.2f,
                    Gravity = 14f,
                    StartScale = new Vector3(0.22f, 0.22f, 0.95f),
                    EndScale = new Vector3(0.04f, 0.04f, 0.20f),
                    Intensity = 3.2f,
                    Core = core, Mid = mid, Edge = edge, Ink = DeathblowInk,
                });
            }
        }

        public static void SpawnSyncCloneLungeBurst(int unitId, Vector3 startPos, Quaternion dirRot, bool crimson, float chargeFrac)
        {
            OkadaVfxEngine.SpawnIaidoDash(unitId, startPos, dirRot, crimson, isCounter: false, chargeFrac: chargeFrac);
        }

        // ── Live Per-Frame World-Space Indicators ───────────────────────────

        /// <summary>
        /// Draws world-space Sekiro Posture aura (subtle heated ground ring while building, plus an UNMISSABLE pulsing
        /// crimson Deathblow orb &amp; reticle on the enemy's chest once posture breaks!).
        /// Complements the crisp screen-space Sekiro Posture Bar in <see cref="UnitBars"/>.
        /// </summary>
        public static void DrawSekiroPostureSigil(Vector3 targetPos, float posture01, bool broken, float timePhase, Camera cam = null)
        {
            EnsureAlwaysMaterials();
            var matAdd = matDashAddAlways != null ? matDashAddAlways : OkadaVfxEngine.DashAddMat;
            var matInk = matDashInkAlways != null ? matDashInkAlways : OkadaVfxEngine.DashInkMat;
            if (matAdd == null || matInk == null) return;

            var quad = ViewRuntimeUtils.GetUnitQuadXY();
            var activeCam = cam != null ? cam : Camera.main;
            Quaternion billRot = activeCam != null ? activeCam.transform.rotation : Quaternion.identity;
            mpb ??= new MaterialPropertyBlock();

            if (broken)
            {
                float pulse = 1f + 0.18f * Mathf.Sin(timePhase * 20f);
                Vector3 chestPos = targetPos + Vector3.up * 1.18f;

                // 1. Pitch-black Sumi-E backing + blazing crimson Sekiro Deathblow orb on chest (Mode 4)
                var orbMtx = Matrix4x4.TRS(chestPos, billRot, new Vector3(2.10f * pulse, 2.10f * pulse, 1f));
                mpb.Clear();
                mpb.SetColor(IdCoreColor, DeathblowCore);
                mpb.SetColor(IdMidColor, DeathblowMid);
                mpb.SetColor(IdEdgeColor, DeathblowEdge);
                mpb.SetColor(IdInkColor, DeathblowInk);
                mpb.SetFloat(IdProgress, 0.15f);
                mpb.SetFloat(IdPhase, timePhase * 3.0f);
                mpb.SetFloat(IdIntensity, 3.0f);
                mpb.SetFloat(IdMode, 4f);
                Graphics.DrawMesh(quad, orbMtx, matInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
                Graphics.DrawMesh(quad, orbMtx, matAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);

                // 2. Sharp rotating 4-point Sekiro Deathblow cross-gleam (Mode 1)
                var starMtx = Matrix4x4.TRS(chestPos, billRot * Quaternion.Euler(0f, 0f, 45f + timePhase * 40f), new Vector3(1.95f * pulse, 1.95f * pulse, 1f));
                mpb.SetFloat(IdProgress, 0.18f);
                mpb.SetFloat(IdIntensity, 3.4f);
                mpb.SetFloat(IdMode, 1f);
                Graphics.DrawMesh(quad, starMtx, matInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
                Graphics.DrawMesh(quad, starMtx, matAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);

                // 3. Draped pulsing crimson danger halo at the broken victim's feet
                var groundDisc = OkadaVfxEngine.GetDrapedDisc(targetPos, 1.45f * pulse, 0.13f);
                if (groundDisc != null)
                {
                    mpb.SetFloat(IdIntensity, 2.3f);
                    mpb.SetFloat(IdMode, 4f);
                    Graphics.DrawMesh(groundDisc, Matrix4x4.identity, matInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
                    Graphics.DrawMesh(groundDisc, Matrix4x4.identity, matAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
                }
                return;
            }

            // Subtle golden-amber ground ring growing hotter as Posture approaches 100%
            float fill = Mathf.Clamp01(posture01);
            if (fill <= 0.01f) return;
            var disc = OkadaVfxEngine.GetDrapedDisc(targetPos, Mathf.Lerp(0.85f, 1.25f, fill), 0.11f);
            if (disc == null) return;
            mpb.Clear();
            mpb.SetColor(IdCoreColor, Color.Lerp(PostureCore, DeathblowCore, fill * 0.5f));
            mpb.SetColor(IdMidColor, Color.Lerp(PostureMid, DeathblowMid, fill * 0.65f));
            mpb.SetColor(IdEdgeColor, Color.Lerp(PostureEdge, DeathblowEdge, fill * 0.65f));
            mpb.SetColor(IdInkColor, PostureInk);
            mpb.SetFloat(IdProgress, 0.22f);
            mpb.SetFloat(IdPhase, timePhase * (2.0f + 4.5f * fill));
            mpb.SetFloat(IdIntensity, 0.95f + 1.15f * fill);
            mpb.SetFloat(IdMode, 4f);
            Graphics.DrawMesh(disc, Matrix4x4.identity, matAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
        }

        /// <summary>Draws heated golden-crimson Sekiro deflect-chain gleam when Okada's D streak arms LVL 3 parry.</summary>
        public static void DrawParryStreakAura(Vector3 pos, Quaternion facingRot, int streak, float timePhase, Camera cam = null)
        {
            if (streak <= 0) return;
            var matAdd = OkadaVfxEngine.DashAddMat;
            if (matAdd == null) return;

            var quad = ViewRuntimeUtils.GetUnitQuadXY();
            var activeCam = cam != null ? cam : Camera.main;
            Quaternion billRot = activeCam != null ? activeCam.transform.rotation : Quaternion.identity;
            Vector3 guardCenter = pos + (facingRot * Vector3.forward) * 0.45f + Vector3.up * 1.24f;
            float s = (1.45f + Mathf.Min(streak, 4) * 0.16f) * (0.92f + 0.16f * Mathf.Sin(timePhase * 26f));

            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(IdCoreColor, PostureCore);
            mpb.SetColor(IdMidColor, streak >= 2 ? DeathblowMid : PostureMid);
            mpb.SetColor(IdEdgeColor, DeathblowEdge);
            mpb.SetColor(IdInkColor, PostureInk);
            mpb.SetFloat(IdProgress, 0.22f);
            mpb.SetFloat(IdPhase, timePhase * 3.0f);
            mpb.SetFloat(IdIntensity, 2.0f);
            mpb.SetFloat(IdMode, 1f);

            var starMtx = Matrix4x4.TRS(guardCenter, billRot * Quaternion.Euler(0f, 0f, timePhase * 55f), new Vector3(s, s, 1f));
            Graphics.DrawMesh(quad, starMtx, matAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
        }

        /// <summary>Draws a bright highlight ring &amp; glowing swap tether onto the W clone that pressing W will swap to.</summary>
        public static void DrawCloneSwapHover(Vector3 okadaPos, Vector3 clonePos, float timePhase, Camera cam = null)
        {
            var matAdd = OkadaVfxEngine.DashAddMat;
            var tearMesh = OkadaVfxEngine.SpaceTearMesh;
            if (matAdd == null) return;

            mpb ??= new MaterialPropertyBlock();

            // 1. Crisp golden-white swap selection ring around the target clone's feet
            float pulse = 1f + 0.08f * Mathf.Sin(timePhase * 16f);
            var disc = OkadaVfxEngine.GetDrapedDisc(clonePos, 1.35f * pulse, 0.15f);
            if (disc != null)
            {
                mpb.Clear();
                mpb.SetColor(IdCoreColor, SwapHoverCore);
                mpb.SetColor(IdMidColor, SwapHoverMid);
                mpb.SetColor(IdEdgeColor, SwapHoverEdge);
                mpb.SetColor(IdInkColor, PostureInk);
                mpb.SetFloat(IdProgress, 0.18f);
                mpb.SetFloat(IdPhase, timePhase * 4.5f);
                mpb.SetFloat(IdIntensity, 2.1f);
                mpb.SetFloat(IdMode, 4f);
                Graphics.DrawMesh(disc, Matrix4x4.identity, matAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
            }

            // 2. Subtle glowing swap tether from Okada to that clone
            if (tearMesh != null)
            {
                Vector3 a = okadaPos + Vector3.up * 0.75f;
                Vector3 b = clonePos + Vector3.up * 0.75f;
                Vector3 delta = b - a;
                float len = delta.magnitude;
                if (len > 0.35f)
                {
                    mpb.Clear();
                    mpb.SetColor(IdCoreColor, SwapHoverCore);
                    mpb.SetColor(IdMidColor, SwapHoverMid);
                    mpb.SetColor(IdEdgeColor, SwapHoverEdge);
                    mpb.SetColor(IdInkColor, PostureInk);
                    mpb.SetFloat(IdProgress, 0.25f);
                    mpb.SetFloat(IdPhase, timePhase * 5.0f);
                    mpb.SetFloat(IdIntensity, 1.25f);
                    mpb.SetFloat(IdMode, 9f);
                    var mtx = Matrix4x4.TRS(a, Quaternion.LookRotation(delta / len, Vector3.up), new Vector3(0.11f, 0.11f, len));
                    Graphics.DrawMesh(tearMesh, mtx, matAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
                }
            }
        }

        /// <summary>Draws a razor iaido tension line linking a chained W decoy directly through its locked target.</summary>
        public static void DrawCloneChainTether(Vector3 clonePos, Vector3 targetPos, float timePhase, bool crimson, Camera cam = null)
        {
            var matAdd = OkadaVfxEngine.DashAddMat;
            var matInk = OkadaVfxEngine.DashInkMat;
            var tearMesh = OkadaVfxEngine.SpaceTearMesh;
            if (matAdd == null || matInk == null || tearMesh == null) return;

            Vector3 a = clonePos + Vector3.up * 0.85f;
            Vector3 b = targetPos + Vector3.up * 0.85f;
            Vector3 delta = b - a;
            float len = delta.magnitude;
            if (len < 0.2f) return;

            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetColor(IdCoreColor, crimson ? DeathblowCore : SteelCore);
            mpb.SetColor(IdMidColor, crimson ? DeathblowMid : SteelMid);
            mpb.SetColor(IdEdgeColor, crimson ? DeathblowEdge : SteelEdge);
            mpb.SetColor(IdInkColor, crimson ? DeathblowInk : SteelInk);
            mpb.SetFloat(IdProgress, 0.20f);
            mpb.SetFloat(IdPhase, timePhase * 6.0f);
            mpb.SetFloat(IdIntensity, 1.85f);
            mpb.SetFloat(IdMode, 9f);

            var mtx = Matrix4x4.TRS(a, Quaternion.LookRotation(delta / len, Vector3.up), new Vector3(0.20f, 0.20f, len));
            Graphics.DrawMesh(tearMesh, mtx, matInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
            Graphics.DrawMesh(tearMesh, mtx, matAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
        }

        // ── Per-Frame Multi-Stage Sequence & Burst Renderer ─────────────────

        public static void StepAndDraw(float dt, Camera cam = null)
        {
            // Advance multi-beat Deathblow sequences
            for (int i = deathblowSeqs.Count - 1; i >= 0; i--)
            {
                var seq = deathblowSeqs[i];
                seq.Age += dt;
                if (!seq.FiredBeat1 && seq.Age >= 0.09f)
                {
                    seq.FiredBeat1 = true;
                    FireDeathblowBeat1(seq);
                }
                if (!seq.FiredBeat2 && seq.Age >= 0.18f)
                {
                    seq.FiredBeat2 = true;
                    FireDeathblowBeat2(seq);
                }
                if (seq.Age >= 0.45f)
                    deathblowSeqs.RemoveAt(i);
                else
                    deathblowSeqs[i] = seq;
            }

            if (bursts.Count == 0) return;

            EnsureAlwaysMaterials();
            var matDashAdd = matDashAddAlways != null ? matDashAddAlways : OkadaVfxEngine.DashAddMat;
            var matDashInk = matDashInkAlways != null ? matDashInkAlways : OkadaVfxEngine.DashInkMat;
            var matSlashAdd = matSlashAddAlways != null ? matSlashAddAlways : OkadaVfxEngine.SlashAddMat;
            var matSlashInk = matSlashInkAlways != null ? matSlashInkAlways : OkadaVfxEngine.SlashInkMat;
            if (matDashAdd == null) return;

            var quad = ViewRuntimeUtils.GetUnitQuadXY();
            var slash220 = OkadaVfxEngine.Slash220Mesh;
            var spireMesh = OkadaVfxEngine.BloodSpireMesh;
            var tearMesh = OkadaVfxEngine.SpaceTearMesh;
            var activeCam = cam != null ? cam : Camera.main;
            Quaternion camRot = activeCam != null ? activeCam.transform.rotation : Quaternion.identity;
            mpb ??= new MaterialPropertyBlock();

            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                var el = bursts[i];
                el.Age += dt;
                if (el.Age >= el.Duration)
                {
                    bursts.RemoveAt(i);
                    continue;
                }

                if (el.Kind == BurstKind.Spark || el.Kind == BurstKind.InkMist)
                {
                    el.Vel *= Mathf.Exp(-el.Drag * dt);
                    el.Vel.y -= el.Gravity * dt;
                    el.Pos += el.Vel * dt;
                }
                el.Phase += dt * el.PhaseSpeed;
                bursts[i] = el;

                float p = Mathf.Clamp01(el.Age / Mathf.Max(1e-4f, el.Duration));
                float easeOut = 1f - (1f - p) * (1f - p);
                Vector3 scale = Vector3.LerpUnclamped(el.StartScale, el.EndScale, easeOut);
                Quaternion rot = el.Billboard
                    ? camRot * Quaternion.Euler(0f, 0f, el.SpinZDeg * p)
                    : el.Rot;

                if (el.Kind == BurstKind.DarkVeil)
                {
                    float r = scale.x;
                    var disc = OkadaVfxEngine.GetDrapedDisc(el.Pos, r, 0.14f);
                    if (disc == null) continue;
                    mpb.Clear();
                    mpb.SetColor(IdCoreColor, el.Core);
                    mpb.SetColor(IdMidColor, el.Mid);
                    mpb.SetColor(IdEdgeColor, el.Edge);
                    mpb.SetColor(IdInkColor, el.Ink);
                    mpb.SetFloat(IdProgress, p);
                    mpb.SetFloat(IdPhase, el.Phase);
                    mpb.SetFloat(IdIntensity, el.Intensity * (1f - p));
                    mpb.SetFloat(IdMode, 7f);
                    if (matDashInk != null)
                        Graphics.DrawMesh(disc, Matrix4x4.identity, matDashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
                    continue;
                }

                if (el.Kind == BurstKind.Slash220)
                {
                    if (slash220 == null || matSlashAdd == null) continue;
                    var mtx = Matrix4x4.TRS(el.Pos, rot, scale);
                    mpb.Clear();
                    mpb.SetColor(IdCoreColor, el.Core);
                    mpb.SetColor(IdMidColor, el.Mid);
                    mpb.SetColor(IdEdgeColor, el.Edge);
                    mpb.SetColor(IdInkColor, el.Ink);
                    mpb.SetFloat(IdProgress, p);
                    mpb.SetFloat(IdPhase, el.Phase);
                    mpb.SetFloat(IdIntensity, el.Intensity);
                    mpb.SetFloat(IdWaveMode, 0f);
                    if (el.TwoPass && matSlashInk != null)
                        Graphics.DrawMesh(slash220, mtx, matSlashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
                    Graphics.DrawMesh(slash220, mtx, matSlashAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
                    continue;
                }

                Mesh mesh;
                float mode;
                switch (el.Kind)
                {
                    case BurstKind.BloodSpire:
                        mesh = spireMesh; mode = 5f; break;
                    case BurstKind.SpaceTear:
                        mesh = tearMesh; mode = 9f; break;
                    case BurstKind.ParryStar:
                        mesh = quad; mode = 1f; break;
                    case BurstKind.DeathblowOrb:
                        mesh = quad; mode = 3f; break;
                    case BurstKind.ShockRing:
                        mesh = quad; mode = 2f; break;
                    case BurstKind.InkMist:
                        mesh = quad; mode = 7f; break;
                    case BurstKind.Spark:
                        mesh = tearMesh; mode = 9f;
                        if (el.Vel.sqrMagnitude > 0.01f) rot = Quaternion.LookRotation(el.Vel.normalized, Vector3.up);
                        break;
                    default:
                        continue;
                }

                if (mesh == null) continue;
                var m = Matrix4x4.TRS(el.Pos, rot, scale);
                mpb.Clear();
                mpb.SetColor(IdCoreColor, el.Core);
                mpb.SetColor(IdMidColor, el.Mid);
                mpb.SetColor(IdEdgeColor, el.Edge);
                mpb.SetColor(IdInkColor, el.Ink);
                mpb.SetFloat(IdProgress, p);
                mpb.SetFloat(IdPhase, el.Phase);
                mpb.SetFloat(IdIntensity, el.Intensity);
                mpb.SetFloat(IdMode, mode);
                if (el.TwoPass && matDashInk != null)
                    Graphics.DrawMesh(mesh, m, matDashInk, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
                Graphics.DrawMesh(mesh, m, matDashAdd, 0, cam, 0, mpb, ShadowCastingMode.Off, false);
            }
        }
    }
}
