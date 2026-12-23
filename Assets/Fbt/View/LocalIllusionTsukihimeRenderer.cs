using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Hero-agnostic procedural 2D vector renderer for Tsukihime psychological-horror HUD elements:
    /// organic jagged Death-Line crack networks, creeping corner fractures, anime-stylized Mystic Eye
    /// of Death Perception gauge, sweeping tapered wings, crescent shard constellation + antique-gold
    /// filigree Key crest, subtle glasses-ON rim vignette, and razor timing slits.
    /// Zero per-frame allocations (reuses static main-thread scratch buffers).
    /// </summary>
    internal static class LocalIllusionTsukihimeRenderer
    {
        internal static readonly Color CrimsonAccent = new Color(0.96f, 0.16f, 0.28f, 1f);
        internal static readonly Color CrimsonSoft = new Color(1.00f, 0.54f, 0.62f, 1f);
        internal static readonly Color RingPerfectFlare = new Color(1.00f, 0.97f, 0.82f, 1f);
        internal static readonly Color EyeCyan = new Color(0.22f, 0.90f, 1.00f, 1f);
        internal static readonly Color EyeSky = new Color(0.56f, 0.93f, 1.00f, 1f);
        internal static readonly Color GoldCrest = new Color(1.00f, 0.84f, 0.38f, 1f);

        const int LidSegments = 14;
        const int WingSegments = 8;
        const float ShardSpacing = 17.5f;
        const float KeyCrestGap = 24f;

        static readonly Vector2[] UpperLidPts = new Vector2[LidSegments + 1];
        static readonly Vector2[] LowerLidPts = new Vector2[LidSegments + 1];
        static readonly Vector2[] EyeContourPts = new Vector2[LidSegments * 2];
        static readonly Vector2[] CreasePts = new Vector2[11];
        static readonly Vector2[] WingTopPts = new Vector2[WingSegments + 1];
        static readonly Vector2[] WingBotPts = new Vector2[WingSegments + 1];
        static readonly Vector2[] WingCenterPts = new Vector2[WingSegments + 1];
        static readonly Vector2[] VeinPts = new Vector2[8];
        static readonly Vector2[] CornerPts = new Vector2[5];
        static readonly Vector2[] RimOuterPts = new Vector2[11];
        static readonly Vector2[] RimInnerPts = new Vector2[11];
        static readonly Vector2[] DiamondPts = new Vector2[4];

        internal struct WhisperBackdropParams
        {
            public float CenterX, CenterY, Alpha, Elapsed, Severity, HalfSpan, PulseClock;
            public bool TwoLine;
            public int Seed, CalligraphySide;
            public Color BaseColor;
        }

        internal struct RouteUnlockBannerParams
        {
            public float Width, Height, CenterX, CenterY, Alpha, Elapsed, Duration, PulseClock;
            public int Seed;
        }

        internal struct EyeGaugeParams
        {
            public float Width, Height, VisionFraction, CooldownProgress, RejectFlash01, TremorX, Stamina01, PulseClock;
            public bool RevealTrail, OnCooldown, ShowStamina, IsCrouching;
        }

        internal struct ParanoiaDeathLinesParams
        {
            public float Width, Height, Intensity, CursorPullStrength, PulseClock;
            public Vector2 TargetScreenNorm, CursorScreenNorm, HeroScreenNorm;
            public bool HasCursorTether, HasChairThread;
        }

        internal struct VoidTimerParams
        {
            public float Width, Height, FillFraction, TremorX, PulseClock;
            public bool EscapeMode, LowTime, Critical;
        }

        internal struct VoidNanayaParams
        {
            public float Width, Height, GainFlash01, SlashSweep01, TremorX, TremorY, PulseClock;
            public int Stacks, MaxStacks, Tier1, Tier2;
        }

        internal static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, Mathf.Clamp01(a));

        internal static float Hash01(int n)
        {
            unchecked
            {
                uint x = (uint)n;
                x = (x ^ 61u) ^ (x >> 16);
                x += x << 3;
                x ^= x >> 4;
                x *= 0x27d4eb2du;
                x ^= x >> 15;
                return (x & 0xFFFFu) / 65535f;
            }
        }

        static Vector2 EvalCubicBezier(Vector2 p0, Vector2 c1, Vector2 c2, Vector2 p3, float t)
        {
            float u = 1f - t;
            return (u * u * u) * p0 + (3f * u * u * t) * c1 + (3f * u * t * t) * c2 + (t * t * t) * p3;
        }

        static float GetShardRowStartX(int count, float clusterWidth) =>
            (clusterWidth - ((count - 1) * ShardSpacing + KeyCrestGap)) * 0.5f;

        /// <summary>
        /// Pixel-exact crescent slot center shared by DOM diamond pips and connecting silver hairlines.
        /// </summary>
        internal static Vector2 GetShardSlotCenter(int index, int shardMax, float clusterWidth)
        {
            int count = Mathf.Clamp(shardMax, 1, 10);
            float half = Mathf.Max(0.5f, (count - 1) * 0.5f);
            float norm = count > 1 ? ((index - half) / half) : 0f;
            float y = 8.5f + (1f - norm * norm) * 5.0f; // 0..5 px downward parabolic crescent
            return new Vector2(GetShardRowStartX(count, clusterWidth) + index * ShardSpacing, y);
        }

        internal static Vector2 GetKeyCrestCenter(int shardMax, float clusterWidth)
        {
            int count = Mathf.Clamp(shardMax, 1, 10);
            return new Vector2(GetShardRowStartX(count, clusterWidth) + (count - 1) * ShardSpacing + KeyCrestGap, 9.0f);
        }

        /// <summary>
        /// Asymmetric Tsukihime VN whisper backdrop: feathered ink-wash smear, VN brackets,
        /// 7-segment jagged Death-Line vein with 4 hair-thin branching cracks, concentric Death Point,
        /// and ultra-thin (&lt;= 2.4 px) 0.30 s entry razor gleam.
        /// </summary>
        internal static void DrawWhisperBackdrop(HudMeshBuilder mb, in WhisperBackdropParams p)
        {
            float a = p.Alpha;
            if (a <= 0.004f) return;

            float cx = p.CenterX;
            float cy = p.CenterY;
            float sev = p.Severity;
            bool isHorror = sev >= 0.30f;
            int side = p.CalligraphySide >= 0 ? 1 : -1;

            // 1. Asymmetric feathered obsidian ink-wash smear biased subtly toward the calligraphy pillar.
            float outerHalfW = Mathf.Max(290f, p.HalfSpan + 88f);
            float outerHalfH = p.TwoLine ? 48f : 36f;
            float smearShift = side * 26f;
            AddFeatheredSmear(mb, cx + smearShift, cy, outerHalfW * 0.54f, outerHalfH * 0.42f, outerHalfW, outerHalfH,
                new Color(0.014f, 0.007f, 0.020f, a * (isHorror ? 0.78f : 0.60f)));
            AddFeatheredSmear(mb, cx + side * 140f, cy - 8f, 96f, 18f, 195f, 44f,
                new Color(isHorror ? 0.14f : 0.02f, 0.008f, isHorror ? 0.028f : 0.045f, a * (isHorror ? 0.28f : 0.18f)));
            if (isHorror)
            {
                AddFeatheredSmear(mb, cx + smearShift * 0.4f, cy + 2f, outerHalfW * 0.34f, outerHalfH * 0.30f, outerHalfW * 0.72f, outerHalfH * 0.78f,
                    new Color(0.24f, 0.010f, 0.036f, a * (0.14f + 0.14f * sev)));
            }

            // 2. Crisp Japanese VN flanking brackets (「 top-left, 」 bottom-right) sliding gently into lock.
            float enterEase = Mathf.Clamp01(p.Elapsed / 0.28f);
            float enterSlide = (1f - enterEase) * (1f - enterEase) * 18f;
            float bxL = p.HalfSpan + (side < 0 ? 12f : 0f) + enterSlide;
            float bxR = p.HalfSpan + (side > 0 ? 12f : 0f) + enterSlide;
            float by = p.TwoLine ? 33f : 22f;
            Color bracketCol = isHorror ? WithAlpha(CrimsonAccent, a * 0.78f) : WithAlpha(p.BaseColor, a * 0.58f);
            mb.AddChevron(new Vector2(cx - bxL + 15f, cy - by), new Vector2(cx - bxL, cy - by), new Vector2(cx - bxL, cy - by + 12f), 1.45f, bracketCol);
            mb.AddChevron(new Vector2(cx + bxR - 15f, cy + by), new Vector2(cx + bxR, cy + by), new Vector2(cx + bxR, cy + by - 12f), 1.45f, bracketCol);

            // 3. Hand-drawn 7-segment organic jagged Death-Line fracture vein slicing asymmetrically beneath prose.
            float lineY = cy + (p.TwoLine ? 38f : 27f);
            float baseSpan = Mathf.Min(outerHalfW * 0.86f, 308f) * Mathf.Lerp(0.40f, 1f, enterEase);
            float leftX = cx - baseSpan * (side < 0 ? 1.09f : 0.89f);
            float rightX = cx + baseSpan * (side > 0 ? 1.09f : 0.89f);
            int nodeIdx = side < 0 ? 3 : 4;
            float jagScale = isHorror ? Mathf.Lerp(4.2f, 6.4f, sev) : 2.2f;

            VeinPts[0] = new Vector2(leftX, lineY + (Hash01(p.Seed * 19 + 3) - 0.5f) * 2.4f);
            VeinPts[7] = new Vector2(rightX, lineY + (Hash01(p.Seed * 23 + 7) - 0.5f) * 2.4f);
            for (int i = 1; i < 7; i++)
            {
                float tJitter = (Hash01(p.Seed * 41 + i * 17) - 0.5f) * 0.052f;
                float px = Mathf.Lerp(leftX, rightX, Mathf.Clamp(i / 7f + tJitter, 0.08f, 0.92f));
                float sign = ((i + p.Seed) & 1) == 0 ? -1f : 1f;
                float weight = i == nodeIdx ? 1.0f : (Mathf.Abs(i - nodeIdx) == 1 ? 0.78f : 0.42f);
                float py = lineY + sign * jagScale * weight * Mathf.Lerp(0.68f, 1.15f, Hash01(p.Seed * 67 + i * 29));
                VeinPts[i] = new Vector2(px, py);
            }

            Color lineMain = isHorror ? CrimsonAccent : Color.Lerp(EyeCyan, p.BaseColor, 0.45f);
            Color lineCore = isHorror ? RingPerfectFlare : Color.white;
            float lineA = a * (isHorror ? 0.94f : 0.76f);

            for (int seg = 0; seg < 7; seg++)
            {
                float distToNode = Mathf.Min(Mathf.Abs(seg - nodeIdx), Mathf.Abs(seg + 1 - nodeIdx));
                float segT = 1f - Mathf.Clamp01(distToNode / 3.5f);
                float segW = isHorror ? Mathf.Lerp(1.00f, 1.95f, segT) : Mathf.Lerp(0.95f, 1.48f, segT);
                AddVeinSegment(mb, VeinPts[seg], VeinPts[seg + 1], segW, lineA, lineMain, lineCore, seg == 0, seg == 6);
            }

            // 4. Four hair-thin (0.7..1.1 px) crooked secondary branching cracks sprouting organically from the vein.
            float crackA = a * (isHorror ? 0.76f : 0.44f);
            EmitBranchCrack(mb, VeinPts[1], new Vector2(-28f, 14f), 0.85f, crackA, lineMain, lineCore, p.Seed * 31 + 1);
            EmitBranchCrack(mb, VeinPts[2], new Vector2(-24f, -15f), 1.02f, crackA, lineMain, lineCore, p.Seed * 37 + 2);
            EmitBranchCrack(mb, VeinPts[nodeIdx], new Vector2(side * 30f, -18f), 1.10f, crackA * 1.06f, lineMain, lineCore, p.Seed * 43 + 3);
            EmitBranchCrack(mb, VeinPts[5], new Vector2(26f, 13f), 0.78f, crackA * 0.92f, lineMain, lineCore, p.Seed * 53 + 4);

            // 5. One sharp glowing concentric Death Point node on the asymmetric primary fracture kink.
            var nodePos = VeinPts[nodeIdx];
            float nodePulse = 0.86f + 0.14f * Mathf.Sin(p.PulseClock * (isHorror ? 11.2f : 5.0f));
            mb.AddDisc(nodePos, 9.2f * nodePulse, WithAlpha(lineMain, a * 0.22f), segments: 20);
            mb.AddRing(nodePos, 8.2f * nodePulse, 1.05f, WithAlpha(lineMain, a * 0.56f), segments: 24);
            mb.AddRing(nodePos, 4.4f * nodePulse, 1.15f, WithAlpha(lineCore, a * 0.76f), segments: 20);
            float flare = 5.4f * nodePulse;
            mb.AddLine(nodePos + new Vector2(-flare, -flare * 0.42f), nodePos + new Vector2(flare, flare * 0.42f), 0.85f, WithAlpha(lineCore, a * 0.70f));
            mb.AddLine(nodePos + new Vector2(-flare * 0.42f, flare), nodePos + new Vector2(flare * 0.42f, -flare), 0.85f, WithAlpha(lineCore, a * 0.70f));
            mb.AddDiamond(nodePos, 2.7f * nodePulse, WithAlpha(lineMain, a * 0.98f));
            mb.AddDisc(nodePos, 1.35f, WithAlpha(lineCore, a * 0.99f), segments: 12);

            // 6. First 0.30 s of a high-dread whisper: ultra-thin (<= 2.4 px) blinding crimson-white needle gleam.
            if (sev >= 0.55f && p.Elapsed < 0.30f)
            {
                float u = Mathf.Clamp01(p.Elapsed / 0.30f);
                float sweep = Mathf.Clamp01(u / 0.40f);
                float slashA = (1f - u) * (1f - u) * Mathf.Lerp(0.80f, 1.0f, sev);
                var sStart = new Vector2(cx - 336f, cy + 32f);
                var sEnd = new Vector2(cx + 336f, cy - 32f);
                AddTintedNeedle(mb, Vector2.Lerp(sStart, sEnd, Mathf.Max(0f, u - 0.16f) * 0.48f), Vector2.Lerp(sStart, sEnd, sweep), Mathf.Lerp(2.35f, 0.55f, u), slashA, CrimsonAccent, Color.white);
                var c0 = new Vector2(nodePos.x - 110f, cy - 22f);
                AddTintedNeedle(mb, c0, Vector2.Lerp(c0, new Vector2(nodePos.x + 135f, cy + 26f), sweep), Mathf.Lerp(1.15f, 0.45f, u), slashA * 0.68f, CrimsonAccent, Color.white);
            }
        }

        /// <summary>
        /// High-impact Tsukihime psychological-split banner backdrop for irreversible route unlocks:
        /// deep feathered obsidian ink-wash ribbon, crimson inner heart glow, Japanese VN corner brackets
        /// with gold filigree ticks, twin hand-drawn jagged Death-Line fracture veins + glowing concentric
        /// Point of Death, expanding entry shock-ring, and twin razor diagonal blade cuts on arrival.
        /// </summary>
        internal static void DrawRouteUnlockBanner(HudMeshBuilder mb, in RouteUnlockBannerParams p)
        {
            float a = p.Alpha;
            if (a <= 0.004f || p.Width < 200f || p.Height < 120f) return;

            float cx = p.CenterX;
            float cy = p.CenterY;
            float enterEase = Mathf.Clamp01(p.Elapsed / 0.30f);
            float easeOut = 1f - (1f - enterEase) * (1f - enterEase);
            float ribbonHalfW = Mathf.Min(p.Width * 0.44f, 356f);
            float innerHalfW = Mathf.Min(p.Width * 0.30f, 248f);

            // 1. Feathered obsidian ink-wash ribbon + deep blood-crimson heart aura (100% legible over sunlit or dark ground).
            AddFeatheredSmear(mb, cx, cy + 2f, innerHalfW * 0.82f, 44f, ribbonHalfW * 1.24f, 76f,
                new Color(0.012f, 0.006f, 0.018f, a * 0.86f));
            AddFeatheredSmear(mb, cx - 18f, cy - 2f, innerHalfW * 0.52f, 24f, innerHalfW * 1.02f, 52f,
                new Color(0.32f, 0.014f, 0.052f, a * 0.38f));
            AddFeatheredSmear(mb, cx + 115f, cy - 10f, 74f, 16f, 178f, 42f,
                new Color(0.24f, 0.010f, 0.044f, a * 0.26f));

            // 2. Crisp Japanese VN flanking brackets (「 top-left, 」 bottom-right) sliding sharply into lock.
            float slide = (1f - easeOut) * 32f;
            float bx = innerHalfW + 14f + slide;
            float by = 52f;
            Color bracketMain = WithAlpha(CrimsonAccent, a * 0.90f);
            Color bracketGold = WithAlpha(GoldCrest, a * 0.62f);
            mb.AddChevron(new Vector2(cx - bx + 22f, cy - by), new Vector2(cx - bx, cy - by), new Vector2(cx - bx, cy - by + 18f), 2.0f, bracketMain);
            mb.AddChevron(new Vector2(cx + bx - 22f, cy + by), new Vector2(cx + bx, cy + by), new Vector2(cx + bx, cy + by - 18f), 2.0f, bracketMain);
            mb.AddChevron(new Vector2(cx + bx - 14f, cy - by), new Vector2(cx + bx, cy - by), new Vector2(cx + bx, cy - by + 11f), 1.15f, bracketGold);
            mb.AddChevron(new Vector2(cx - bx + 14f, cy + by), new Vector2(cx - bx, cy + by), new Vector2(cx - bx, cy + by - 11f), 1.15f, bracketGold);

            // 3. Upper subtle horizontal hairline + flanking diamond crests beside eyebrow tag.
            float topRuleY = cy - 44f;
            float topHalf = Mathf.Min(ribbonHalfW * 0.84f, 256f) * Mathf.Lerp(0.35f, 1f, easeOut);
            if (topHalf > 140f)
            {
                AddVeinSegment(mb, new Vector2(cx - topHalf, topRuleY), new Vector2(cx - 132f, topRuleY), 1.0f, a * 0.66f, CrimsonAccent, RingPerfectFlare, true, false);
                AddVeinSegment(mb, new Vector2(cx + 132f, topRuleY), new Vector2(cx + topHalf, topRuleY), 1.0f, a * 0.66f, CrimsonAccent, RingPerfectFlare, false, true);
            }
            mb.AddDiamond(new Vector2(cx - 126f, topRuleY), 2.6f, WithAlpha(GoldCrest, a * 0.90f));
            mb.AddDiamond(new Vector2(cx + 126f, topRuleY), 2.6f, WithAlpha(GoldCrest, a * 0.90f));

            // 4. Primary hand-drawn 7-segment jagged crimson Death-Line vein slicing cleanly between title & whisper.
            float veinY = cy + 20f;
            float veinSpan = Mathf.Min(ribbonHalfW * 0.90f, 306f) * Mathf.Lerp(0.30f, 1f, easeOut);
            float leftX = cx - veinSpan * 1.04f;
            float rightX = cx + veinSpan * 0.96f;
            const int nodeIdx = 4;

            VeinPts[0] = new Vector2(leftX, veinY + (Hash01(p.Seed * 19 + 3) - 0.5f) * 2.0f);
            VeinPts[7] = new Vector2(rightX, veinY + (Hash01(p.Seed * 23 + 7) - 0.5f) * 2.0f);
            for (int i = 1; i < 7; i++)
            {
                float tJitter = (Hash01(p.Seed * 41 + i * 17) - 0.5f) * 0.044f;
                float px = Mathf.Lerp(leftX, rightX, Mathf.Clamp(i / 7f + tJitter, 0.08f, 0.92f));
                float sign = ((i + p.Seed) & 1) == 0 ? -1f : 1f;
                float weight = i == nodeIdx ? 1.0f : (Mathf.Abs(i - nodeIdx) == 1 ? 0.72f : 0.36f);
                float py = veinY + sign * 5.2f * weight * Mathf.Lerp(0.70f, 1.10f, Hash01(p.Seed * 67 + i * 29));
                VeinPts[i] = new Vector2(px, py);
            }

            float veinA = a * 0.96f;
            for (int seg = 0; seg < 7; seg++)
            {
                float distToNode = Mathf.Min(Mathf.Abs(seg - nodeIdx), Mathf.Abs(seg + 1 - nodeIdx));
                float segT = 1f - Mathf.Clamp01(distToNode / 3.5f);
                float segW = Mathf.Lerp(1.10f, 2.25f, segT);
                AddVeinSegment(mb, VeinPts[seg], VeinPts[seg + 1], segW, veinA, CrimsonAccent, RingPerfectFlare, seg == 0, seg == 6);
            }

            // Secondary capillary fracture branches off the primary vein.
            float branchA = a * 0.78f;
            EmitBranchCrack(mb, VeinPts[1], new Vector2(-34f, 15f), 0.92f, branchA, CrimsonAccent, RingPerfectFlare, p.Seed * 31 + 5);
            EmitBranchCrack(mb, VeinPts[2], new Vector2(-24f, -18f), 1.08f, branchA, CrimsonAccent, RingPerfectFlare, p.Seed * 37 + 9);
            EmitBranchCrack(mb, VeinPts[nodeIdx], new Vector2(36f, -20f), 1.22f, branchA * 1.08f, CrimsonAccent, RingPerfectFlare, p.Seed * 43 + 13);
            EmitBranchCrack(mb, VeinPts[5], new Vector2(32f, 14f), 0.90f, branchA * 0.94f, CrimsonAccent, RingPerfectFlare, p.Seed * 53 + 17);

            // 5. Glowing concentric Point of Death pulsing on the primary fracture kink.
            var nodePos = VeinPts[nodeIdx];
            float nodePulse = 0.86f + 0.14f * Mathf.Sin(p.PulseClock * 10.4f);
            mb.AddDisc(nodePos, 12.5f * nodePulse, WithAlpha(CrimsonAccent, a * 0.24f), segments: 24);
            mb.AddRing(nodePos, 10.6f * nodePulse, 1.25f, WithAlpha(CrimsonAccent, a * 0.64f), segments: 28);
            mb.AddRing(nodePos, 5.4f * nodePulse, 1.35f, WithAlpha(RingPerfectFlare, a * 0.84f), segments: 22);
            float flare = 7.4f * nodePulse;
            mb.AddLine(nodePos + new Vector2(-flare, -flare * 0.42f), nodePos + new Vector2(flare, flare * 0.42f), 1.05f, WithAlpha(RingPerfectFlare, a * 0.82f));
            mb.AddLine(nodePos + new Vector2(-flare * 0.42f, flare), nodePos + new Vector2(flare * 0.42f, -flare), 1.05f, WithAlpha(RingPerfectFlare, a * 0.82f));
            mb.AddDiamond(nodePos, 3.3f * nodePulse, WithAlpha(CrimsonAccent, a * 0.99f));
            mb.AddDisc(nodePos, 1.65f, WithAlpha(Color.white, a * 0.99f), segments: 12);

            // 6. Entry shock-ring burst (0.00..0.68 s) blooming from the Point of Death + twin razor diagonal cuts (0.00..0.44 s).
            if (p.Elapsed < 0.68f)
            {
                float ru = Mathf.Clamp01(p.Elapsed / 0.68f);
                float rEase = 1f - (1f - ru) * (1f - ru);
                float rFade = (1f - ru) * (1f - ru);
                float rad = 14f + rEase * 146f;
                mb.AddRing(nodePos, rad, Mathf.Lerp(5.2f, 1.0f, rEase), WithAlpha(CrimsonAccent, rFade * 0.54f), segments: 56);
                mb.AddRing(nodePos, rad * 0.72f, Mathf.Lerp(2.4f, 0.7f, rEase), WithAlpha(RingPerfectFlare, rFade * 0.66f), segments: 48);
            }

            if (p.Elapsed < 0.44f)
            {
                float su = Mathf.Clamp01(p.Elapsed / 0.44f);
                float sweep = Mathf.Clamp01(su / 0.34f);
                float cutA = (1f - su) * (1f - su);
                var a0 = new Vector2(cx - ribbonHalfW * 1.18f, cy + 44f);
                var a1 = new Vector2(cx + ribbonHalfW * 1.18f, cy - 42f);
                AddTintedNeedle(mb, Vector2.Lerp(a0, a1, Mathf.Max(0f, su - 0.14f) * 0.56f), Vector2.Lerp(a0, a1, sweep),
                    Mathf.Lerp(3.6f, 0.7f, su), cutA * 0.98f, CrimsonAccent, Color.white);
                var b0 = new Vector2(cx + ribbonHalfW * 0.68f, cy + 40f);
                var b1 = new Vector2(cx - ribbonHalfW * 0.62f, cy - 36f);
                AddTintedNeedle(mb, b0, Vector2.Lerp(b0, b1, sweep),
                    Mathf.Lerp(1.8f, 0.5f, su), cutA * 0.72f, CrimsonAccent, RingPerfectFlare);
            }
        }

        static void EmitBranchCrack(
            HudMeshBuilder mb, Vector2 origin, Vector2 delta, float width, float alpha,
            Color mainCol, Color coreCol, int seed)
        {
            if (alpha <= 0.004f) return;
            var end = origin + delta * Mathf.Lerp(0.76f, 1.24f, Hash01(seed * 19 + 5));
            var perp = new Vector2(-delta.y, delta.x).normalized;
            var mid = Vector2.Lerp(origin, end, 0.48f) + perp * ((Hash01(seed * 47 + 11) - 0.5f) * 11f);
            AddVeinSegment(mb, origin, mid, width, alpha, mainCol, coreCol, false, false);
            AddVeinSegment(mb, mid, end, width * 0.78f, alpha * 0.82f, mainCol, coreCol, false, true);
        }

        /// <summary>
        /// Delicate organic jagged crimson Death-Line spiderweb cracks creeping subtly inward
        /// from the 4 extreme screen corners (pure hairlines 0.9..1.5 px, max 108 px inward).
        /// </summary>
        internal static void DrawCornerDeathLines(HudMeshBuilder mb, float w, float h, float intensity01, float pulseClock)
        {
            if (intensity01 <= 0.004f || w < 120f || h < 120f) return;
            float reachBase = Mathf.Lerp(34f, 108f, intensity01);
            float baseAlpha = Mathf.Clamp01(intensity01 * 0.84f * (0.80f + 0.20f * Mathf.Sin(pulseClock * 3.8f)));

            EmitCornerWeb(mb, new Vector2(0f, 0f), new Vector2(1f, 1f), reachBase * 1.00f, baseAlpha, 101, pulseClock);
            EmitCornerWeb(mb, new Vector2(w, 0f), new Vector2(-1f, 1f), reachBase * 0.86f, baseAlpha * 0.92f, 211, pulseClock);
            EmitCornerWeb(mb, new Vector2(w, h), new Vector2(-1f, -1f), reachBase * 0.95f, baseAlpha * 0.96f, 307, pulseClock);
            EmitCornerWeb(mb, new Vector2(0f, h), new Vector2(1f, -1f), reachBase * 0.82f, baseAlpha * 0.88f, 419, pulseClock);
        }

        static void EmitCornerWeb(
            HudMeshBuilder mb, Vector2 corner, Vector2 dirSign, float maxReach, float alpha, int seed, float pulseClock)
        {
            float reach = Mathf.Min(108f, maxReach);
            float baseAng = Mathf.Lerp(0.56f, 0.98f, Hash01(seed * 13 + 3));
            var mainDir = new Vector2(Mathf.Cos(baseAng) * dirSign.x, Mathf.Sin(baseAng) * dirSign.y);
            var perp = new Vector2(-mainDir.y, mainDir.x);

            CornerPts[0] = corner;
            for (int i = 1; i <= 4; i++)
            {
                float jag = (Hash01(seed * 29 + i * 17) - 0.5f) * (i == 4 ? 10f : 18f);
                float shiver = Mathf.Sin(pulseClock * (7f + i * 2.1f) + seed) * 0.45f * alpha;
                var pt = corner + mainDir * (reach * i * 0.25f) + perp * (jag + shiver);
                pt.x = corner.x + Mathf.Clamp(pt.x - corner.x, -108f, 108f);
                pt.y = corner.y + Mathf.Clamp(pt.y - corner.y, -108f, 108f);
                CornerPts[i] = pt;
            }

            for (int i = 0; i < 4; i++)
                AddVeinSegment(mb, CornerPts[i], CornerPts[i + 1], Mathf.Lerp(1.45f, 0.88f, i / 3f), alpha * Mathf.Lerp(1.0f, 0.62f, i / 3f), CrimsonAccent, RingPerfectFlare, false, i == 3);

            EmitBranchCrack(mb, CornerPts[1], new Vector2(dirSign.x * reach * 0.34f, dirSign.y * reach * 0.08f), 1.00f, alpha * 0.78f, CrimsonAccent, RingPerfectFlare, seed + 17);
            EmitBranchCrack(mb, CornerPts[2], new Vector2(dirSign.x * reach * 0.10f, dirSign.y * reach * 0.32f), 0.90f, alpha * 0.68f, CrimsonAccent, RingPerfectFlare, seed + 43);
            AddVeinSegment(mb, corner + new Vector2(dirSign.x * reach * 0.22f, dirSign.y * 4f), corner + new Vector2(dirSign.x * reach * 0.56f, dirSign.y * reach * 0.16f), 0.92f, alpha * 0.54f, CrimsonAccent, RingPerfectFlare, false, true);

            if (alpha > 0.28f)
            {
                float p = 0.84f + 0.16f * Mathf.Sin(pulseClock * 9.5f + seed);
                mb.AddRing(CornerPts[1], 3.4f * p, 0.85f, WithAlpha(CrimsonAccent, alpha * 0.52f), segments: 14);
                mb.AddDisc(CornerPts[1], 1.15f, WithAlpha(RingPerfectFlare, alpha * 0.85f), segments: 10);
            }
        }

        /// <summary>
        /// Whisper-subtle curved dark spectacle-frame edge hints kissing ONLY the outer 4% left/right
        /// margins while glasses are ON in Void; vanishes smoothly when Mystic Eyes open.
        /// </summary>
        internal static void DrawGlassesRimVignette(HudMeshBuilder mb, float w, float h, float alpha01)
        {
            if (alpha01 <= 0.004f || w < 200f || h < 120f) return;
            float maxRimX = w * 0.042f;
            float glintAlpha = 0.085f * alpha01;
            var darkOuter = new Color(0.012f, 0.012f, 0.024f, 0.19f * alpha01);
            var darkZero = new Color(0.012f, 0.012f, 0.024f, 0f);
            var rimGlint = new Color(0.76f, 0.86f, 0.98f, glintAlpha);

            for (int side = -1; side <= 1; side += 2)
            {
                float edgeX = side < 0 ? 0f : w;
                float dir = side < 0 ? 1f : -1f;
                for (int i = 0; i <= 10; i++)
                {
                    float v = i / 10f;
                    float depth = maxRimX * (0.34f + 0.66f * Mathf.Pow(Mathf.Sin(v * Mathf.PI), 0.62f));
                    RimOuterPts[i] = new Vector2(edgeX, v * h);
                    RimInnerPts[i] = new Vector2(edgeX + dir * depth, v * h);
                }
                for (int i = 0; i < 10; i++)
                    mb.AddQuad(RimOuterPts[i], RimInnerPts[i], RimInnerPts[i + 1], RimOuterPts[i + 1], darkOuter, darkZero, darkZero, darkOuter);
                for (int i = 2; i < 8; i++)
                {
                    float segA = Mathf.Sin(((i - 1.5f) / 6f) * Mathf.PI);
                    mb.AddLine(Vector2.Lerp(RimOuterPts[i], RimInnerPts[i], 0.56f), Vector2.Lerp(RimOuterPts[i + 1], RimInnerPts[i + 1], 0.56f), 1.0f, WithAlpha(rimGlint, glintAlpha * segA));
                }
            }
        }

        /// <summary>
        /// Anime-cinematic Mystic Eye of Death Perception gauge: 14+14 curved Bezier almond eye,
        /// concentric iris with 8 striations + crimson slit low-vision shift, glasses-ON closed lid +
        /// silver glint, cooldown X-fracture scar, and sweeping tapered Death-Line wings.
        /// </summary>
        internal static void DrawVoidEyeGauge(HudMeshBuilder mb, in EyeGaugeParams p)
        {
            if (p.Width < 20f || p.Height < 12f) return;

            float cx = p.Width * 0.5f + p.TremorX;
            float cy = 18.5f;
            float lowT = Mathf.Clamp01((0.32f - p.VisionFraction) / 0.32f);
            float fillFrac = p.OnCooldown ? p.CooldownProgress : p.VisionFraction;
            float rejectT = p.RejectFlash01;

            AddFeatheredSmear(mb, cx, cy + 1f, 98f, 6f, 164f, 19f, new Color(0.014f, 0.009f, 0.024f, 0.62f));

            Color wingCol, wingCore, rimCol;
            if (p.OnCooldown)
            {
                wingCol = Color.Lerp(new Color(0.66f, 0.16f, 0.26f, 0.74f), new Color(1.00f, 0.16f, 0.26f, 0.98f), rejectT);
                wingCore = Color.Lerp(new Color(0.94f, 0.56f, 0.62f, 0.64f), RingPerfectFlare, rejectT);
                rimCol = Color.Lerp(new Color(0.86f, 0.26f, 0.36f, 0.80f), CrimsonAccent, rejectT);
            }
            else if (!p.RevealTrail)
            {
                wingCol = new Color(0.56f, 0.66f, 0.82f, 0.66f);
                wingCore = new Color(0.86f, 0.92f, 1.00f, 0.56f);
                rimCol = new Color(0.68f, 0.76f, 0.88f, 0.64f);
            }
            else if (lowT > 0f)
            {
                float throb = 0.80f + 0.20f * Mathf.Sin(p.PulseClock * 13.5f);
                wingCol = Color.Lerp(new Color(0.96f, 0.20f, 0.38f, 0.96f), new Color(1.00f, 0.12f, 0.22f, 0.98f * throb), lowT);
                wingCore = new Color(1.00f, 0.90f, 0.88f, 0.95f * throb);
                rimCol = Color.Lerp(CrimsonSoft, new Color(1.00f, 0.20f, 0.30f, 0.98f), lowT);
            }
            else
            {
                float tVis = Mathf.Clamp01((p.VisionFraction - 0.32f) / 0.68f);
                wingCol = Color.Lerp(new Color(0.92f, 0.22f, 0.42f, 0.95f), EyeCyan, tVis);
                wingCore = Color.Lerp(RingPerfectFlare, new Color(0.90f, 0.99f, 1.00f, 0.97f), tVis);
                rimCol = Color.Lerp(CrimsonSoft, new Color(0.64f, 0.95f, 1.00f, 0.95f), tVis);
            }

            // 1. Sweeping multi-segment curved razor Death-Line wings extending left & right.
            const float wingStart = 24.5f;
            const float wingSpan = 132f;
            bool eyesActive = p.RevealTrail && !p.OnCooldown;
            DrawSweepingWing(mb, cx, cy, -1f, wingStart, wingSpan, fillFrac, wingCol, wingCore, rimCol, eyesActive, p.PulseClock);
            DrawSweepingWing(mb, cx, cy, +1f, wingStart, wingSpan, fillFrac, wingCol, wingCore, rimCol, eyesActive, p.PulseClock);

            if (eyesActive && p.VisionFraction < 0.38f)
            {
                float strain = Mathf.Clamp01((0.38f - p.VisionFraction) / 0.38f);
                float tickA = strain * (0.68f + 0.32f * Mathf.Sin(p.PulseClock * 16f)) * 0.92f;
                int count = strain > 0.55f ? 4 : 3;
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int k = 0; k < count; k++)
                    {
                        float u = 0.14f + k * 0.22f;
                        float fx = cx + side * (wingStart + wingSpan * u) + Mathf.Sin(p.PulseClock * (18f + k * 4.5f) + side) * 1.2f;
                        float fy = WingSpineY(cy, u);
                        float h = Mathf.Lerp(5.8f, 3.8f, u);
                        AddDeathNeedle(mb, new Vector2(fx - side * 2.2f, fy - h), new Vector2(fx + side * 2.6f, fy + h), 1.35f, tickA);
                    }
                }
            }

            // 2. Central anime-stylized Mystic Eye of Death Perception.
            DrawCentralMysticEye(mb, cx, cy, p, lowT, rimCol);

            // 3. Delicate Stamina / Stealth razor hairline tucked cleanly underneath at y = 40.5.
            if (p.ShowStamina)
            {
                const float sy = 40.5f;
                const float maxHalf = 82f;
                Color stCol = p.IsCrouching
                    ? new Color(0.56f, 0.68f, 0.96f, 0.80f)
                    : Color.Lerp(new Color(0.96f, 0.30f, 0.26f, 0.90f), new Color(0.82f, 0.90f, 0.98f, 0.82f), p.Stamina01);
                var stTrack = new Color(0.06f, 0.07f, 0.12f, 0.58f);
                mb.AddQuad(new Vector2(cx - maxHalf, sy), new Vector2(cx, sy - 1.2f), new Vector2(cx + maxHalf, sy), new Vector2(cx, sy + 1.2f), WithAlpha(stTrack, 0f), stTrack, WithAlpha(stTrack, 0f), stTrack);
                float fillHalf = Mathf.Max(4f, maxHalf * (p.IsCrouching ? 1f : p.Stamina01));
                AddTintedNeedle(mb, new Vector2(cx - fillHalf, sy), new Vector2(cx + fillHalf, sy), 1.45f, stCol.a, stCol, Color.white);
                mb.AddDiamond(new Vector2(cx, sy), 2.0f, WithAlpha(stCol, 0.92f));
            }
        }

        static void DrawCentralMysticEye(HudMeshBuilder mb, float cx, float cy, in EyeGaugeParams p, float lowT, Color rimCol)
        {
            const float eyeHalfW = 21.5f;
            var eyeCenter = new Vector2(cx, cy);

            if (!p.RevealTrail && !p.OnCooldown)
            {
                // Behind glasses: serene curved closed eyelid arc + soft crease + silver spectacle-glint flecks.
                var pL = new Vector2(cx - 19.5f, cy - 0.8f);
                var pR = new Vector2(cx + 19.5f, cy - 0.8f);
                var c1 = new Vector2(cx - 9.5f, cy + 5.2f);
                var c2 = new Vector2(cx + 9.5f, cy + 5.2f);
                for (int i = 0; i <= LidSegments; i++)
                    UpperLidPts[i] = EvalCubicBezier(pL, c1, c2, pR, i / (float)LidSegments);

                var pocket = new Color(0.05f, 0.06f, 0.11f, 0.45f);
                var zero = new Color(0.05f, 0.06f, 0.11f, 0f);
                for (int i = 0; i < LidSegments; i++)
                    mb.AddQuad(UpperLidPts[i] + new Vector2(0f, -4.4f), UpperLidPts[i + 1] + new Vector2(0f, -4.4f), UpperLidPts[i + 1], UpperLidPts[i], zero, zero, pocket, pocket);

                mb.AddPolyline(UpperLidPts, 0, LidSegments + 1, 1.85f, new Color(0.76f, 0.84f, 0.94f, 0.86f));
                EmitLidCrease(mb, pL, new Vector2(cx - 9f, cy - 5.4f), new Vector2(cx + 9f, cy - 5.4f), pR, new Color(0.66f, 0.74f, 0.88f, 0.34f));

                for (int k = 0; k < 3; k++)
                {
                    int idx = 3 + k * 4;
                    var pt = UpperLidPts[idx];
                    mb.AddLine(pt, pt + new Vector2((idx - 7) * 0.35f, 2.6f), 0.85f, new Color(0.72f, 0.80f, 0.92f, 0.52f));
                }

                float glint = 0.44f + 0.28f * Mathf.Sin(p.PulseClock * 2.2f);
                var glintCol = new Color(0.88f, 0.95f, 1.00f, glint);
                AddTintedNeedle(mb, new Vector2(cx - 14.5f, cy - 1.4f), new Vector2(cx - 8.2f, cy - 7.8f), 1.35f, glint, glintCol, Color.white);
                AddTintedNeedle(mb, new Vector2(cx - 9.4f, cy - 1.2f), new Vector2(cx - 5.4f, cy - 5.2f), 0.80f, glint * 0.65f, glintCol, Color.white);
                AddTintedNeedle(mb, new Vector2(cx + 9.2f, cy - 0.8f), new Vector2(cx + 13.8f, cy - 5.4f), 0.95f, glint * 0.72f, glintCol, Color.white);
                return;
            }

            // Build 14-segment upper & 14-segment lower curved Bezier almond contour.
            float upperH = p.OnCooldown ? 3.2f : 11.4f;
            float lowerH = p.OnCooldown ? 2.6f : 7.6f;
            var leftCorner = new Vector2(cx - eyeHalfW, cy + 1.0f);
            var rightCorner = new Vector2(cx + eyeHalfW, cy + 1.0f);
            var uC1 = new Vector2(cx - eyeHalfW * 0.54f, cy - upperH * 1.48f);
            var uC2 = new Vector2(cx + eyeHalfW * 0.54f, cy - upperH * 1.48f);
            var lC1 = new Vector2(cx + eyeHalfW * 0.52f, cy + lowerH * 1.36f);
            var lC2 = new Vector2(cx - eyeHalfW * 0.52f, cy + lowerH * 1.36f);

            for (int i = 0; i <= LidSegments; i++)
            {
                float t = i / (float)LidSegments;
                UpperLidPts[i] = EvalCubicBezier(leftCorner, uC1, uC2, rightCorner, t);
                LowerLidPts[i] = EvalCubicBezier(rightCorner, lC1, lC2, leftCorner, t);
            }
            for (int i = 0; i < LidSegments; i++)
            {
                EyeContourPts[i] = UpperLidPts[i];
                EyeContourPts[LidSegments + i] = LowerLidPts[i];
            }

            Color scleraInner = p.OnCooldown
                ? new Color(0.14f, 0.02f, 0.04f, 0.95f)
                : Color.Lerp(new Color(0.03f, 0.11f, 0.18f, 0.96f), new Color(0.20f, 0.02f, 0.05f, 0.96f), lowT);
            var scleraOuter = new Color(0.015f, 0.012f, 0.028f, 0.98f);
            int totalPts = LidSegments * 2;
            for (int i = 0; i < totalPts; i++)
                mb.AddTriangle(eyeCenter, EyeContourPts[i], EyeContourPts[(i + 1) % totalPts], scleraInner, scleraOuter, scleraOuter);

            if (p.OnCooldown)
            {
                mb.AddPolyline(UpperLidPts, 0, LidSegments + 1, 1.7f, rimCol);
                mb.AddPolyline(LowerLidPts, 0, LidSegments + 1, 1.25f, WithAlpha(rimCol, 0.72f));
                mb.AddLine(new Vector2(cx - 18.5f, cy + 0.8f), new Vector2(cx + 18.5f, cy + 0.8f), 1.5f, new Color(0.24f, 0.02f, 0.05f, 0.92f));

                float rT = p.RejectFlash01;
                float scarA = Mathf.Clamp01(0.80f + 0.20f * Mathf.Sin(p.PulseClock * 12f) + rT * 0.35f);
                float sx = 15.5f + rT * 3.8f;
                float sy = 9.5f + rT * 2.6f;
                float sw = 2.4f + rT * 2.0f;
                var kinkA = new Vector2(cx - 1.8f, cy + 1.4f);
                var kinkB = new Vector2(cx + 2.0f, cy - 1.2f);
                AddVeinSegment(mb, new Vector2(cx - sx, cy - sy), kinkA, sw, scarA, CrimsonAccent, RingPerfectFlare, true, false);
                AddVeinSegment(mb, kinkA, new Vector2(cx + sx, cy + sy), sw, scarA, CrimsonAccent, RingPerfectFlare, false, true);
                AddVeinSegment(mb, new Vector2(cx + sx, cy - sy), kinkB, sw, scarA, CrimsonAccent, RingPerfectFlare, true, false);
                AddVeinSegment(mb, kinkB, new Vector2(cx - sx, cy + sy), sw, scarA, CrimsonAccent, RingPerfectFlare, false, true);
                return;
            }

            // Active Mystic Eye: luminous concentric iris + 8 radial striations + pupil/crimson slit + catchlights.
            var irisCenter = new Vector2(cx, cy - 0.5f);
            float irisR = 6.9f * (0.93f + 0.07f * Mathf.Sin(p.PulseClock * (lowT > 0.05f ? 15f : 4.8f)));
            Color limbalCol = Color.Lerp(EyeCyan, CrimsonAccent, lowT);
            Color irisBodyCol = Color.Lerp(EyeSky, new Color(0.92f, 0.24f, 0.34f, 1f), lowT);
            Color innerGlowCol = Color.Lerp(new Color(0.84f, 0.98f, 1.00f, 1f), new Color(1.00f, 0.72f, 0.74f, 1f), lowT);

            mb.AddRing(irisCenter, irisR + 0.8f, 3.8f, WithAlpha(limbalCol, 0.24f), segments: 28);
            mb.AddDisc(irisCenter, irisR - 0.2f, WithAlpha(irisBodyCol, 0.44f), segments: 28);
            mb.AddDisc(irisCenter, irisR * 0.64f, WithAlpha(innerGlowCol, 0.24f), segments: 22);
            mb.AddRing(irisCenter, irisR, 1.65f, WithAlpha(limbalCol, 0.96f), segments: 28);

            float rotOff = 0.19f + Mathf.Sin(p.PulseClock * 0.8f) * 0.05f;
            Color striaCol = WithAlpha(innerGlowCol, lowT > 0.2f ? 0.62f : 0.72f);
            for (int s = 0; s < 8; s++)
            {
                float ang = s * (Mathf.PI * 0.25f) + rotOff;
                var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                mb.AddLine(irisCenter + dir * (irisR * 0.36f), irisCenter + dir * (irisR * 0.93f), 0.75f, striaCol);
            }
            mb.AddRing(irisCenter, irisR * 0.56f, 0.85f, WithAlpha(innerGlowCol, 0.58f), segments: 24);

            // Obsidian pupil morphing smoothly into a fierce glowing crimson vertical slit below 32% vision.
            mb.AddDisc(irisCenter, Mathf.Lerp(2.55f, 0.70f, lowT), new Color(0.018f, 0.032f, 0.062f, 0.99f), segments: 18);
            if (lowT <= 0.15f)
                mb.AddRing(irisCenter, 2.65f, 0.75f, WithAlpha(EyeCyan, 0.65f * (1f - lowT / 0.15f)), segments: 18);
            if (lowT > 0.04f)
            {
                float slitW = Mathf.Lerp(1.65f, 0.92f, lowT) * (1f + 0.14f * Mathf.Sin(p.PulseClock * 18f));
                float slitH = Mathf.Lerp(2.90f, 6.25f, lowT);
                EmitSlitQuad(mb, irisCenter, slitW + 0.85f, slitH + 0.85f, WithAlpha(CrimsonAccent, 0.88f * lowT));
                EmitSlitQuad(mb, irisCenter, slitW, slitH, Color.Lerp(new Color(0.04f, 0.05f, 0.09f, 0.98f), new Color(0.24f, 0.01f, 0.04f, 0.99f), lowT));
                mb.AddDisc(irisCenter, 1.25f * lowT, WithAlpha(RingPerfectFlare, 0.98f * lowT), segments: 10);
            }

            mb.AddDisc(irisCenter + new Vector2(-2.25f, -2.15f), 1.35f, new Color(0.98f, 1.00f, 1.00f, 0.96f), segments: 10);
            mb.AddDisc(irisCenter + new Vector2(2.05f, 1.95f), 0.68f, new Color(0.90f, 0.99f, 1.00f, 0.76f), segments: 8);

            // Upper eyelid cast shadow + sculpted upper/lower lashes + outer flicks + lid crease.
            var lidShadow = new Color(0.01f, 0.008f, 0.022f, 0.56f);
            var lidZero = new Color(0.01f, 0.008f, 0.022f, 0f);
            for (int i = 1; i < LidSegments - 1; i++)
                mb.AddQuad(UpperLidPts[i], UpperLidPts[i + 1], UpperLidPts[i + 1] + new Vector2(0f, 3.2f), UpperLidPts[i] + new Vector2(0f, 3.2f), lidShadow, lidShadow, lidZero, lidZero);

            mb.AddPolyline(UpperLidPts, 0, LidSegments + 1, 2.15f, rimCol);
            mb.AddPolyline(LowerLidPts, 0, LidSegments + 1, 1.15f, WithAlpha(rimCol, 0.74f));
            mb.AddLine(leftCorner, leftCorner + new Vector2(-4.4f, -1.6f), 1.55f, WithAlpha(rimCol, 0.88f));
            mb.AddLine(rightCorner, rightCorner + new Vector2(4.4f, -1.6f), 1.55f, WithAlpha(rimCol, 0.88f));
            EmitLidCrease(mb, leftCorner, uC1 + new Vector2(0f, -3.2f), uC2 + new Vector2(0f, -3.2f), rightCorner, WithAlpha(rimCol, 0.42f));
        }

        static void EmitLidCrease(HudMeshBuilder mb, Vector2 p0, Vector2 c1, Vector2 c2, Vector2 p3, Color col)
        {
            for (int i = 0; i <= 10; i++)
                CreasePts[i] = EvalCubicBezier(p0, c1, c2, p3, 0.14f + (i / 10f) * 0.72f);
            mb.AddPolyline(CreasePts, 0, 11, 0.85f, col);
        }

        static void EmitSlitQuad(HudMeshBuilder mb, Vector2 c, float w, float h, Color col) =>
            mb.AddQuad(c + new Vector2(0f, -h), c + new Vector2(w, 0f), c + new Vector2(0f, h), c + new Vector2(-w, 0f), col, col, col, col);

        static float WingSpineY(float cy, float u) =>
            cy + 0.6f - Mathf.Sin(u * Mathf.PI * 0.86f) * 3.4f + u * u * 1.4f;

        static float WingHalfThickness(float u) =>
            Mathf.Lerp(3.45f, 0.26f, Mathf.Pow(Mathf.Clamp01(u), 0.76f));

        static void DrawSweepingWing(
            HudMeshBuilder mb, float cx, float cy, float dir,
            float startOff, float span, float fillFrac,
            Color fillCol, Color coreCol, Color rimCol, bool activeEyes, float pulseClock)
        {
            for (int i = 0; i <= WingSegments; i++)
            {
                float u = i / (float)WingSegments;
                float x = cx + dir * (startOff + span * u);
                float y = WingSpineY(cy, u);
                float h = WingHalfThickness(u);
                WingCenterPts[i] = new Vector2(x, y);
                WingTopPts[i] = new Vector2(x, y - h);
                WingBotPts[i] = new Vector2(x, y + h);
            }

            var trackIn = new Color(0.025f, 0.018f, 0.045f, 0.80f);
            var trackOut = new Color(0.025f, 0.018f, 0.045f, 0.34f);
            for (int i = 0; i < WingSegments; i++)
            {
                Color c0 = Color.Lerp(trackIn, trackOut, i / (float)WingSegments);
                Color c1 = Color.Lerp(trackIn, trackOut, (i + 1) / (float)WingSegments);
                mb.AddQuad(WingTopPts[i], WingTopPts[i + 1], WingBotPts[i + 1], WingBotPts[i], c0, c1, c1, c0);
            }
            mb.AddPolyline(WingTopPts, 0, WingSegments + 1, 0.85f, WithAlpha(rimCol, 0.30f));
            mb.AddPolyline(WingBotPts, 0, WingSegments + 1, 0.80f, WithAlpha(rimCol, 0.24f));

            float notchX = cx + dir * (startOff + span * 0.32f);
            float notchY = WingSpineY(cy, 0.32f);
            mb.AddLine(new Vector2(notchX, notchY - 4.2f), new Vector2(notchX, notchY + 4.2f), 0.9f, new Color(0.96f, 0.24f, 0.34f, 0.34f));

            // Delicate trailing Death-Line filaments & outer crystalline tip node.
            var tipPt = WingCenterPts[WingSegments];
            float tipPulse = activeEyes ? (0.72f + 0.28f * Mathf.Sin(pulseClock * 5.2f + dir)) : 0.45f;
            AddTintedNeedle(mb, tipPt, tipPt + new Vector2(dir * 13.5f, -2.8f), 0.95f, 0.62f * tipPulse, rimCol, coreCol);
            AddTintedNeedle(mb, WingCenterPts[WingSegments - 1], tipPt + new Vector2(dir * 8.5f, 3.6f), 0.78f, 0.44f * tipPulse, rimCol, coreCol);
            mb.AddDiamond(tipPt, 1.55f, WithAlpha(rimCol, 0.54f * tipPulse));

            float f = Mathf.Clamp01(fillFrac);
            if (f <= 0.008f) return;

            float exactSeg = f * WingSegments;
            int fullSegs = Mathf.FloorToInt(exactSeg);
            float rem = exactSeg - fullSegs;
            for (int i = 0; i < WingSegments; i++)
            {
                if (i > fullSegs || (i == fullSegs && rem <= 0.01f)) break;
                float u0 = i / (float)WingSegments;
                float u1 = i == fullSegs ? f : ((i + 1) / (float)WingSegments);
                bool isTip = i == fullSegs || (i == WingSegments - 1 && rem <= 0.01f);
                var p0 = new Vector2(cx + dir * (startOff + span * u0), WingSpineY(cy, u0));
                var p1 = new Vector2(cx + dir * (startOff + span * u1), WingSpineY(cy, u1));
                float h0 = WingHalfThickness(u0);
                float h1 = isTip ? (WingHalfThickness(u1) * 0.28f) : WingHalfThickness(u1);

                EmitHorizontalBand(mb, p0, p1, h0 * 1.75f, h1 * 1.75f, WithAlpha(fillCol, fillCol.a * 0.28f), WithAlpha(fillCol, isTip ? 0f : fillCol.a * 0.24f));
                EmitHorizontalBand(mb, p0, p1, h0 * 0.78f, h1 * 0.78f, fillCol, WithAlpha(fillCol, isTip ? fillCol.a * 0.65f : fillCol.a));
                EmitHorizontalBand(mb, p0, p1, Mathf.Max(0.45f, h0 * 0.24f), isTip ? 0.25f : Mathf.Max(0.40f, h1 * 0.24f), coreCol, WithAlpha(coreCol, isTip ? 0.35f : coreCol.a));
            }

            var fillTip = new Vector2(cx + dir * (startOff + span * f), WingSpineY(cy, f));
            mb.AddDisc(fillTip, 4.0f, WithAlpha(fillCol, 0.28f), segments: 12);
            mb.AddDiamond(fillTip, 2.2f, WithAlpha(coreCol, 0.96f));
        }

        static void EmitHorizontalBand(HudMeshBuilder mb, Vector2 p0, Vector2 p1, float h0, float h1, Color c0, Color c1) =>
            mb.AddQuad(p0 + new Vector2(0f, -h0), p1 + new Vector2(0f, -h1), p1 + new Vector2(0f, h1), p0 + new Vector2(0f, h0), c0, c1, c1, c0);

        /// <summary>
        /// Connecting silver hairlines along the shallow crescent shard arc + ornate double-diamond antique-gold Key filigree crest.
        /// </summary>
        internal static void DrawVoidShardCrescentAndKey(
            HudMeshBuilder mb, float width, int shardMax, int collected, bool keyCollected, float pulseClock)
        {
            int count = Mathf.Clamp(shardMax, 1, 10);
            int got = Mathf.Clamp(collected, 0, count);
            float shimmer = 0.84f + 0.16f * Mathf.Sin(pulseClock * 3.4f);
            var dimThread = new Color(0.64f, 0.74f, 0.88f, 0.20f);
            var litThread = new Color(0.76f, 0.96f, 1.00f, 0.62f * shimmer);

            for (int i = 0; i < count - 1; i++)
            {
                bool linkLit = (i + 1) < got;
                mb.AddLine(GetShardSlotCenter(i, count, width), GetShardSlotCenter(i + 1, count, width), linkLit ? 1.15f : 0.75f, linkLit ? litThread : dimThread);
            }
            for (int i = 0; i < got; i++)
                mb.AddDisc(GetShardSlotCenter(i, count, width), 5.4f, new Color(0.42f, 0.92f, 1.00f, 0.18f * shimmer), segments: 12);

            var lastShard = GetShardSlotCenter(count - 1, count, width);
            var keyCenter = GetKeyCrestCenter(count, width);
            mb.AddLine(lastShard + new Vector2(6f, 0f), keyCenter + new Vector2(-10f, 0f), 0.8f,
                keyCollected ? new Color(1.00f, 0.86f, 0.44f, 0.48f) : new Color(0.72f, 0.66f, 0.48f, 0.18f));

            // Ornate double-diamond antique-gold Key filigree crest.
            float keyPulse = 0.82f + 0.18f * Mathf.Sin(pulseClock * 3.8f);
            Color outerGold = keyCollected ? new Color(1.00f, 0.86f, 0.40f, 0.96f * keyPulse) : new Color(0.78f, 0.66f, 0.36f, 0.32f);
            Color innerGold = keyCollected ? new Color(1.00f, 0.96f, 0.74f, 0.98f) : new Color(0.14f, 0.11f, 0.06f, 0.56f);

            if (keyCollected)
                mb.AddDisc(keyCenter, 10.5f * keyPulse, new Color(1.00f, 0.80f, 0.28f, 0.24f * keyPulse), segments: 16);

            EmitDiamondOutline(mb, keyCenter, 7.4f, keyCollected ? 1.25f : 0.95f, outerGold);
            mb.AddLine(keyCenter + new Vector2(-10.2f, 0f), keyCenter + new Vector2(-7.4f, 0f), 0.95f, outerGold);
            mb.AddLine(keyCenter + new Vector2(7.4f, 0f), keyCenter + new Vector2(10.2f, 0f), 0.95f, outerGold);
            mb.AddLine(keyCenter + new Vector2(0f, 7.4f), keyCenter + new Vector2(0f, 10.2f), 1.0f, outerGold);
            mb.AddLine(keyCenter + new Vector2(0f, 9.2f), keyCenter + new Vector2(2.6f, 9.2f), 0.9f, outerGold);

            mb.AddDiamond(keyCenter, 4.1f, keyCollected ? new Color(1.00f, 0.82f, 0.30f, 0.96f * keyPulse) : innerGold);
            EmitDiamondOutline(mb, keyCenter, 4.1f, 0.9f, keyCollected ? innerGold : outerGold);
            if (keyCollected)
                mb.AddDisc(keyCenter, 1.4f, Color.white, segments: 10);
        }

        static void EmitDiamondOutline(HudMeshBuilder mb, Vector2 c, float r, float w, Color col)
        {
            DiamondPts[0] = new Vector2(c.x, c.y - r);
            DiamondPts[1] = new Vector2(c.x + r, c.y);
            DiamondPts[2] = new Vector2(c.x, c.y + r);
            DiamondPts[3] = new Vector2(c.x - r, c.y);
            mb.AddClosedPolygonOutline(DiamondPts, 4, w, col);
        }

        internal static void DrawParanoiaDeathLines(HudMeshBuilder mb, in ParanoiaDeathLinesParams p)
        {
            if (p.Intensity <= 0.01f) return;
            var tc = new Vector2(p.TargetScreenNorm.x * p.Width, p.TargetScreenNorm.y * p.Height);
            float cutSpan = Mathf.Min(p.Width, p.Height) * 0.088f;

            if (p.HasCursorTether)
            {
                var mc = new Vector2(p.CursorScreenNorm.x * p.Width, p.CursorScreenNorm.y * p.Height);
                float jerkWave = Mathf.Sin(Time.unscaledTime * 10.5f) * Mathf.Sin(Time.unscaledTime * 5.1f);
                float jerkBoost = jerkWave > 0.45f ? 1.45f : 0.85f;
                float tetherAlpha = Mathf.Clamp01(p.Intensity * (0.42f + 0.42f * p.CursorPullStrength) * jerkBoost);
                float sway = Mathf.Sin(p.PulseClock * 18f) * (jerkWave > 0.45f ? 0.35f : 1f);
                if (EmitBowedThread(mb, mc, tc, 18f, 12f, 0.03f, sway, 2.4f * jerkBoost, tetherAlpha))
                    mb.AddRing(mc, 12f + 3f * Mathf.Sin(p.PulseClock * 12f), 1.6f, WithAlpha(CrimsonAccent, tetherAlpha * 0.72f), segments: 24);
            }
            else if (p.HasChairThread)
            {
                var hc = new Vector2(p.HeroScreenNorm.x * p.Width, p.HeroScreenNorm.y * p.Height);
                EmitBowedThread(mb, hc, tc, 14f, 9f, 0.04f, Mathf.Sin(p.PulseClock * 22f), 2.2f, Mathf.Clamp01(p.Intensity * 0.88f));
            }

            for (int c = 0; c < 6; c++)
            {
                float phaseShift = 0.72f + 0.28f * Mathf.Sin(p.PulseClock * (4.2f + c * 0.9f) + c * 1.7f);
                float ang = (c / 6f) * Mathf.PI + 0.24f + Mathf.Sin(p.PulseClock * 1.4f + c) * 0.05f;
                var dv = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                var off = new Vector2(-dv.y, dv.x) * ((Hash01(c * 73 + 11) - 0.5f) * 28f);
                float span = cutSpan * Mathf.Lerp(0.72f, 1.24f, Hash01(c * 41 + 7));
                AddDeathNeedle(mb, tc + off - dv * span, tc + off + dv * span, 2.6f, p.Intensity * phaseShift * 0.92f);
            }

            float ringShrink = (p.PulseClock * 0.95f) % 1f;
            float breathe = 0.88f + 0.12f * Mathf.Sin(p.PulseClock * 6.4f);
            mb.AddRing(tc, Mathf.Lerp(46f, 10f, ringShrink), 1.8f, WithAlpha(CrimsonAccent, (1f - ringShrink) * ringShrink * 3.4f * p.Intensity), segments: 36);
            mb.AddRing(tc, 22f * breathe, 1.4f, WithAlpha(CrimsonSoft, 0.52f * p.Intensity), segments: 32);

            float dotPulse = 0.86f + 0.14f * Mathf.Sin(p.PulseClock * 14f);
            mb.AddDisc(tc, 11.5f * dotPulse, WithAlpha(CrimsonAccent, 0.36f * p.Intensity), segments: 24);
            mb.AddDiamond(tc, 5.6f * dotPulse, WithAlpha(CrimsonAccent, 0.96f * p.Intensity));
            mb.AddDisc(tc, 2.4f, WithAlpha(RingPerfectFlare, 0.98f * p.Intensity), segments: 12);
        }

        static bool EmitBowedThread(
            HudMeshBuilder mb, Vector2 from, Vector2 to, float minDist, float maxBow, float bowRatio, float swayUnit, float width, float alpha)
        {
            float distPx = Vector2.Distance(from, to);
            if (distPx <= minDist) return false;
            var dir = (to - from) / distPx;
            var mid = (from + to) * 0.5f + new Vector2(-dir.y, dir.x) * (swayUnit * Mathf.Min(maxBow, distPx * bowRatio));
            AddDeathNeedle(mb, from, mid, width, alpha * 0.88f);
            AddDeathNeedle(mb, mid, to, width * 1.16f, alpha);
            return true;
        }

        /// <summary>
        /// Renders a restrained warm-gold edge glint pointing toward the last burning streetlamp during
        /// <c>StreetBlackout</c> ONLY when the lamp is actually offscreen (zero HUD clutter once in view).
        /// </summary>
        internal static void DrawLampBeaconArrow(HudMeshBuilder mb, float width, float height, Vector2 lampNorm, float alpha, float pulseClock)
        {
            if (alpha <= 0.01f || width < 60f || height < 60f) return;
            bool offscreen = lampNorm.x < 0.05f || lampNorm.x > 0.95f || lampNorm.y < 0.08f || lampNorm.y > 0.86f;
            if (!offscreen) return;

            var center = new Vector2(width * 0.5f, height * 0.5f);
            var delta = new Vector2(lampNorm.x * width, lampNorm.y * height) - center;
            float dist = delta.magnitude;
            var dir = dist > 1e-3f ? delta / dist : Vector2.right;
            var perp = new Vector2(-dir.y, dir.x);
            float pulse = 0.78f + 0.22f * Mathf.Sin(pulseClock * 5.2f);
            float a = Mathf.Clamp01(alpha * 0.56f * pulse);

            float halfW = width * 0.44f;
            float halfH = height * 0.35f;
            float tx = Mathf.Abs(dir.x) > 1e-4f ? halfW / Mathf.Abs(dir.x) : 1e6f;
            float ty = Mathf.Abs(dir.y) > 1e-4f ? halfH / Mathf.Abs(dir.y) : 1e6f;
            var arrowPos = center + dir * Mathf.Min(tx, ty);

            var tip = arrowPos + dir * 13f;
            var wingL = arrowPos - dir * 8f + perp * 10f;
            var wingR = arrowPos - dir * 8f - perp * 10f;

            mb.AddDisc(arrowPos, 20f * pulse, WithAlpha(GoldCrest, a * 0.22f), segments: 18);
            mb.AddChevron(wingL, tip, wingR, 2.0f, WithAlpha(GoldCrest, a));
        }

        /// <summary>
        /// Top-center Tsukihime Lunar Eclipse Timepiece for Void Trials: a central Blue-Glass Moon whose
        /// parametric lunar phase wanes cleanly into a crescent as time runs out (igniting into a Blood-Moon
        /// Eclipse in urgent or post-Duel escape mode), flanked by curved horizon Death-Line needles and VN brackets.
        /// </summary>
        internal static void DrawVoidTimerGauge(HudMeshBuilder mb, in VoidTimerParams p)
        {
            if (p.Width < 80f || p.Height < 20f) return;

            float cx = p.Width * 0.5f + p.TremorX;
            float cy = 20.5f;
            float frac = Mathf.Clamp01(p.FillFraction);
            bool urgent = p.EscapeMode || p.Critical;
            bool warn = !urgent && p.LowTime;
            float pulse = urgent
                ? (0.76f + 0.24f * Mathf.Sin(p.PulseClock * (p.Critical ? 13.5f : 7.8f)))
                : (warn ? (0.86f + 0.14f * Mathf.Sin(p.PulseClock * 4.8f)) : (0.92f + 0.08f * Mathf.Sin(p.PulseClock * 2.1f)));

            // 1. Feathered obsidian ink-wash halo beneath the timepiece (plus subtle blood-moon bloom in urgent mode).
            AddFeatheredSmear(mb, cx, cy + 5f, 114f, 11f, 206f, 22f, new Color(0.012f, 0.008f, 0.024f, 0.68f));
            if (urgent || warn)
            {
                float bloomA = urgent ? (0.28f * pulse) : (0.14f * pulse);
                AddFeatheredSmear(mb, cx, cy + 1f, 44f, 7f, 138f, 19f, new Color(0.30f, 0.014f, 0.046f, bloomA));
            }
            else
            {
                AddFeatheredSmear(mb, cx, cy, 24f, 5f, 76f, 15f, new Color(0.04f, 0.14f, 0.24f, 0.18f * pulse));
            }

            Color mainCol, coreCol, rimCol, moonBody, moonLimb;
            if (urgent)
            {
                mainCol = WithAlpha(CrimsonAccent, 0.96f * pulse);
                coreCol = WithAlpha(RingPerfectFlare, 0.97f * pulse);
                rimCol = Color.Lerp(CrimsonSoft, CrimsonAccent, p.Critical ? 0.62f : 0.34f);
                moonBody = new Color(0.92f, 0.14f, 0.26f, 0.96f);
                moonLimb = new Color(1.00f, 0.90f, 0.80f, 0.99f);
            }
            else if (warn)
            {
                mainCol = new Color(0.96f, 0.40f, 0.48f, 0.94f * pulse);
                coreCol = new Color(1.00f, 0.95f, 0.86f, 0.96f);
                rimCol = new Color(1.00f, 0.68f, 0.74f, 0.88f);
                moonBody = new Color(0.96f, 0.56f, 0.62f, 0.95f);
                moonLimb = new Color(1.00f, 0.96f, 0.92f, 0.99f);
            }
            else
            {
                mainCol = new Color(0.42f, 0.86f, 1.00f, 0.92f * pulse);
                coreCol = new Color(0.92f, 0.98f, 1.00f, 0.98f);
                rimCol = new Color(0.76f, 0.90f, 0.99f, 0.86f);
                moonBody = new Color(0.56f, 0.88f, 1.00f, 0.94f);
                moonLimb = new Color(0.95f, 0.99f, 1.00f, 0.99f);
            }

            // 2. Symmetric curved lunar horizon wings echoing the bottom Mystic Eye silhouette.
            const float wingStart = 20.5f;
            const float wingSpan = 160f;
            DrawTimerHorizonWing(mb, cx, cy, -1f, wingStart, wingSpan, frac, mainCol, coreCol, rimCol, urgent, p.PulseClock);
            DrawTimerHorizonWing(mb, cx, cy, +1f, wingStart, wingSpan, frac, mainCol, coreCol, rimCol, urgent, p.PulseClock);

            // Crisp Japanese VN flanking brackets kissing the outer ends of the timepiece horizon.
            float brX = wingStart + wingSpan + 11f;
            Color brCol = WithAlpha(rimCol, urgent ? 0.74f : 0.46f);
            mb.AddChevron(new Vector2(cx - brX + 9f, cy - 8f), new Vector2(cx - brX, cy - 8f), new Vector2(cx - brX, cy + 2f), 1.25f, brCol);
            mb.AddChevron(new Vector2(cx + brX - 9f, cy + 8f), new Vector2(cx + brX, cy + 8f), new Vector2(cx + brX, cy - 2f), 1.25f, brCol);

            // Urgent Death-Line slash ticks along the wings during Escape Mode or critical final seconds.
            if (urgent)
            {
                float tickA = (p.Critical ? 0.92f : 0.62f) * (0.70f + 0.30f * Mathf.Sin(p.PulseClock * 16f));
                int count = p.Critical ? 3 : 2;
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int k = 0; k < count; k++)
                    {
                        float u = 0.18f + k * 0.28f;
                        float fx = cx + side * (wingStart + wingSpan * u) + Mathf.Sin(p.PulseClock * (17f + k * 4.3f) + side) * 0.9f;
                        float fy = TimerWingY(cy, u);
                        float h = Mathf.Lerp(5.4f, 3.4f, u);
                        AddDeathNeedle(mb, new Vector2(fx - side * 2.0f, fy - h), new Vector2(fx + side * 2.4f, fy + h), 1.25f, tickA);
                    }
                }
            }

            // 3. Central Tsukihime Blue-Glass / Blood-Eclipse Moon (parametric waxing/waning phase).
            const float moonR = 10.6f;
            var moonC = new Vector2(cx, cy);
            mb.AddDisc(moonC, moonR + 5.8f, WithAlpha(mainCol, (urgent ? 0.26f : 0.17f) * pulse), segments: 24);
            mb.AddRing(moonC, moonR + 3.4f, 0.85f, WithAlpha(rimCol, urgent ? 0.68f : 0.44f), segments: 32);

            // 4 cardinal astrolabe needles around the lunar ring.
            Color tickCol = WithAlpha(rimCol, 0.64f);
            mb.AddLine(moonC + new Vector2(0f, -(moonR + 3.4f)), moonC + new Vector2(0f, -(moonR + 7.2f)), 1.0f, tickCol);
            mb.AddLine(moonC + new Vector2(0f, moonR + 3.4f), moonC + new Vector2(0f, moonR + 5.2f), 0.9f, WithAlpha(rimCol, 0.44f));
            mb.AddLine(moonC + new Vector2(-(moonR + 3.4f), 0f), moonC + new Vector2(-(moonR + 7.0f), 0f), 1.0f, tickCol);
            mb.AddLine(moonC + new Vector2(moonR + 3.4f, 0f), moonC + new Vector2(moonR + 7.0f, 0f), 1.0f, tickCol);

            // Obsidian eclipsed body + exact clipped spherical lunar phase crescent.
            mb.AddDisc(moonC, moonR, new Color(0.020f, 0.014f, 0.036f, 0.96f), segments: 32);
            if (frac > 0.008f)
            {
                const int MoonStrips = 18;
                // Maintain a faint sliver down to near-zero so the crescent reads gracefully to the last second.
                float visPhase = Mathf.Lerp(0.055f, 1.0f, frac);
                float kTerm = 1f - 2f * visPhase;
                Color cTerm = Color.Lerp(moonBody, new Color(0.06f, 0.05f, 0.12f, 0.90f), 0.22f);
                for (int i = 0; i < MoonStrips; i++)
                {
                    float v0 = -1f + 2f * (i / (float)MoonStrips);
                    float v1 = -1f + 2f * ((i + 1) / (float)MoonStrips);
                    float y0 = cy + v0 * moonR;
                    float y1 = cy + v1 * moonR;
                    float rx0 = moonR * Mathf.Sqrt(Mathf.Max(0f, 1f - v0 * v0));
                    float rx1 = moonR * Mathf.Sqrt(Mathf.Max(0f, 1f - v1 * v1));
                    mb.AddQuad(
                        new Vector2(cx + rx0 * kTerm, y0),
                        new Vector2(cx + rx0, y0),
                        new Vector2(cx + rx1, y1),
                        new Vector2(cx + rx1 * kTerm, y1),
                        cTerm, moonLimb, moonLimb, cTerm);
                }
            }

            // Crisp luminous lunar rim + top crown Death Point.
            mb.AddRing(moonC, moonR, urgent ? 1.55f : 1.25f, WithAlpha(rimCol, 0.94f), segments: 32);
            if (urgent)
            {
                mb.AddRing(moonC, moonR + 1.2f, 2.6f, WithAlpha(CrimsonAccent, 0.30f * pulse), segments: 28);
                mb.AddDiamond(moonC + new Vector2(0f, -(moonR + 3.4f)), 2.4f * pulse, WithAlpha(CrimsonAccent, 0.96f));
                mb.AddDisc(moonC + new Vector2(0f, -(moonR + 3.4f)), 1.0f, WithAlpha(RingPerfectFlare, 0.96f), segments: 10);
            }
            else
            {
                mb.AddDiamond(moonC + new Vector2(0f, -(moonR + 3.4f)), 1.85f, WithAlpha(coreCol, 0.88f));
            }
        }

        static float TimerWingY(float cy, float u) =>
            cy + 0.6f - Mathf.Sin(u * Mathf.PI * 0.84f) * 2.4f + u * u * 1.5f;

        static float TimerWingHalfH(float u) =>
            Mathf.Lerp(2.75f, 0.24f, Mathf.Pow(Mathf.Clamp01(u), 0.78f));

        static void DrawTimerHorizonWing(
            HudMeshBuilder mb, float cx, float cy, float dir,
            float startOff, float span, float fillFrac,
            Color fillCol, Color coreCol, Color rimCol, bool urgent, float pulseClock)
        {
            for (int i = 0; i <= WingSegments; i++)
            {
                float u = i / (float)WingSegments;
                float x = cx + dir * (startOff + span * u);
                float y = TimerWingY(cy, u);
                float h = TimerWingHalfH(u);
                WingCenterPts[i] = new Vector2(x, y);
                WingTopPts[i] = new Vector2(x, y - h);
                WingBotPts[i] = new Vector2(x, y + h);
            }

            var trackIn = new Color(0.025f, 0.018f, 0.046f, 0.82f);
            var trackOut = new Color(0.025f, 0.018f, 0.046f, 0.28f);
            for (int i = 0; i < WingSegments; i++)
            {
                Color c0 = Color.Lerp(trackIn, trackOut, i / (float)WingSegments);
                Color c1 = Color.Lerp(trackIn, trackOut, (i + 1) / (float)WingSegments);
                mb.AddQuad(WingTopPts[i], WingTopPts[i + 1], WingBotPts[i + 1], WingBotPts[i], c0, c1, c1, c0);
            }
            mb.AddPolyline(WingTopPts, 0, WingSegments + 1, 0.80f, WithAlpha(rimCol, 0.30f));
            mb.AddPolyline(WingBotPts, 0, WingSegments + 1, 0.75f, WithAlpha(rimCol, 0.22f));

            // Quarter graduation ticks (25% / 50% / 75%) along the wing.
            Color notchCol = WithAlpha(rimCol, urgent ? 0.42f : 0.28f);
            for (int q = 1; q <= 3; q++)
            {
                float uq = q * 0.25f;
                float nx = cx + dir * (startOff + span * uq);
                float ny = TimerWingY(cy, uq);
                float nh = q == 2 ? 4.4f : 3.0f;
                mb.AddLine(new Vector2(nx, ny - nh), new Vector2(nx, ny + nh), 0.85f, notchCol);
            }

            // Outer trailing filament needle + crystalline tip node.
            var tipPt = WingCenterPts[WingSegments];
            float tipPulse = 0.68f + 0.32f * Mathf.Sin(pulseClock * (urgent ? 8.5f : 3.4f) + dir);
            AddTintedNeedle(mb, tipPt, tipPt + new Vector2(dir * 12f, -2.0f), 0.85f, 0.56f * tipPulse, rimCol, coreCol);
            mb.AddDiamond(tipPt, 1.55f, WithAlpha(rimCol, 0.58f * tipPulse));

            float f = Mathf.Clamp01(fillFrac);
            if (f <= 0.008f) return;

            float exactSeg = f * WingSegments;
            int fullSegs = Mathf.FloorToInt(exactSeg);
            float rem = exactSeg - fullSegs;
            for (int i = 0; i < WingSegments; i++)
            {
                if (i > fullSegs || (i == fullSegs && rem <= 0.01f)) break;
                float u0 = i / (float)WingSegments;
                float u1 = i == fullSegs ? f : ((i + 1) / (float)WingSegments);
                bool isTip = i == fullSegs || (i == WingSegments - 1 && rem <= 0.01f);
                var p0 = new Vector2(cx + dir * (startOff + span * u0), TimerWingY(cy, u0));
                var p1 = new Vector2(cx + dir * (startOff + span * u1), TimerWingY(cy, u1));
                float h0 = TimerWingHalfH(u0);
                float h1 = isTip ? (TimerWingHalfH(u1) * 0.28f) : TimerWingHalfH(u1);

                EmitHorizontalBand(mb, p0, p1, h0 * 1.75f, h1 * 1.75f, WithAlpha(fillCol, fillCol.a * 0.26f), WithAlpha(fillCol, isTip ? 0f : fillCol.a * 0.22f));
                EmitHorizontalBand(mb, p0, p1, h0 * 0.78f, h1 * 0.78f, fillCol, WithAlpha(fillCol, isTip ? fillCol.a * 0.68f : fillCol.a));
                EmitHorizontalBand(mb, p0, p1, Mathf.Max(0.42f, h0 * 0.24f), isTip ? 0.24f : Mathf.Max(0.38f, h1 * 0.24f), coreCol, WithAlpha(coreCol, isTip ? 0.36f : coreCol.a));
            }

            var fillTip = new Vector2(cx + dir * (startOff + span * f), TimerWingY(cy, f));
            mb.AddDisc(fillTip, 3.8f, WithAlpha(fillCol, 0.30f), segments: 12);
            mb.AddDiamond(fillTip, 2.2f, WithAlpha(coreCol, 0.96f));
        }

        /// <summary>
        /// Top-right Tsukihime Nanaya Blood-Impulse Vessel: obsidian ink-wash backdrop, asymmetric VN brackets,
        /// inverted blood-crescent pierced by Shiki's folding knife (Nanatsu-Yoru) with radiating Death-Line cracks,
        /// tapered crimson needle gauge with igniting Tier 1 (80) / Tier 2 (90) Death-Point diamonds, and gain gleam.
        /// </summary>
        internal static void DrawVoidNanayaVessel(HudMeshBuilder mb, in VoidNanayaParams p)
        {
            if (p.Width < 80f || p.Height < 40f || p.MaxStacks <= 0) return;

            float w = p.Width;
            float h = p.Height;
            float ox = p.TremorX;
            float oy = p.TremorY;
            float frac = Mathf.Clamp01(p.Stacks / (float)p.MaxStacks);
            bool hitT1 = p.Tier1 > 0 && p.Stacks >= p.Tier1;
            bool hitT2 = p.Tier2 > 0 && p.Stacks >= p.Tier2;
            bool highAwake = p.Stacks >= 60;
            float flash = Mathf.Clamp01(p.GainFlash01);
            float pulse = hitT2
                ? (0.78f + 0.22f * Mathf.Sin(p.PulseClock * 9.6f))
                : (hitT1 ? (0.86f + 0.14f * Mathf.Sin(p.PulseClock * 5.2f)) : (0.93f + 0.07f * Mathf.Sin(p.PulseClock * 2.4f)));

            // 1. Asymmetric obsidian ink-wash smear + arterial crimson impulse aura contained cleanly inside the VN frame.
            AddFeatheredSmear(mb, w * 0.50f + ox, h * 0.50f + oy, w * 0.36f, h * 0.28f, w * 0.49f, h * 0.48f,
                new Color(0.012f, 0.005f, 0.018f, 0.80f));
            float auraA = Mathf.Clamp01((0.14f + 0.22f * frac + 0.32f * flash) * pulse);
            AddFeatheredSmear(mb, 54f + ox, 32f + oy, 20f, 10f, 50f, 28f,
                new Color(0.36f, 0.012f, 0.048f, auraA));
            if (hitT1 || flash > 0.05f)
            {
                AddFeatheredSmear(mb, w * 0.58f + ox, 54f + oy, 52f, 5f, w * 0.38f, 18f,
                    new Color(0.42f, 0.018f, 0.058f, (hitT2 ? 0.24f : 0.14f) * pulse + flash * 0.22f));
            }

            // 2. Asymmetric Japanese VN framing brackets (「 top-left, 」 bottom-right) + delicate upper vein accent.
            Color bracketCol = Color.Lerp(
                highAwake ? WithAlpha(CrimsonSoft, 0.62f) : new Color(0.76f, 0.58f, 0.64f, 0.48f),
                WithAlpha(CrimsonAccent, 0.94f),
                Mathf.Clamp01((hitT1 ? 0.62f : 0f) + (hitT2 ? 0.32f : 0f) + flash * 0.80f));
            mb.AddChevron(new Vector2(6f + ox, 19f + oy), new Vector2(6f + ox, 6f + oy), new Vector2(23f + ox, 6f + oy), 1.45f, bracketCol);
            mb.AddChevron(new Vector2(w - 6f + ox, h - 19f + oy), new Vector2(w - 6f + ox, h - 6f + oy), new Vector2(w - 23f + ox, h - 6f + oy), 1.45f, bracketCol);
            // Subtle opposite-corner hair ticks to balance silhouette without boxing it.
            Color subtleTick = WithAlpha(bracketCol, bracketCol.a * 0.42f);
            mb.AddLine(new Vector2(w - 14f + ox, 6f + oy), new Vector2(w - 6f + ox, 6f + oy), 1.0f, subtleTick);
            mb.AddLine(new Vector2(6f + ox, h - 6f + oy), new Vector2(14f + ox, h - 6f + oy), 1.0f, subtleTick);

            // 3. Left Focal Emblem: Inverted Crimson Crescent pierced by Nanaya's folding knife (Nanatsu-Yoru).
            var crestC = new Vector2(32f + ox, 29f + oy);
            mb.AddDisc(crestC, 15.8f, new Color(0.022f, 0.009f, 0.020f, 0.86f), segments: 24);
            mb.AddRing(crestC, 16.2f, 1.00f, WithAlpha(hitT1 || flash > 0.1f ? CrimsonAccent : CrimsonSoft, 0.48f + 0.34f * frac + 0.22f * flash), segments: 28);

            // Tapered inverted blood-crimson crescent cradle along lower-left arc (112..252 deg).
            Color cresCol = Color.Lerp(new Color(0.86f, 0.20f, 0.32f, 0.88f), CrimsonAccent, Mathf.Clamp01(frac + flash));
            mb.AddArc(crestC, 11.6f, 2.5f, 118f, 128f, WithAlpha(cresCol, 0.34f * pulse), segments: 20);
            mb.AddArc(crestC, 11.6f, 1.50f, 126f, 112f, WithAlpha(cresCol, 0.92f * pulse), segments: 18);
            mb.AddArc(crestC, 11.4f, 0.65f, 144f, 76f, WithAlpha(RingPerfectFlare, 0.78f * pulse), segments: 14);

            // Organic crimson Death-Line cracks fracturing outward from the crest (angled cleanly away from the title text).
            float crackA = Mathf.Clamp01((highAwake ? 0.50f : 0.22f) + (hitT1 ? 0.26f : 0f) + (hitT2 ? 0.22f : 0f) + flash * 0.45f) * pulse;
            EmitBranchCrack(mb, crestC + new Vector2(9f, 9f), new Vector2(18f, 10f), 0.92f, crackA, CrimsonAccent, RingPerfectFlare, 701);
            if (highAwake || flash > 0.15f)
                EmitBranchCrack(mb, crestC + new Vector2(-11f, -6f), new Vector2(-12f, -10f), 0.88f, crackA * 0.92f, CrimsonAccent, RingPerfectFlare, 733);
            if (hitT1 || flash > 0.25f)
                EmitBranchCrack(mb, crestC + new Vector2(9f, -10f), new Vector2(11f, -11f), 0.96f, crackA, CrimsonAccent, RingPerfectFlare, 769);
            if (hitT2 || flash > 0.40f)
                EmitBranchCrack(mb, crestC + new Vector2(-7f, 12f), new Vector2(-13f, 13f), 0.96f, crackA, CrimsonAccent, RingPerfectFlare, 809);

            // Diagonal folding knife (Nanatsu-Yoru) slashing bottom-left -> top-right through the crescent.
            var hiltTail = crestC + new Vector2(-10.6f, 10.6f);
            var bolster = crestC + new Vector2(-2.4f, 2.4f);
            var bladeTip = crestC + new Vector2(12.6f, -12.6f);
            var bladeDir = (bladeTip - hiltTail).normalized;
            var bladePerp = new Vector2(-bladeDir.y, bladeDir.x);

            // Dark wrapped hilt + crimson pin.
            mb.AddQuad(
                hiltTail + bladePerp * 1.80f,
                bolster + bladePerp * 2.20f,
                bolster - bladePerp * 1.80f,
                hiltTail - bladePerp * 1.45f,
                new Color(0.11f, 0.05f, 0.08f, 0.96f),
                new Color(0.24f, 0.08f, 0.12f, 0.96f),
                new Color(0.08f, 0.03f, 0.05f, 0.96f),
                new Color(0.05f, 0.02f, 0.04f, 0.96f));
            // Gleaming bone-silver blade spine + blood-crimson bevel edge tapering to needle tip.
            var bladeSpineMid = Vector2.Lerp(bolster, bladeTip, 0.68f) + bladePerp * 2.85f;
            var bladeEdgeMid = Vector2.Lerp(bolster, bladeTip, 0.56f) - bladePerp * 1.60f;
            Color bladeBright = Color.Lerp(new Color(0.96f, 0.92f, 0.94f, 0.99f), RingPerfectFlare, flash * 0.7f);
            Color bladeSteel = new Color(0.72f, 0.66f, 0.72f, 0.96f);
            mb.AddTriangle(bolster, bladeSpineMid, bladeTip, bladeSteel, bladeBright, Color.white);
            mb.AddTriangle(bolster, bladeTip, bladeEdgeMid, new Color(0.86f, 0.15f, 0.28f, 0.94f), Color.white, CrimsonAccent);
            AddTintedNeedle(mb, bolster, bladeTip + bladeDir * 2.8f, 1.45f + flash * 0.9f, 0.90f, CrimsonAccent, Color.white);

            // Concentric glowing Death-Point right where the blade pierces the crescent.
            var dp = crestC + new Vector2(1.5f, -1.5f);
            float dpScale = (0.88f + 0.12f * Mathf.Sin(p.PulseClock * (hitT2 ? 14f : 7.5f))) * (1f + flash * 0.30f);
            mb.AddRing(dp, 4.7f * dpScale, 0.95f, WithAlpha(CrimsonAccent, 0.66f + 0.32f * flash), segments: 16);
            mb.AddDiamond(dp, 2.4f * dpScale, WithAlpha(CrimsonAccent, 0.96f));
            mb.AddDisc(dp, 1.10f, WithAlpha(RingPerfectFlare, 0.98f), segments: 10);

            // 4. Tapered Crimson Death-Line Gauge Bar across the lower body (x = 18 .. w - 18, y = 55).
            float x0 = 18f + ox;
            float x1 = w - 18f + ox;
            float barW = Mathf.Max(20f, x1 - x0);
            float barY = 55f + oy;

            // Tapered obsidian groove track with hairline borders.
            var trMid = new Color(0.030f, 0.012f, 0.026f, 0.88f);
            var trTip = new Color(0.030f, 0.012f, 0.026f, 0.20f);
            var trackTL = new Vector2(x0 + 5f, barY - 2.6f);
            var trackTR = new Vector2(x1 - 5f, barY - 2.6f);
            var trackBR = new Vector2(x1 - 5f, barY + 2.6f);
            var trackBL = new Vector2(x0 + 5f, barY + 2.6f);
            mb.AddQuad(trackTL, trackTR, trackBR, trackBL, trMid, trMid, trMid, trMid);
            mb.AddTriangle(new Vector2(x0, barY), trackTL, trackBL, trTip, trMid, trMid);
            mb.AddTriangle(new Vector2(x1, barY), trackBR, trackTR, trTip, trMid, trMid);
            Color trEdge = WithAlpha(CrimsonSoft, 0.28f + 0.22f * flash);
            mb.AddLine(new Vector2(x0, barY), trackTL, 0.80f, trEdge);
            mb.AddLine(trackTL, trackTR, 0.80f, trEdge);
            mb.AddLine(trackTR, new Vector2(x1, barY), 0.80f, trEdge);
            mb.AddLine(new Vector2(x0, barY), trackBL, 0.75f, WithAlpha(trEdge, trEdge.a * 0.8f));
            mb.AddLine(trackBL, trackBR, 0.75f, WithAlpha(trEdge, trEdge.a * 0.8f));
            mb.AddLine(trackBR, new Vector2(x1, barY), 0.75f, WithAlpha(trEdge, trEdge.a * 0.8f));

            // Subtle reference notches at 50% (Schizo floor) and 60% (Squash wake).
            Color minorTick = new Color(0.76f, 0.44f, 0.52f, 0.28f);
            float x50 = x0 + barW * 0.50f;
            float x60 = x0 + barW * 0.60f;
            mb.AddLine(new Vector2(x50, barY - 4.2f), new Vector2(x50, barY + 4.2f), 0.80f, minorTick);
            mb.AddLine(new Vector2(x60, barY - 3.6f), new Vector2(x60, barY + 3.6f), 0.75f, minorTick);

            // Layered Blood-Crimson Death-Line fill needle (4-segment smooth taper without diagonal quad shading seam).
            if (frac > 0.004f)
            {
                float xFill = x0 + barW * frac;
                Color fillLeft = new Color(0.58f, 0.05f, 0.16f, 0.95f);
                Color fillRight = Color.Lerp(CrimsonAccent, new Color(1.00f, 0.34f, 0.42f, 1f), Mathf.Clamp01(flash * 0.7f + (hitT2 ? 0.30f : 0f)));
                Color haloCol = WithAlpha(CrimsonAccent, (0.28f + 0.18f * frac + 0.26f * flash) * pulse);
                Color coreLine = WithAlpha(RingPerfectFlare, (0.88f + 0.12f * flash) * pulse);
                const int BarSegs = 4;
                for (int s = 0; s < BarSegs; s++)
                {
                    float t0 = s / (float)BarSegs;
                    float t1 = (s + 1) / (float)BarSegs;
                    var p0 = new Vector2(Mathf.Lerp(x0, xFill, t0), barY);
                    var p1 = new Vector2(Mathf.Lerp(x0, xFill, t1), barY);
                    float hHalo0 = Mathf.Lerp(1.6f, 4.4f, t0);
                    float hHalo1 = Mathf.Lerp(1.6f, 4.4f, t1);
                    float hBody0 = Mathf.Lerp(0.95f, 2.25f, t0);
                    float hBody1 = Mathf.Lerp(0.95f, 2.25f, t1);
                    float hCore0 = Mathf.Lerp(0.36f, 0.72f, t0);
                    float hCore1 = Mathf.Lerp(0.36f, 0.72f, t1);
                    EmitHorizontalBand(mb, p0, p1, hHalo0, hHalo1, WithAlpha(haloCol, haloCol.a * (0.18f + 0.82f * t0)), WithAlpha(haloCol, haloCol.a * (0.18f + 0.82f * t1)));
                    EmitHorizontalBand(mb, p0, p1, hBody0, hBody1, Color.Lerp(fillLeft, WithAlpha(fillRight, 0.98f * pulse), t0), Color.Lerp(fillLeft, WithAlpha(fillRight, 0.98f * pulse), t1));
                    EmitHorizontalBand(mb, p0, p1, hCore0, hCore1, WithAlpha(coreLine, coreLine.a * (0.42f + 0.58f * t0)), WithAlpha(coreLine, coreLine.a * (0.42f + 0.58f * t1)));
                }

                var tipPos = new Vector2(xFill, barY);
                mb.AddDisc(tipPos, 5.2f + flash * 3.0f, WithAlpha(CrimsonAccent, 0.34f * pulse + flash * 0.30f), segments: 12);
                mb.AddDiamond(tipPos, 2.7f + flash * 0.9f, WithAlpha(RingPerfectFlare, 0.98f));
            }

            // Crystalline Death-Point Milestone Diamonds at Tier 1 (80) and Tier 2 (90).
            if (p.Tier1 > 0 && p.Tier1 < p.MaxStacks)
                DrawNanayaTierDiamond(mb, x0 + barW * (p.Tier1 / (float)p.MaxStacks), barY, reached: hitT1, isPeakTier: false, pulse, flash);
            if (p.Tier2 > 0 && p.Tier2 < p.MaxStacks)
                DrawNanayaTierDiamond(mb, x0 + barW * (p.Tier2 / (float)p.MaxStacks), barY, reached: hitT2, isPeakTier: true, pulse, flash);

            // 5. Blinding razor crimson-white blade gleam sweeping diagonally across the vessel on stack gain.
            if (p.SlashSweep01 > 0.001f && p.SlashSweep01 < 1f)
            {
                float u = p.SlashSweep01;
                float sweep = Mathf.Clamp01(u / 0.42f);
                float slashA = (1f - u) * (1f - u);
                var sStart = new Vector2(8f + ox, h - 12f + oy);
                var sEnd = new Vector2(w - 8f + ox, 10f + oy);
                AddTintedNeedle(
                    mb,
                    Vector2.Lerp(sStart, sEnd, Mathf.Max(0f, u - 0.18f) * 0.52f),
                    Vector2.Lerp(sStart, sEnd, sweep),
                    Mathf.Lerp(2.4f, 0.55f, u),
                    slashA,
                    CrimsonAccent,
                    Color.white);
            }
        }

        static void DrawNanayaTierDiamond(HudMeshBuilder mb, float x, float y, bool reached, bool isPeakTier, float pulse, float flash)
        {
            var c = new Vector2(x, y);
            mb.AddLine(new Vector2(x, y - 6.8f), new Vector2(x, y + 6.8f), 0.85f,
                reached ? WithAlpha(isPeakTier ? GoldCrest : CrimsonAccent, 0.72f * pulse) : new Color(0.74f, 0.44f, 0.52f, 0.34f));
            if (reached)
            {
                Color accent = isPeakTier ? Color.Lerp(CrimsonAccent, GoldCrest, 0.55f) : CrimsonAccent;
                mb.AddDisc(c, (isPeakTier ? 7.8f : 6.4f) * pulse, WithAlpha(accent, (0.28f + 0.18f * flash) * pulse), segments: 14);
                mb.AddDiamond(c, isPeakTier ? 4.4f : 3.9f, WithAlpha(accent, 0.96f));
                EmitDiamondOutline(mb, c, isPeakTier ? 4.4f : 3.9f, 0.95f, WithAlpha(RingPerfectFlare, 0.92f));
                mb.AddDisc(c, 1.35f, WithAlpha(Color.white, 0.98f), segments: 10);
            }
            else
            {
                mb.AddDiamond(c, 3.4f, new Color(0.05f, 0.02f, 0.04f, 0.92f));
                EmitDiamondOutline(mb, c, 3.4f, 0.95f, new Color(0.84f, 0.52f, 0.60f, 0.58f));
            }
        }

        internal static void DrawRazorGauge(HudMeshBuilder mb, float width, float height, float frac01, Color mainCol, float pulseStrength, float pulseClock)
        {
            if (width < 12f || height < 4f) return;
            float cx = width * 0.5f;
            float cy = height * 0.5f;
            float halfW = width * 0.46f;

            var trMid = new Color(0.03f, 0.018f, 0.036f, 0.82f);
            var trTip = new Color(0.03f, 0.018f, 0.036f, 0f);
            mb.AddQuad(new Vector2(cx - halfW, cy), new Vector2(cx, cy - 3.2f), new Vector2(cx + halfW, cy), new Vector2(cx, cy + 3.2f), trTip, trMid, trTip, trMid);
            mb.AddLine(new Vector2(cx - halfW, cy), new Vector2(cx + halfW, cy), 0.8f, WithAlpha(mainCol, 0.24f));

            float f = Mathf.Clamp01(frac01);
            if (f > 0.005f)
            {
                float fillHalf = Mathf.Max(6f, halfW * f);
                float breathe = 1f - pulseStrength * 0.14f * (0.5f - 0.5f * Mathf.Sin(pulseClock * 10f));
                AddTintedNeedle(mb, new Vector2(cx - fillHalf, cy), new Vector2(cx + fillHalf, cy), 2.8f, 0.96f * breathe, mainCol, RingPerfectFlare);
                mb.AddDiamond(new Vector2(cx - fillHalf, cy), 1.8f, WithAlpha(RingPerfectFlare, 0.86f));
                mb.AddDiamond(new Vector2(cx + fillHalf, cy), 1.8f, WithAlpha(RingPerfectFlare, 0.86f));
            }

            float nodePulse = 0.86f + 0.14f * Mathf.Sin(pulseClock * 9f);
            mb.AddDiamond(new Vector2(cx, cy), 3.6f * nodePulse, WithAlpha(mainCol, 0.94f));
            mb.AddDisc(new Vector2(cx, cy), 1.4f, WithAlpha(RingPerfectFlare, 0.96f), segments: 10);
        }

        internal static void AddFeatheredSmear(
            HudMeshBuilder mb, float cx, float cy,
            float innerHalfW, float innerHalfH, float outerHalfW, float outerHalfH,
            Color coreColor)
        {
            if (coreColor.a <= 0.002f || outerHalfW <= innerHalfW || outerHalfH <= innerHalfH) return;
            var z = WithAlpha(coreColor, 0f);
            float ox0 = cx - outerHalfW, ox1 = cx + outerHalfW, oy0 = cy - outerHalfH, oy1 = cy + outerHalfH;
            float ix0 = cx - innerHalfW, ix1 = cx + innerHalfW, iy0 = cy - innerHalfH, iy1 = cy + innerHalfH;
            var iTL = new Vector2(ix0, iy0);
            var iTR = new Vector2(ix1, iy0);
            var iBR = new Vector2(ix1, iy1);
            var iBL = new Vector2(ix0, iy1);
            var tL = new Vector2(ix0, oy0);
            var tR = new Vector2(ix1, oy0);
            var bL = new Vector2(ix0, oy1);
            var bR = new Vector2(ix1, oy1);
            var lT = new Vector2(ox0, iy0);
            var lB = new Vector2(ox0, iy1);
            var rT = new Vector2(ox1, iy0);
            var rB = new Vector2(ox1, iy1);

            mb.AddQuad(iTL, iTR, iBR, iBL, coreColor, coreColor, coreColor, coreColor);
            mb.AddQuad(tL, tR, iTR, iTL, z, z, coreColor, coreColor);
            mb.AddQuad(iBL, iBR, bR, bL, coreColor, coreColor, z, z);
            mb.AddQuad(lT, iTL, iBL, lB, z, coreColor, coreColor, z);
            mb.AddQuad(iTR, rT, rB, iBR, coreColor, z, z, coreColor);
            mb.AddQuad(iTL, lT, new Vector2(ox0, oy0), tL, coreColor, z, z, z);
            mb.AddQuad(iTR, tR, new Vector2(ox1, oy0), rT, coreColor, z, z, z);
            mb.AddQuad(iBR, rB, new Vector2(ox1, oy1), bR, coreColor, z, z, z);
            mb.AddQuad(iBL, bL, new Vector2(ox0, oy1), lB, coreColor, z, z, z);
        }

        internal static void AddFeatheredFrame(HudMeshBuilder mb, float w, float h, float depth, Color edgeColor)
        {
            if (depth <= 1f || edgeColor.a <= 0.002f) return;
            float d = Mathf.Min(depth, Mathf.Min(w, h) * 0.45f);
            float dMid = d * 0.40f;
            var midColor = WithAlpha(edgeColor, edgeColor.a * 0.34f);
            EmitFrameBand(mb, 0f, 0f, w, h, dMid, dMid, w - dMid, h - dMid, edgeColor, midColor);
            EmitFrameBand(mb, dMid, dMid, w - dMid, h - dMid, d, d, w - d, h - d, midColor, WithAlpha(edgeColor, 0f));
        }

        static void EmitFrameBand(
            HudMeshBuilder mb, float ox0, float oy0, float ox1, float oy1,
            float ix0, float iy0, float ix1, float iy1, Color outerCol, Color innerCol)
        {
            var oTL = new Vector2(ox0, oy0);
            var oTR = new Vector2(ox1, oy0);
            var oBR = new Vector2(ox1, oy1);
            var oBL = new Vector2(ox0, oy1);
            var iTL = new Vector2(ix0, iy0);
            var iTR = new Vector2(ix1, iy0);
            var iBR = new Vector2(ix1, iy1);
            var iBL = new Vector2(ix0, iy1);
            mb.AddQuad(oTL, oTR, iTR, iTL, outerCol, outerCol, innerCol, innerCol);
            mb.AddQuad(oTR, oBR, iBR, iTR, outerCol, outerCol, innerCol, innerCol);
            mb.AddQuad(oBR, oBL, iBL, iBR, outerCol, outerCol, innerCol, innerCol);
            mb.AddQuad(oBL, oTL, iTL, iBL, outerCol, outerCol, innerCol, innerCol);
        }

        internal static void AddDeathNeedle(HudMeshBuilder mb, Vector2 a, Vector2 b, float peakWidth, float alpha) =>
            AddTintedNeedle(mb, a, b, peakWidth, alpha, CrimsonAccent, RingPerfectFlare);

        internal static void AddTintedNeedle(HudMeshBuilder mb, Vector2 a, Vector2 b, float peakWidth, float alpha, Color mainCol, Color coreCol)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 3f || alpha <= 0.004f) return;
            var perp = new Vector2(-d.y, d.x) / len;
            var mid = (a + b) * 0.5f;
            EmitDiamondNeedleLayer(mb, a, b, mid, perp, peakWidth * 2.1f, WithAlpha(mainCol, alpha * 0.34f), WithAlpha(mainCol, 0f));
            EmitDiamondNeedleLayer(mb, a, b, mid, perp, peakWidth * 0.65f, WithAlpha(mainCol, alpha * 0.92f), WithAlpha(mainCol, 0f));
            EmitDiamondNeedleLayer(mb, a, b, mid, perp, Mathf.Max(0.42f, peakWidth * 0.22f), WithAlpha(coreCol, alpha * 0.92f), WithAlpha(coreCol, 0f));
        }

        static void EmitDiamondNeedleLayer(HudMeshBuilder mb, Vector2 a, Vector2 b, Vector2 mid, Vector2 perp, float w, Color midCol, Color tipCol) =>
            mb.AddQuad(a, mid + perp * w, b, mid - perp * w, tipCol, midCol, tipCol, midCol);

        static void AddVeinSegment(
            HudMeshBuilder mb, Vector2 a, Vector2 b, float width, float alpha,
            Color mainCol, Color coreCol, bool taperStart, bool taperEnd)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 1.5f || alpha <= 0.004f) return;
            var perp = new Vector2(-d.y, d.x) / len;
            float sMul = taperStart ? 0.08f : 1f;
            float eMul = taperEnd ? 0.08f : 1f;
            float aS = taperStart ? 0f : 1f;
            float aE = taperEnd ? 0f : 1f;

            EmitRibbon(mb, a, b, perp, width * 1.95f * sMul, width * 1.95f * eMul, WithAlpha(mainCol, alpha * 0.28f * aS), WithAlpha(mainCol, alpha * 0.28f * aE));
            EmitRibbon(mb, a, b, perp, width * 0.56f * sMul, width * 0.56f * eMul, WithAlpha(mainCol, alpha * 0.94f * aS), WithAlpha(mainCol, alpha * 0.94f * aE));
            float coreW = Mathf.Max(0.32f, width * 0.22f);
            EmitRibbon(mb, a, b, perp, coreW * sMul, coreW * eMul, WithAlpha(coreCol, alpha * 0.90f * aS), WithAlpha(coreCol, alpha * 0.90f * aE));
        }

        static void EmitRibbon(HudMeshBuilder mb, Vector2 a, Vector2 b, Vector2 perp, float wA, float wB, Color colA, Color colB) =>
            mb.AddQuad(a + perp * wA, b + perp * wB, b - perp * wB, a - perp * wA, colA, colB, colB, colA);
    }
}
