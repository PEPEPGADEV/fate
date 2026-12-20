using Fbt.Core;
using UnityEngine;
using Tile = Fbt.View.SkillFxTile;

namespace Fbt.View
{
    /// <summary>The bones her state marks sit on.</summary>
    sealed class ValencinaBones
    {
        // Along a blade, in units of its bone: the handle, the mouth of the scabbard, the blade.
        public const float HandleZ = -0.0015f, MouthZ = 0.0026f, TipZ = 0.0147f;

        /// <summary>Her only open eye: the other one is under the patch.</summary>
        public Transform Eye;
        public Transform Rapier, Saber;

        public static ValencinaBones Find(Transform root)
        {
            var b = new ValencinaBones();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                switch (t.name)
                {
                    case "Eye_L": b.Eye = t; break;
                    case "Sword_1": b.Rapier = t; break;
                    case "Sword_2": b.Saber = t; break;
                }
            return b.Eye != null && b.Rapier != null && b.Saber != null ? b : null;
        }

        /// <summary>A sheathed sword rests at the zero of its slot bone.</summary>
        public static bool IsDrawn(Transform sword) => sword.localPosition.sqrMagnitude > 1e-6f;
    }

    /// <summary>The part of her resources that is seen on her body.</summary>
    readonly struct ValencinaMood
    {
        /// <summary>Accelerating Future, 0..1. The eye is read off its bar only: a light that never goes out is a nuisance.</summary>
        public readonly float Heat;
        /// <summary>AF is high enough to show on sheathed blades; full AF burns the eye.</summary>
        public readonly bool Hot, AtPeak, Overheated;
        /// <summary>Fire around her: 0 none, 1 medium from half of <see cref="HotStacks"/>, 2 strong from it.</summary>
        public readonly int Aura;
        public const int HotStacks = 6;

        public ValencinaMood(float heat, bool hot, bool atPeak, bool overheated, int aura)
        {
            Heat = heat; Hot = hot; AtPeak = atPeak; Overheated = overheated; Aura = overheated ? 0 : aura;
        }

        public static ValencinaMood Of(ValencinaD d) => new ValencinaMood(d.Future / (float)Mathf.Max(1, d.FutureMax), d.Future >= HotStacks, d.AtPeak, d.Overheated, AuraOf(d.Future));

        public static int AuraOf(int future) => future >= HotStacks ? 2 : future * 2 >= HotStacks ? 1 : 0;
    }

    // What she is rather than what she does: momentum, overheat, counter-hits and the mark of the hunt. Marks are drawn
    // from the state every frame and have no clock of their own; only the flashes run by time.
    sealed partial class ValencinaFx
    {
        const float EyeFlashTime = 0.34f, HuntIn = 0.22f, HuntOut = 0.5f;

        static readonly Color White = Hdr(0xFFF3DC, 3.6f), Red = Hdr(0xFF2418, 2.6f);

        SkillFxLayer hunt;
        float stateClock, smokeDue, eyeFlash, huntAge;
        Color eyeFlashColor;
        bool smokeFromSaber, statesFed;

        /// <summary>Call every frame before <see cref="Step"/> with seconds of her clock, not of the clip.</summary>
        public void States(ValencinaBones bones, in ValencinaMood mood, float dt)
        {
            if (camera == null || bones == null) return;
            statesFed = true;
            stateClock += dt;
            FeedAura(mood.Aura, dt);
            DrawEyeFlash(bones.Eye, dt);
            if (mood.Overheated) { SmokeBlades(bones, dt); return; }
            DrawHeat(bones.Rapier, mood);
            DrawHeat(bones.Saber, mood);
        }

        /// <summary>The eye flares: gold for a skill read in time or an eye that opens again, red for a distraction or a miss.</summary>
        public void EyeFlash(bool gold)
        {
            eyeFlash = EyeFlashTime;
            eyeFlashColor = gold ? Gold : Red;
        }

