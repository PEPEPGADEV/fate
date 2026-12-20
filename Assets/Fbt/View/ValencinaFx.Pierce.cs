using UnityEngine;
using Tile = Fbt.View.SkillFxTile;

namespace Fbt.View
{
    /// <summary>The thrust of her rapier: the line, the ribs it breaks through, converging threads and the furrow (Skill 2 L76-95).</summary>
    sealed partial class ValencinaFx
    {
        const float LineFrom = 0.35f, LineLength = 3.3f, LineHeight = 1.14f, ThreadLength = 3.9f, RibLength = 1.9f, PassLength = 16f;

        // Computed: static fields of the two files of this class have no fixed order of initialization.
        static SkillFxLayer.Ramp LineRamp => new SkillFxLayer.Ramp(Cream, Hdr(0xFFB84A, 2.4f), Hdr(0xF8706A, 1.8f), Scarlet, Wine);
        static readonly SkillFxLayer.Ramp SoilRamp = new SkillFxLayer.Ramp(Hdr(0x382A22, 1f), Hdr(0x382A22, 1f), Hdr(0x3A2C24, 1f), Hdr(0x44362C, 1f), Hdr(0x54463C, 1f));
        static readonly SkillFxLayer.Ramp ChalkRamp = new SkillFxLayer.Ramp(Hdr(0xD8CABC, 0.8f), Hdr(0xCBBDB0, 0.75f), Hdr(0xB8ABA0, 0.7f), Hdr(0x9C9088, 0.6f), Hdr(0x7A7068, 0.5f));

        static Mesh lineMesh, threadMesh, ribMesh, needleMesh, passMesh, furrowMesh, chalkMesh;

        // The age starts of the three looks, as in the trails: gold, coral, wine.
        static readonly AnimationCurve[] LineAge =
        {
            Line(0f, 0.32f, 0.10f, 0.42f, 0.22f, 0.70f, 0.34f, 1f),
            Line(0f, 0f, 0.07f, 0.10f, 0.13f, 0.45f, 0.24f, 0.72f, 0.34f, 1f),
            Line(0f, 0.72f, 0.12f, 0.82f, 0.30f, 1f),
        };
        static readonly AnimationCurve LineErode = Line(0f, 0f, 0.14f, 0.04f, 0.34f, 0.95f),
            NeedleErode = Line(0f, 0f, 0.20f, 0.10f, 0.44f, 1f),
            RibAge = Line(0f, 0.05f, 0.15f, 0.30f, 0.30f, 0.70f, 0.50f, 1f), RibErode = Line(0f, 0f, 0.22f, 0.08f, 0.50f, 1f),
            FurrowErode = Line(0f, 0f, 0.45f, 0.10f, 0.80f, 1f);

        // The line leads this skill: the saber's crescent flashes and then lets both figures show through.
        static readonly AnimationCurve Faint = Line(0f, 0.85f, 0.07f, 0.8f, 0.14f, 0.5f, 1f, 0.5f);

        // In game the cast enters the clip at Q2Start: only the final pass is played. The thrust lands at 1.23.
        public const float Q2Start = 0.92f;
        static readonly Cue[] Q2 =
        {
            new Cue(1.136f, fx => fx.Pass(true)),
            new Cue(1.145f, fx => fx.Powder(new Vector3(-0.05f, 1.05f, -0.35f), 1f)),
            new Cue(1.180f, fx => fx.Swing("q2_saber", 0.8f, Faint, 18f)),
            new Cue(1.217f, fx => fx.Pierce(1f)),
        };

        /// <summary>Q2, the rapier pass. Her clip is entered at <see cref="Q2Start"/>.</summary>
        public void PlayQ2(ValencinaStrike strike, bool spendsRound) => Begin(Q2, strike, spendsRound, Q2Start);

        /// <summary>The push-off: the needle and the floor line that run after her, on a heavy one a furrow with stones under her foot.</summary>
        void Pass(bool furrow)
        {
            bool over = castStrike == ValencinaStrike.Overheat;
            var forward = heroRotation * Vector3.forward;
            hitScratch = false; // the floor line already runs through the target

            var needle = layer.Ribbon(needleMesh != null ? needleMesh : needleMesh = BuildStrip("Valencina needle", PassLength, 0.12f, true), SkillFxLayer.Anchor.World, 0.44f);
            Needle(needle, heroPosition + Vector3.up * LineHeight, 1.2f);
            needle.AgeCurve = LineAge[over ? 2 : 0];
            needle.ErodeCurve = NeedleErode;
            needle.Cover = 0.85f;

            var line = layer.Ribbon(FloorLineMesh(), SkillFxLayer.Anchor.World, 0.65f);
            Needle(line, heroPosition + Vector3.up * 0.045f, 0.3f);
            line.AgeCurve = ScratchAge;
            line.ErodeCurve = ScratchErode;
            line.Cover = 0.9f;

            Smoke(heroPosition + Vector3.up * 0.2f, -forward * 1.1f + Vector3.up * 0.4f, 0.35f, 0.85f, 0.45f);
            if (furrow) BreakGround(heroPosition + forward * 0.35f, -forward);
        }

