using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// The fire of Accelerating Future on the floor around her, in two sizes: a swirl of flames round her feet, then a wider
    /// one with tongues torn off it. Nothing burns on her body. Deep orange and scarlet: gold and white stay with the golden strike.
    /// </summary>
    sealed partial class ValencinaFx
    {
        static SkillFxLayer.Ramp AuraRamp => new SkillFxLayer.Ramp(Hdr(0xFF7A2C, 1.5f), Hdr(0xF4541E, 1.4f), Hdr(0xD0321A, 1.2f), Hdr(0x861E14, 0.8f), Hdr(0x2A1210, 0.45f));

        static readonly AnimationCurve AuraAge = Line(0f, 0.12f, 0.30f, 0.35f, 0.75f, 0.85f), AuraErode = Line(0f, 0.62f, 0.15f, 0.28f, 0.42f, 0.42f, 0.75f, 1f);

        const float AuraLift = 0.05f;

        static Mesh auraArc;

        // Its own layer: it runs by her clock, not by the rate of a clip, and a cancelled cast does not put it out.
        SkillFxLayer aura;
        float auraDue, auraSparkDue, auraDt, auraTurn;
        bool auraFed;

        void FeedAura(int stage, float dt)
        {
            auraDt = dt;
            auraFed = true;
            if (stage <= 0 || camera == null || dt <= 0f) return;
            aura ??= new SkillFxLayer("Valencina aura", layer.Root.parent, Folder + "valencina_sprites") { Riding = true };
            bool strong = stage >= 2;
            float arcStep = strong ? 0.042f : 0.070f;
            auraDue -= dt;
            int spawned = 0;
            while (auraDue <= 0f && spawned < 4)
            {
                auraDue += arcStep;
                spawned++;
                // Every next arc a little over a third of the circle further: the ring is always closed, and no place repeats.
                auraTurn = Mathf.Repeat(auraTurn + 137f, 360f);
                AuraArc(auraTurn, strong ? 1.35f : 0.95f, strong);
                if (strong) AuraTongue(UnityEngine.Random.Range(0f, 360f));
            }
            if (auraDue <= 0f) auraDue = arcStep;

            float sparkStep = strong ? 0.05f : 0.11f;
            auraSparkDue -= dt;
            spawned = 0;
            while (auraSparkDue <= 0f && spawned < 4)
            {
                auraSparkDue += sparkStep;
                spawned++;
                AuraSpark(strong);
            }
            if (auraSparkDue <= 0f) auraSparkDue = sparkStep;
        }

        /// <summary>A piece of the ring: a flame bent along the circle, flat on the floor, creeping outward as it burns down.</summary>
        void AuraArc(float angle, float radius, bool strong)
        {
            var e = AuraFlat(angle, 0.75f, strong);
            e.Filter.sharedMesh = auraArc != null ? auraArc : auraArc = NewAuraArc();
            e.Position = Vector3.up * AuraLift;
            float r = radius * UnityEngine.Random.Range(0.74f, 1.08f);
            e.SizeFrom = Vector2.one * (r * 0.86f);
            e.SizeTo = Vector2.one * (r * 1.10f);
        }

        /// <summary>A tongue torn off the swirl, running on along the floor the way it turns.</summary>
        void AuraTongue(float angle)
        {
            var e = AuraFlat(angle - 90f + UnityEngine.Random.Range(48f, 66f), 0.60f, true); // the flame runs along +X of its quad
            float length = UnityEngine.Random.Range(0.8f, 1.25f);
            e.Position = Quaternion.AngleAxis(angle, Vector3.up) * Vector3.forward * (1.30f + length * 0.22f) + Vector3.up * (AuraLift + 0.01f);
            e.SizeFrom = new Vector2(length * 0.6f, 0.55f);
            e.SizeTo = new Vector2(length * 1.15f, 0.42f);
        }

        SkillFxLayer.Elem AuraFlat(float angle, float life, bool strong)
        {
            var e = aura.Fire(SkillFxLayer.Anchor.Hero, life);
            e.FaceCamera = false;
            e.Rotation = Quaternion.AngleAxis(angle, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
            Flames(e, "LeiHeng/Fx_T_Shape_Ground_Wind_01", new Vector4(0.7f, 0.7f, -1.1f, 0f), new Vector4(0.8f, 0.45f, 0.2f, 0.12f));
            e.Colors = AuraRamp;
            e.AgeCurve = AuraAge;
            e.ErodeCurve = AuraErode;
            e.FadeIn = 0.10f;
            e.Cover = 0.7f;
            e.Intensity = strong ? 1f : 0.85f;
            return e;
        }

        /// <summary>The unit quad of a flame bent along 130 degrees of an opening spiral of radius about 1, in its XY plane: the tips stick out.</summary>
        static Mesh NewAuraArc()
        {
            const int steps = 20;
            const float half = 65f * Mathf.Deg2Rad, inner = 0.56f, outer = 1.02f, open = 0.36f;
            var verts = new Vector3[(steps + 1) * 2];
            var uv = new Vector2[verts.Length];
            var tris = new int[steps * 6];
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps, a = Mathf.Lerp(-half, half, u);
                var dir = new Vector3(Mathf.Sin(a), Mathf.Cos(a));
                verts[i * 2] = dir * (inner + open * u * u);
                verts[i * 2 + 1] = dir * (outer + open * u * u);
                uv[i * 2] = new Vector2(u, 0f);
                uv[i * 2 + 1] = new Vector2(u, 1f);
                if (i == steps) break;
                int v = i * 2, t = i * 6;
                tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 3;
                tris[t + 3] = v; tris[t + 4] = v + 3; tris[t + 5] = v + 2;
            }
            return new Mesh { name = "ValencinaAuraArc", hideFlags = HideFlags.HideAndDontSave, vertices = verts, uv = uv, triangles = tris };
        }

        /// <summary>Coals lifting off the ring, no higher than her knees. They stay where they left the floor.</summary>
        void AuraSpark(bool strong)
        {
            float angle = UnityEngine.Random.Range(0f, 2f * Mathf.PI), r = (strong ? 1.35f : 0.95f) * UnityEngine.Random.Range(0.85f, 1.15f), s = UnityEngine.Random.Range(0.06f, 0.11f);
            aura.Emit(new SkillFxLayer.Sprite
            {
                Tile = SkillFxTile.Dot, Position = heroPosition + new Vector3(Mathf.Sin(angle) * r, AuraLift, Mathf.Cos(angle) * r),
                Velocity = Vector3.up * UnityEngine.Random.Range(0.5f, strong ? 1.2f : 0.9f), Drag = 1.5f,
                SizeFrom = Vector2.one * s, SizeTo = Vector2.one * (s * 0.4f), Life = UnityEngine.Random.Range(0.35f, 0.65f),
                From = Hdr(0xFF6A24, 1.7f), To = Hdr(0x8E1E14, 0.8f), Cover = 0.4f,
            });
        }

        // When nothing feeds it (she is dead) what is alight burns down by the time of the effects. The ring does not turn with her.
        void StepAura(float dt, bool visible)
        {
            aura?.Step(auraFed ? auraDt : dt, heroPosition, Quaternion.identity, camera, visible);
            auraFed = false;
        }
    }
}