        void DrawEyeFlash(Transform eye, float dt)
        {
            if (eyeFlash <= 0f) return;
            float p = 1f - eyeFlash / EyeFlashTime, out1 = 1f - p * p;
            eyeFlash -= dt;
            var at = Front(eye.position, 0.6f); // the flash is an event: over the hat
            float grow = Mathf.Lerp(0.7f, 1f, Mathf.Clamp01(p * 6f));
            OnceSprite(layer, Tile.Dot, at, 2.2f * grow, 2.2f * grow, eyeFlashColor, 0.6f * out1, 0.15f);
            OnceSprite(layer, Tile.Dot, at, 3.0f * grow, 0.14f, eyeFlashColor, out1, 0.8f);
            OnceSprite(layer, Tile.Star, at, 1.9f * grow * out1, 1.9f * grow * out1, eyeFlashColor * 1.5f, out1, 0.9f);
            OnceSprite(layer, Tile.Star, at, 0.8f * grow * out1, 0.8f * grow * out1, White, out1, 0.3f);
        }

        /// <summary>The same place on the screen, nearer to the camera by so many metres: her own body does not cover it.</summary>
        Vector3 Front(Vector3 at, float metres) => at + (camera.transform.position - at).normalized * metres;

        /// <summary>Gold to scarlet with her momentum, white and blinking at the top, where the eye burns.</summary>
        void DrawHeat(Transform sword, in ValencinaMood mood)
        {
            bool drawn = ValencinaBones.IsDrawn(sword);
            if (drawn ? mood.Heat <= 0f : !mood.Hot) return;
            bool white = mood.Heat >= 1f;
            var color = white ? White : Color.Lerp(Gold, Hdr(0xFF2A16, 2.6f), Mathf.Clamp01((mood.Heat - 0.15f) / 0.7f));
            float light = 0.30f + 0.60f * mood.Heat;
            if (mood.AtPeak) light *= Mathf.Repeat(stateClock * 3.2f, 1f) < 0.5f ? 1.25f : 0.22f;

            if (!drawn)
            {
                // The hilts hang at her left: from half of the sides her own body and hat are in front of them.
                Strip(sword, ValencinaBones.HandleZ, ValencinaBones.MouthZ, 0.22f, color, (white ? 0.18f : 0.30f) * light, 0f, 0.9f);
                Strip(sword, ValencinaBones.HandleZ, ValencinaBones.MouthZ, 0.09f, color, light, 0.6f, 0.9f);
                OnceSprite(layer, Tile.Dot, Front(sword.TransformPoint(0f, 0f, ValencinaBones.MouthZ), 0.9f), 0.20f, 0.20f, color, light, 0.3f);
                return;
            }
            Strip(sword, ValencinaBones.MouthZ, ValencinaBones.TipZ + 0.001f, white ? 0.36f : 0.48f, color, (white ? 0.35f : 0.50f) * light, 0.1f);
            Strip(sword, ValencinaBones.MouthZ, ValencinaBones.TipZ + 0.0005f, 0.15f, white ? White : Color.Lerp(color, Cream, 0.35f), light, 0.7f);
        }

        void SmokeBlades(ValencinaBones bones, float dt)
        {
            if (dt <= 0f) return;
            smokeDue -= dt;
            int spawned = 0;
            while (smokeDue <= 0f && spawned < 4)
            {
                smokeDue += 0.04f;
                spawned++;
                SmokeBlade(bones);
            }
            if (smokeDue <= 0f) smokeDue = 0.04f;
        }

        void SmokeBlade(ValencinaBones bones)
        {
            smokeFromSaber = !smokeFromSaber;
            var sword = smokeFromSaber ? bones.Saber : bones.Rapier;
            float z = ValencinaBones.IsDrawn(sword) ? UnityEngine.Random.Range(ValencinaBones.MouthZ, ValencinaBones.TipZ) : UnityEngine.Random.Range(ValencinaBones.HandleZ, ValencinaBones.MouthZ + 0.001f);
            Smoke(Front(sword.TransformPoint(0f, 0f, z), 0.5f), new Vector3(UnityEngine.Random.Range(-0.3f, 0.3f), UnityEngine.Random.Range(1.8f, 2.8f), UnityEngine.Random.Range(-0.3f, 0.3f)), 0.30f, 1.0f, 0.6f);
        }