        /// <summary>A furrow with chalky edges under a heavy blow and stones thrown along <paramref name="fly"/>.</summary>
        void BreakGround(Vector3 at, Vector3 fly)
        {
            var forward = heroRotation * Vector3.forward;
            Furrow(furrowMesh != null ? furrowMesh : furrowMesh = BuildStrip("Valencina furrow", 1.25f, 0.30f, false, 0.5f, 0.35f), at + Vector3.up * 0.03f, 1.25f, SoilRamp);
            Furrow(chalkMesh != null ? chalkMesh : chalkMesh = BuildStrip("Valencina furrow chalk", 1.05f, 0.10f, false, 0.6f, 0.3f), at + Vector3.up * 0.05f + forward * 0.08f, 1.05f, ChalkRamp);
            for (int i = 0; i < 10; i++) Stone(at + UnityEngine.Random.insideUnitSphere * 0.25f, fly);

            void Furrow(Mesh mesh, Vector3 position, float length, in SkillFxLayer.Ramp colors)
            {
                var e = layer.Ribbon(mesh, SkillFxLayer.Anchor.World, 0.80f);
                e.Position = position;
                e.Rotation = heroRotation;
                e.PathLength = e.TrailLength = length;
                e.Colors = colors;
                e.Shape = SkillFxLayer.Texture(Folder + "Fx_T_Shape_Slash_05_hw_Blur");
                e.ShapeRect = new Vector4(0.07f, 0.92f, 0.12f, 0.92f);
                e.Noise = SkillFxLayer.Texture(Folder + "fx_t_noise_08");
                e.NoiseScale = new Vector4(1.6f, 1.2f, 0f, 0f);
                e.ErodeCurve = FurrowErode;
                e.FadeIn = 0.03f;
            }
        }

        static Mesh FloorLineMesh() => passMesh != null ? passMesh : passMesh = BuildStrip("Valencina floor line", PassLength, 0.30f, false);

        /// <summary>A world line that grows behind her as she runs.</summary>
        void Needle(SkillFxLayer.Elem e, Vector3 from, float ahead)
        {
            e.Position = from;
            e.Rotation = heroRotation;
            e.HeadAtHero = true;
            e.HeadAhead = ahead;
            e.PathLength = PassLength;
            e.Colors = LineRamp;
            e.Shape = SkillFxLayer.Texture(Folder + "Fx_T_Shape_Slash_05_hw_Blur");
            e.ShapeRect = new Vector4(0.07f, 0.92f, 0.12f, 0.92f);
            e.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            e.NoiseScale = new Vector4(0.35f, 0.8f, 0f, 0f);
        }

        /// <summary>The thrust itself: a bright line out of the rapier, threads that meet ahead of it, ribs left where it broke through.</summary>
        void Pierce(float power, bool glow = true)
        {
            bool golden = castStrike == ValencinaStrike.Golden, over = castStrike == ValencinaStrike.Overheat;
            var line = layer.Ribbon(lineMesh != null ? lineMesh : lineMesh = BuildStrip("Valencina line", LineLength, 0.66f, true, 0.30f, 0.55f), SkillFxLayer.Anchor.Hero, 0.34f);
            line.Position = new Vector3(-0.03f, LineHeight, LineFrom);
            line.PathLength = LineLength;
            line.TrailLength = LineLength;
            line.HeadSpeed = LineLength / 0.035f;
            line.HeadStops = true;
            line.Colors = LineRamp;
            line.Shape = SkillFxLayer.Texture(Folder + "Fx_T_Shape_Slash_05_hw_Blur");
            line.ShapeRect = new Vector4(0.07f, 0.92f, 0.12f, 0.92f);
            line.Noise = SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
            line.NoiseScale = new Vector4(0.30f, 0.7f, 0f, 0f);
            line.AgeCurve = LineAge[(int)castStrike];
            line.ErodeCurve = LineErode;
            line.Intensity = golden ? 1.2f : over ? 0.85f : 1.05f;
            line.Cover = 0.85f;

            Threads(threadMesh != null ? threadMesh : threadMesh = BuildThreads(1f), ThreadLength, golden);
            Ribs(2.35f, 0f);
            if (golden) Ribs(3.1f, 180f);
            StreakPierce();
            if (glow) LineGlow(LineFrom, LineFrom + LineLength, 1f);

            // Sparks and torn flakes fly along the line.
            Splinters(1.2f, 3.4f, golden ? 22 : over ? 6 : 13, golden ? 14 : 11, power);
        }

