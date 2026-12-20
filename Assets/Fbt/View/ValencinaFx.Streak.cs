using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Golden strikes in a row make her effects richer, not brighter: each step adds a shape in scarlet and wine, never gold or light.
    /// x3 an echo of the blade, x6 wide arcs and a star of cuts on the floor, x10 a whirl around the target, a furrow and stones.
    /// </summary>
    sealed partial class ValencinaFx
    {
        const float WhirlLength = 5.2f;

        static SkillFxLayer.Ramp EchoRamp => new SkillFxLayer.Ramp(Hdr(0xF0504A, 1.5f), Hdr(0xE03430, 1.4f), Hdr(0xC82420, 1.2f), Hdr(0x8E1E1A, 0.9f), Wine);

        static readonly AnimationCurve EchoAge = Line(0f, 0.20f, 0.20f, 0.45f, 0.55f, 1f), EchoErode = Line(0f, 0.04f, 0.26f, 0.14f, 0.55f, 1f), EchoAlpha = Line(0f, 0f, 0.05f, 0.85f, 1f, 0.85f),
            SplitErode = Line(0f, 0.14f, 0.18f, 0.34f, 0.50f, 1f), WhirlErode = Line(0f, 0f, 0.25f, 0.10f, 0.60f, 1f);

        static Mesh whirlMesh, splitMesh;

        /// <summary>Golden strikes in a row, the current one included. Set before the strike and before its hit.</summary>
        public int Streak;

        /// <summary>0 none, 1 from x3, 2 from x6, 3 from x10. Only a golden strike shows it.</summary>
        int Tier(ValencinaStrike strike) => strike != ValencinaStrike.Golden ? 0 : Streak >= 10 ? 3 : Streak >= 6 ? 2 : Streak >= 3 ? 1 : 0;

        void StreakSwing(Trail t, float tilt, float longest, float hold)
        {
            int tier = Tier(castStrike);
            if (tier == 0) return;
            var sweep = t.Sweep;
            // The same cut a moment later and wider, already scarlet: it leaves the golden one instead of covering it.
            for (int i = 0; i < (tier == 3 ? 2 : 1); i++)
            {
                var echo = layer.Ribbon(t.Band, SkillFxLayer.Anchor.Hero, 0.55f);
                Follow(echo, sweep, tilt);
                if (!echo.Posed) echo.Age -= 0.04f + i * 0.05f;
                echo.TrailLength = Mathf.Min(sweep.length, longest) * 0.9f;
                echo.GrowTo = 0.46f + i * 0.26f;
                echo.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_09_hw");
                echo.ShapeRect = new Vector4(0.05f, 0.93f, 0.10f, 0.90f);
                echo.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
                echo.NoiseScale = new Vector4(0.45f, 1.1f, 0f, 0f);
                echo.ChevTex = SkillFxLayer.Texture(Folder + "FX_T_Noise_Sheephorn_Pattern2_NonOutter");
                echo.Chev = new Vector4(1.45f, 0.5f, 1.3f, 0.7f);
                echo.Colors = EchoRamp;
                echo.AgeCurve = EchoAge;
                echo.ErodeCurve = EchoErode;
                echo.AlphaCurve = EchoAlpha;
                echo.Intensity = 1f - i * 0.2f;
                echo.Cover = 0.9f;
                echo.Hold = hold;
            }
            if (tier >= 2)
            {
                var arcs = layer.Ribbon(t.Crescents, SkillFxLayer.Anchor.Hero, 0.60f);
                Follow(arcs, sweep, tilt);
                arcs.TrailLength = Mathf.Min(sweep.length, longest) * 0.8f;
                arcs.GrowTo = 0.62f;
                arcs.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
                arcs.ShapeRect = new Vector4(0.03f, 0.90f, 0.12f, 0.91f);
                arcs.Noise = SkillFxLayer.Texture(Folder + "fx_t_noise_08");
                arcs.NoiseScale = new Vector4(0.25f, 0.5f, 0f, 0f);
                arcs.Colors = EchoRamp;
                arcs.AgeCurve = EchoAge;
                arcs.ErodeCurve = WhirlErode;
                arcs.Cover = 0.85f;
                arcs.Hold = hold;
            }
            float span = sweep.end - sweep.start;
            for (int i = 0; i < tier * 9; i++)
            {
                float f = UnityEngine.Random.Range(0.2f, 1f), at = f * sweep.length;
                var tip = sweep.TipAt(at);
                var along = heroRotation * (sweep.TipAt(at + 0.15f) - sweep.TipAt(at - 0.15f)).normalized;
                var outward = heroRotation * (tip - sweep.centre).normalized;
                Flake(heroPosition + heroRotation * tip, along * 3.2f + outward * UnityEngine.Random.Range(1f, 3.5f), true, f * span + 0.03f);
            }
        }

        void StreakPierce()
        {
            int tier = Tier(castStrike);
            if (tier == 0) return;
            Ribs(3.8f, 90f);
            if (tier >= 2) { Ribs(1.6f, 200f); Ribs(4.5f, 20f); }
            Splinters(0.8f, 4.2f, 0, tier * 8, 1f);
            // The line splits: a scarlet one on each side of it, and shards torn out sideways. Neither lies on the line itself.
            var forward = heroRotation * Vector3.forward;
            var right = heroRotation * Vector3.right;
            for (int side = -1; side <= 1; side += 2)
            {
                var split = layer.Ribbon(splitMesh != null ? splitMesh : splitMesh = BuildStrip("Valencina split line", LineLength, 0.40f, true, 0.45f, 0.75f), SkillFxLayer.Anchor.Hero, 0.52f);
                split.Position = new Vector3(side * 0.34f, LineHeight, LineFrom + 0.35f);
                split.Rotation = Quaternion.Euler(0f, side * 7f, 0f);
                split.Age -= 0.03f;
                split.PathLength = split.TrailLength = LineLength;
                split.HeadSpeed = LineLength / 0.07f;
                split.HeadStops = true;
                split.Shape = SkillFxLayer.Texture(Folder + "Fx_T_Shape_Slash_05_hw_Blur");
                split.ShapeRect = new Vector4(0.07f, 0.92f, 0.12f, 0.92f);
                split.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
                split.NoiseScale = new Vector4(0.9f, 1.3f, 0f, 0f);
                split.Colors = EchoRamp;
                split.AgeCurve = EchoAge;
                split.ErodeCurve = SplitErode;
                split.Cover = 0.9f;
            }
            for (int i = 0; i < 24; i++)
            {
                float along = UnityEngine.Random.Range(0.7f, 4.4f), side = (i & 1) == 0 ? 1f : -1f;
                var at = heroPosition + forward * along + right * (side * 0.3f) + Vector3.up * (LineHeight + UnityEngine.Random.Range(-0.2f, 0.2f));
                Flake(at, right * (side * UnityEngine.Random.Range(2.5f, 5.5f)) + forward * UnityEngine.Random.Range(1.5f, 4f) + Vector3.up * UnityEngine.Random.Range(0f, 1.5f), true, along * 0.015f);
            }
        }

        void StreakHit(Vector3 point, Vector3 ground, Vector3 direction)
        {
            int tier = Tier(ValencinaStrike.Golden);
            if (tier == 0) return;
            for (int i = 0; i < tier * 6; i++)
                Flake(point + UnityEngine.Random.insideUnitSphere * 0.4f, (direction + UnityEngine.Random.insideUnitSphere) * 5f, true);
            if (tier < 2) return;
            // Cuts crossing on the floor under the target, as if every strike of the series left one.
            for (int i = 0; i < tier + 1; i++)
            {
                var cut = layer.Ribbon(scratchMesh != null ? scratchMesh : scratchMesh = BuildScratch(), SkillFxLayer.Anchor.World, 0.65f);
                cut.Position = ground + Vector3.up * (0.045f + i * 0.004f);
                cut.Rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0f, 35f + i * 180f / (tier + 1) + UnityEngine.Random.Range(-8f, 8f), 0f);
                cut.PathLength = cut.TrailLength = ScratchLength;
                cut.HeadSpeed = ScratchLength / 0.06f;
                cut.HeadStops = true;
                cut.GrowTo = 1.1f;
                cut.Colors = EchoRamp;
                cut.Shape = SkillFxLayer.Texture(Folder + "Fx_T_Shape_Slash_05_hw_Blur");
                cut.ShapeRect = new Vector4(0.07f, 0.92f, 0.12f, 0.92f);
                cut.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
                cut.NoiseScale = new Vector4(0.45f, 1.1f, 0f, 0f);
                cut.AgeCurve = ScratchAge;
                cut.ErodeCurve = ScratchErode;
                cut.Cover = 0.95f;
            }
            if (tier < 3) return;
            BreakGround(ground, direction);
            var whirl = layer.Ribbon(whirlMesh != null ? whirlMesh : whirlMesh = BuildWhirl(), SkillFxLayer.Anchor.World, 0.60f);
            whirl.Position = point - Vector3.up * 0.2f;
            whirl.Rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(UnityEngine.Random.Range(-10f, 10f), UnityEngine.Random.Range(0f, 360f), 0f);
            whirl.PathLength = WhirlLength;
            whirl.TrailLength = WhirlLength * 0.9f;
            whirl.HeadSpeed = WhirlLength / 0.16f;
            whirl.HeadStops = true;
            whirl.GrowTo = 0.45f;
            whirl.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            whirl.ShapeRect = new Vector4(0.03f, 0.90f, 0.12f, 0.91f);
            whirl.Noise = SkillFxLayer.Texture(Folder + "fx_t_noise_08");
            whirl.NoiseScale = new Vector4(0.3f, 0.6f, 0f, 0f);
            whirl.Colors = EchoRamp;
            whirl.AgeCurve = EchoAge;
            whirl.ErodeCurve = WhirlErode;
            whirl.Cover = 0.9f;
            for (int i = 0; i < 26; i++)
            {
                float angle = UnityEngine.Random.Range(0f, 2f * Mathf.PI);
                var away = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                var along = new Vector3(away.z, 0f, -away.x);
                Flake(point + away * UnityEngine.Random.Range(0.7f, 1.4f) + Vector3.up * UnityEngine.Random.Range(-0.8f, 0.5f), along * UnityEngine.Random.Range(5f, 8f) + away * 1.2f + Vector3.up * 1.2f, true, UnityEngine.Random.Range(0f, 0.12f));
            }
        }

        /// <summary>Three open arcs climbing around a point.</summary>
        static Mesh BuildWhirl()
        {
            const int n = 48;
            Begin(out var v, out var uv, out var uv1, out var tris);
            for (int a = 0; a < 3; a++)
            {
                var inner = new Vector3[n]; var outer = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float f = i / (n - 1f), angle = (f * 235f + a * 120f) * Mathf.Deg2Rad, r = 0.95f + a * 0.22f + f * 0.25f;
                    var dir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                    var mid = dir * r + Vector3.up * (f * 0.7f - 0.45f + a * 0.12f);
                    inner[i] = mid - dir * (0.09f - a * 0.015f);
                    outer[i] = mid + dir * (0.09f - a * 0.015f);
                }
                SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, WhirlLength, a * 0.3f);
            }
            return SkillFxLayer.BuildMesh("Valencina whirl", v, uv, uv1, tris);
        }
    }
}