        /// <summary>The eye burns out: one burst of smoke and fire (`ChargeEnd1`), <paramref name="chest"/> is a point on her body.</summary>
        public void EnterOverheat(Vector3 chest)
        {
            EyeFlash(false);
            for (int i = 0; i < 2; i++)
            {
                var fire = layer.Fire(SkillFxLayer.Anchor.World, i == 0 ? 0.22f : 0.34f);
                fire.Position = chest + Vector3.up * (i * 0.5f);
                fire.Rotation = Quaternion.Euler(0f, 0f, 90f);
                fire.SizeFrom = new Vector2(1.5f, 1.5f);
                fire.SizeTo = i == 0 ? new Vector2(2.8f, 2.8f) : new Vector2(3.8f, 2.2f);
                Flames(fire, i == 0 ? "LeiHeng/Fx_T_Shape_LineFlash_01" : "LeiHeng/Fx_T_Shape_Ground_Wind_01", new Vector4(0.7f, 0.6f, -0.9f, 0f), new Vector4(0.5f, 0.5f, 0.4f, 0.08f));
                fire.AgeCurve = i == 0 ? PuffAge : StreakAge;
                fire.ErodeCurve = i == 0 ? PuffErode : StreakErode;
            }
            Glow(chest, 5.5f, 0.28f, 0f, RedHalo, RedHaloEnd);
            for (int i = 0; i < 22; i++)
            {
                var dir = Quaternion.Euler(0f, i * 360f / 22f + UnityEngine.Random.Range(-8f, 8f), 0f) * Vector3.forward;
                float up = UnityEngine.Random.Range(0.2f, 1.6f);
                Smoke(chest + dir * 0.3f + Vector3.up * (up - 0.9f), dir * UnityEngine.Random.Range(1.6f, 3.6f) + Vector3.up * up, 0.7f, 1.9f, 0.55f, UnityEngine.Random.Range(0f, 0.10f));
                Flake(chest + dir * 0.3f, dir * 2.5f + Vector3.up * UnityEngine.Random.Range(1f, 4f), true);
                Shard(chest, (dir + Vector3.up * UnityEngine.Random.Range(0.2f, 1.2f)).normalized * UnityEngine.Random.Range(4f, 10f), Cream, Scarlet);
            }
            layer.Flash(chest, new Color(1f, 0.34f, 0.2f), 12f, 7f, 0.3f);
        }