        /// <summary>The light of the line: a chain of soft spots and stars that flare along it.</summary>
        void LineGlow(float from, float to, float power)
        {
            if (castStrike == ValencinaStrike.Overheat) return;
            bool golden = castStrike == ValencinaStrike.Golden;
            for (int i = 0; i < 4; i++)
                Glow(heroPosition + heroRotation * new Vector3(0f, LineHeight, Mathf.Lerp(from, to, (i + 0.5f) / 4f)), 2.4f * power, 0.14f, i * 0.01f, golden ? Halo : RedHalo, golden ? HaloEnd : RedHaloEnd);
            for (int i = 0; i < (golden ? 10 : 5); i++)
                Spark(heroPosition + heroRotation * new Vector3(UnityEngine.Random.Range(-0.4f, 0.4f), LineHeight + UnityEngine.Random.Range(-0.4f, 0.4f), UnityEngine.Random.Range(Mathf.Lerp(from, to, 0.3f), to)),
                    heroRotation * Vector3.forward * 2f, UnityEngine.Random.Range(0.3f, 0.7f), Cream, golden ? Amber : Coral, UnityEngine.Random.Range(0f, 0.05f));
        }

        /// <summary>Pale threads that meet on the line ahead of the rapier.</summary>
        void Threads(Mesh mesh, float length, bool golden)
        {
            var threads = layer.Ribbon(mesh, SkillFxLayer.Anchor.Hero, 0.42f);
            threads.PathLength = length;
            threads.TrailLength = length * 0.95f;
            threads.HeadSpeed = length / 0.10f;
            threads.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            threads.ShapeRect = new Vector4(0.03f, 0.90f, 0.12f, 0.91f);
            threads.Noise = SkillFxLayer.Texture(Folder + "fx_t_noise_08");
            threads.NoiseScale = new Vector4(0.3f, 0.6f, 0f, 0f);
            threads.Colors = WindRamp;
            threads.AgeCurve = WindAge;
            threads.AlphaCurve = WindAlpha;
            threads.Intensity = golden ? 1f : 0.75f;
            threads.Cover = 0.5f;
        }

        /// <summary>Ribs left in the air where the line broke through, <paramref name="ahead"/> metres in front of her.</summary>
        void Ribs(float ahead, float roll)
        {
            bool golden = castStrike == ValencinaStrike.Golden, over = castStrike == ValencinaStrike.Overheat;
            var ribs = layer.Ribbon(ribMesh != null ? ribMesh : ribMesh = BuildRibs(), SkillFxLayer.Anchor.World, 0.50f);
            ribs.Position = heroPosition + heroRotation * new Vector3(0f, LineHeight, ahead);
            ribs.Rotation = heroRotation * Quaternion.Euler(0f, 0f, roll);
            ribs.PathLength = RibLength;
            ribs.TrailLength = RibLength;
            ribs.HeadSpeed = RibLength / 0.07f;
            ribs.HeadStops = true;
            ribs.GrowTo = 0.30f;
            ribs.Shape = SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
            ribs.ShapeRect = new Vector4(0.03f, 0.90f, 0.12f, 0.91f);
            ribs.Noise = SkillFxLayer.Texture(Folder + "fx_t_noise_08");
            ribs.NoiseScale = new Vector4(0.4f, 0.8f, 0f, 0f);
            ribs.Colors = CrescentRamp;
            ribs.AgeCurve = RibAge;
            ribs.ErodeCurve = RibErode;
            ribs.Intensity = golden ? 1.05f : over ? 0.6f : 0.85f;
            ribs.Cover = 0.85f;
        }

        void Splinters(float from, float to, int shards, int flakes, float power)
        {
            bool golden = castStrike == ValencinaStrike.Golden, over = castStrike == ValencinaStrike.Overheat;
            var forward = heroRotation * Vector3.forward;
            for (int i = 0; i < shards + flakes; i++)
            {
                var at = heroPosition + heroRotation * new Vector3(UnityEngine.Random.Range(-0.18f, 0.18f), LineHeight + UnityEngine.Random.Range(-0.18f, 0.18f), UnityEngine.Random.Range(from, to));
                var side = UnityEngine.Random.insideUnitSphere;
                if (i < shards) Shard(at, forward * UnityEngine.Random.Range(4f, 9f) * power + side * 1.6f, golden ? Cream : Hdr(0xFFC9A8, 1.8f), over ? Wine : Coral);
                else Flake(at, forward * UnityEngine.Random.Range(1.5f, 3.5f) + side * 1.4f, over);
            }
        }

        void Stone(Vector3 at, Vector3 back)
        {
            float s = UnityEngine.Random.Range(0.08f, 0.17f);
            var c = Hdr(0x5A4A3E, 1f);
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = (Tile)((int)Tile.Flake0 + UnityEngine.Random.Range(0, 4)), Position = at,
                Velocity = back * UnityEngine.Random.Range(0.6f, 2.4f) + Vector3.up * UnityEngine.Random.Range(2.2f, 4.2f) + UnityEngine.Random.insideUnitSphere,
                Gravity = 9f, SizeFrom = Vector2.one * s, SizeTo = Vector2.one * (s * 0.8f), Life = UnityEngine.Random.Range(0.45f, 0.75f),
                Roll = UnityEngine.Random.Range(0f, 360f), Spin = UnityEngine.Random.Range(-500f, 500f), From = c, To = c, Cover = 1f,
            });
        }

        // ------------------------------------------------------------------ meshes

        /// <summary>A straight strip along +Z lying flat; crossed with an upright one so it reads from any side. Ends narrow to a point over the given shares of the length.</summary>
        static Mesh BuildStrip(string name, float length, float width, bool crossed, float tail = 0f, float tip = 0f)
        {
            const int n = 25;
            Begin(out var v, out var uv, out var uv1, out var tris);
            for (int plane = 0; plane < (crossed ? 2 : 1); plane++)
            {
                var across = (plane == 0 ? Vector3.right : Vector3.up) * (width * 0.5f);
                var inner = new Vector3[n]; var outer = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    var p = Vector3.forward * (length * i / (n - 1f));
                    float f = i / (n - 1f);
                    float w = (tail > 0f ? Mathf.Clamp01(f / tail) : 1f) * (tip > 0f ? Mathf.Clamp01((1f - f) / tip) : 1f);
                    w = Mathf.Max(0.04f, Mathf.Sqrt(w));
                    inner[i] = p - across * w; outer[i] = p + across * w;
                }
                SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, length);
            }
            return SkillFxLayer.BuildMesh(name, v, uv, uv1, tris);
        }

        /// <summary>Pale threads from around her body that meet on the line ahead of the rapier.</summary>
        static Mesh BuildThreads(float stretch)
        {
            Begin(out var v, out var uv, out var uv1, out var tris);
            var end = new Vector3(0f, LineHeight, 3.55f * stretch);
            Arc(new Vector3(0.55f, 1.65f, -0.2f), new Vector3(0.95f, 2.0f, 1.1f), new Vector3(0.45f, 1.35f, 2.5f), 0.085f, 0f);
            Arc(new Vector3(-0.60f, 1.45f, -0.1f), new Vector3(-1.0f, 1.75f, 1.2f), new Vector3(-0.40f, 1.3f, 2.6f), 0.075f, 0.3f);
            Arc(new Vector3(-0.45f, 0.45f, -0.3f), new Vector3(-0.85f, 0.2f, 1.0f), new Vector3(-0.35f, 0.9f, 2.4f), 0.08f, 0.15f);
            Arc(new Vector3(0.50f, 0.55f, 0.0f), new Vector3(0.85f, 0.35f, 1.3f), new Vector3(0.30f, 0.95f, 2.6f), 0.065f, 0.5f);
            return SkillFxLayer.BuildMesh("Valencina threads", v, uv, uv1, tris);

            void Arc(Vector3 a, Vector3 b, Vector3 c, float width, float lag) 
            {
                a.z *= stretch; b.z *= stretch; c.z *= stretch;
                AddCurve(v, uv, uv1, tris, a, b, c, end, width, ThreadLength * stretch, lag);
            }
        }

        /// <summary>Broken rings around the line, two above and two below, swept back like an arrowhead.</summary>
        static Mesh BuildRibs()
        {
            Begin(out var v, out var uv, out var uv1, out var tris);
            Rib(48f, 138f, 1.10f, 0f, 0.17f, 0f);
            Rib(112f, 40f, 0.92f, 0.42f, 0.14f, 0.15f);
            Rib(-152f, -58f, 1.02f, 0.12f, 0.16f, 0.1f);
            Rib(-30f, -112f, 0.95f, 0.50f, 0.13f, 0.25f);
            return SkillFxLayer.BuildMesh("Valencina ribs", v, uv, uv1, tris);

            void Rib(float from, float to, float radius, float z, float width, float lag)
            {
                const int n = 22;
                var inner = new Vector3[n]; var outer = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float f = i / (n - 1f), a = Mathf.Lerp(from, to, f) * Mathf.Deg2Rad, off = f * 2f - 1f;
                    var radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    var p = radial * radius + Vector3.forward * (z - 0.40f * off * off);
                    // Half across the ring, half along the line: visible from above and from the side.
                    var across = (radial * 0.6f + Vector3.forward * 0.8f) * (width * 0.5f);
                    inner[i] = p - across; outer[i] = p + across;
                }
                SkillFxLayer.AddBand(v, uv, uv1, tris, inner, outer, RibLength, lag);
            }
        }
    }
}