        /// <summary>
        /// Two strikes met: the cross stands between the fighters and tells the outcome. Call it after <see cref="Cancel"/> when
        /// her strike was cancelled. <paramref name="direction"/> runs from her to the enemy.
        /// </summary>
        public void Counter(Vector3 between, Vector3 direction, ClashOutcome outcome, bool overload)
        {
            direction.y = 0f;
            direction = direction.sqrMagnitude > 1e-4f ? direction.normalized : Vector3.forward;
            if (overload) EyeFlash(false);
            if (camera != null) between = Front(between, 0.7f); // struck up or down the screen, one of the two would cover it
            if (outcome == ClashOutcome.Lost) { CounterLost(between, direction); return; }

            bool won = outcome == ClashOutcome.Won;
            float size = won ? 2.7f : 2.2f;
            if (!won) layer.FadeOut(0.14f); // equal: both trails go out
            Spark(between, Vector3.zero, size * 1.6f, Cream, Gold);
            Glow(between, size * (won ? 3.0f : 2.2f), won ? 0.24f : 0.14f, 0f, Halo, HaloEnd);
            if (won)
            {
                // The storyboard's Clash won: gold, then a thin red cross taller than both of them.
                Cross(between, size * 0.8f, size * 1.1f, 0.46f, 0.20f, Gold, Amber, 0f);
                Cross(between, size * 1.2f, size * 2.0f, 0.20f, 0.50f, Hdr(0xF8241F, 2.1f), Scarlet, 0.06f);
            }
            else
            {
                Cross(between, size * 0.9f, size, 0.40f, 0.10f, Gold, Amber, 0f);
                for (int half = -1; half <= 1; half += 2) HalfCross(between, direction * half, size, 0.09f);
            }
            var side = Vector3.Cross(Vector3.up, direction);
            for (int i = 0; i < (won ? 16 : 6); i++)
                Spark(between + UnityEngine.Random.insideUnitSphere * (0.45f * size), UnityEngine.Random.insideUnitSphere * 2f, UnityEngine.Random.Range(0.35f, 0.9f), Cream, Amber);
            for (int i = 0; i < (won ? 34 : 20); i++)
            {
                // Sparks of two blades leave sideways, not along the blow.
                var dir = (side * UnityEngine.Random.Range(-1.4f, 1.4f) + Vector3.up * UnityEngine.Random.Range(-0.5f, 1.2f) + direction * UnityEngine.Random.Range(-0.4f, won ? 1.2f : 0.4f)).normalized;
                Shard(between, dir * UnityEngine.Random.Range(6f, 15f), Cream, Amber);
            }
            for (int i = 0; i < (won ? 12 : 8); i++)
                Flake(between + UnityEngine.Random.insideUnitSphere * 0.4f, (side * UnityEngine.Random.Range(-1f, 1f) + UnityEngine.Random.insideUnitSphere + direction * (won ? 0.8f : 0f)) * 3f, false);
            layer.Flash(between + Vector3.up * 0.3f, new Color(1f, 0.74f, 0.36f), won ? 15f : 9f, 8f, 0.28f);
        }

        /// <summary>Her trail tears off and only a dark cross is left.</summary>
        void CounterLost(Vector3 at, Vector3 direction)
        {
            layer.FadeOut(0.06f);
            var wine = Hdr(0xA01C1A, 1.2f);
            Cross(at, 1.7f, 2.5f, 0.30f, 0.50f, wine, Wine, 0f);
            for (int i = 0; i < 22; i++)
                Flake(at - direction * UnityEngine.Random.Range(0f, 1.4f) + UnityEngine.Random.insideUnitSphere * 0.5f, -direction * UnityEngine.Random.Range(2f, 6f) + UnityEngine.Random.insideUnitSphere * 2f, true);
            for (int i = 0; i < 12; i++)
                Shard(at, (-direction + UnityEngine.Random.insideUnitSphere).normalized * UnityEngine.Random.Range(4f, 9f), Scarlet, Wine);
            for (int i = 0; i < 5; i++) Smoke(at + UnityEngine.Random.insideUnitSphere * 0.4f, -direction * 1.2f + Vector3.up * 0.8f, 0.5f, 1.3f, 0.5f);
            layer.Flash(at, new Color(1f, 0.2f, 0.16f), 4f, 6f, 0.2f);
        }

        /// <summary>Half of the broken cross flies off to its side and falls.</summary>
        void HalfCross(Vector3 at, Vector3 away, float size, float delay)
        {
            float turn = Vector3.Dot(away, camera != null ? camera.transform.right : Vector3.right) >= 0f ? -1f : 1f;
            for (int i = 0; i < 2; i++)
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = Tile.Cross, Position = at + away * (size * (i == 0 ? 0.10f : 0.26f)), Velocity = away * 4.5f + Vector3.up * 1.6f, Drag = 2.2f, Gravity = 7f,
                    Roll = (i == 0 ? 96f : 10f) + turn * 10f, Spin = turn * 130f, Delay = delay, Life = 0.42f,
                    SizeFrom = new Vector2(size * (i == 0 ? 1.0f : 0.55f), 0.30f), SizeTo = new Vector2(size * (i == 0 ? 0.8f : 0.4f), 0.10f), From = Gold, To = Coral, Cover = 1f,
                });
        }

        /// <summary>
        /// The Game Target: a thin upright scarlet cross on the prey. Call every frame while the hero is drawn, with
        /// <paramref name="remaining"/> 0 when there is no mark. It has its own layer, since the prey may be seen when she is not.
        /// </summary>
        public void Hunt(Vector3 body, float remaining, float dt, Camera view, bool visible)
        {
            if (remaining <= 0f)
            {
                huntAge = 0f;
                if (hunt != null && !hunt.IsIdle) hunt.Step(dt, body, Quaternion.identity, view, false);
                return;
            }
            if (!visible)
            {
                huntAge += dt;
                if (hunt != null && !hunt.IsIdle) hunt.Step(dt, body, Quaternion.identity, view, false);
                return;
            }
            hunt ??= new SkillFxLayer("Valencina hunt", layer.Root.parent, Folder + "valencina_sprites");
            if (view != null) body += (view.transform.position - body).normalized * 0.8f; // over her prey, not inside it
            if (huntAge <= 0f)
                for (int i = 0; i < 8; i++)
                    hunt.Emit(new SkillFxLayer.Sprite
                    {
                        Tile = Tile.Star, Position = body + UnityEngine.Random.insideUnitSphere * 0.9f, SizeFrom = Vector2.one * UnityEngine.Random.Range(0.4f, 0.8f), SizeTo = Vector2.one * 0.1f,
                        Delay = HuntIn * 0.7f, Life = UnityEngine.Random.Range(0.25f, 0.45f), From = Cream, To = Scarlet, Cover = 0.2f, Carried = true,
                    });
            huntAge += dt;

            // It closes on the prey, then stays and breathes.
            float close = Mathf.Clamp01(huntAge / HuntIn), open = (1f - close) * (1f - close), alpha = Mathf.Clamp01(remaining / HuntOut) * Mathf.Clamp01(huntAge / 0.06f);
            float breath = 1f + 0.05f * Mathf.Sin(huntAge * 4f), tall = (2.9f + 4f * open) * breath, wide = (1.9f + 3f * open) * breath;
            var color = Hdr(0xFF2018, 2.4f + 1.5f * open);
            float thick = 0.13f + 0.12f * open;
            OnceSprite(hunt, Tile.Dot, body, 2.4f, 2.4f, Red, 0.08f * alpha, 0f);
            OnceSprite(hunt, Tile.Cross, body, tall, thick, color, alpha, 1f, 90f);
            OnceSprite(hunt, Tile.Cross, body, wide, thick, color, alpha, 1f);
            hunt.Step(dt, body, Quaternion.identity, view, true);
        }

        /// <summary>A glow along a sword between two points of its bone axis.</summary>
        void Strip(Transform sword, float fromZ, float toZ, float width, Color color, float alpha, float cover = 0.1f, float front = 0f)
        {
            Vector3 a = sword.TransformPoint(0f, 0f, fromZ), b = sword.TransformPoint(0f, 0f, toZ);
            color.a = alpha;
            var size = new Vector2(width, Vector3.Distance(a, b) * 1.15f);
            layer.EmitOnce(new SkillFxLayer.Sprite { Tile = Tile.Dot, Stretch = true, Velocity = (b - a).normalized, Position = Front((a + b) * 0.5f, front), SizeFrom = size, SizeTo = size, From = color, To = color, Cover = cover });
        }

        static void OnceSprite(SkillFxLayer on, Tile tile, Vector3 at, float width, float height, Color color, float alpha, float cover, float roll = 0f)
        {
            color.a = alpha;
            var size = new Vector2(width, height);
            on.EmitOnce(new SkillFxLayer.Sprite { Tile = tile, Position = at, SizeFrom = size, SizeTo = size, From = color, To = color, Cover = cover, Roll = roll });
        }
    }
}