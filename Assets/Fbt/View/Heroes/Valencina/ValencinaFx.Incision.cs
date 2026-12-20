using UnityEngine;
using Tile = Fbt.View.SkillFxTile;

namespace Fbt.View
{
    // The Incision: one slanting cut that glows on the marked hero until it closes, or until her last hit tears it open.
    // Slanted and gold, so that it never reads as the upright scarlet cross of the hunt.
    sealed partial class ValencinaFx
    {
        const float IncisionIn = 0.16f, IncisionWarn = 1.2f, IncisionRoll = 52f;

        SkillFxLayer incision;

        /// <summary>One marked hero for this frame; call <see cref="StepIncisions"/> once after all of them.</summary>
        public void Incision(Vector3 body, float age, float remaining, float dt, Camera view)
        {
            if (remaining <= 0f) return;
            var layer = IncisionLayer();
            if (view != null) body += (view.transform.position - body).normalized * 0.8f;
            float drawn = Mathf.Clamp01(age / IncisionIn), fresh = 1f - Mathf.Clamp01(age / 0.45f);
            // About to close: it blinks, the last moment to tear it.
            float alpha = remaining < IncisionWarn && Mathf.Repeat(remaining * 5f, 1f) < 0.4f ? 0.35f : 1f;
            float breath = 1f + 0.06f * Mathf.Sin(age * 5f), length = 2.3f * (1f - (1f - drawn) * (1f - drawn)) * (1f + 0.35f * fresh);
            OnceSprite(layer, Tile.Dot, body, 1.9f, 1.9f, Amber, (0.10f + 0.25f * fresh) * alpha, 0f);
            OnceSprite(layer, Tile.Cross, body, length * 1.12f, 0.46f * breath, Scarlet, 0.9f * alpha, 1f, IncisionRoll);
            OnceSprite(layer, Tile.Cross, body, length, 0.20f * breath + 0.16f * fresh, Color.Lerp(Gold, White, fresh), alpha, 0.9f, IncisionRoll);

            // Embers leave the cut along its whole length.
            if (dt <= 0f || UnityEngine.Random.value > dt * 16f) return;
            var at = body + AlongCut(view) * (UnityEngine.Random.Range(-0.45f, 0.45f) * length);
            layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Star, Position = at, Velocity = new Vector3(UnityEngine.Random.Range(-0.4f, 0.4f), UnityEngine.Random.Range(0.7f, 1.5f), 0f), Drag = 1f,
                SizeFrom = Vector2.one * UnityEngine.Random.Range(0.18f, 0.34f), SizeTo = Vector2.one * 0.06f, Life = UnityEngine.Random.Range(0.35f, 0.6f), From = Cream, To = Coral, Cover = 0.2f,
            });
        }

        /// <summary>Golden hits still short of a mark: one thin parallel stroke for each, the newest one flares. Call like <see cref="Incision"/>.</summary>
        public void IncisionStrokes(Vector3 body, int cuts, float age, float remaining, Camera view)
        {
            if (remaining <= 0f || cuts <= 0) return;
            var layer = IncisionLayer();
            if (view != null) body += (view.transform.position - body).normalized * 0.8f;
            var along = AlongCut(view);
            var across = view != null ? Vector3.Cross(along, view.transform.forward) : Vector3.up;
            float alpha = Mathf.Clamp01(remaining / 0.8f);
            for (int i = 0; i < cuts; i++)
            {
                float fresh = i == cuts - 1 ? 1f - Mathf.Clamp01(age / 0.35f) : 0f;
                var at = body + across * ((i - (cuts - 1) * 0.5f) * 0.5f);
                OnceSprite(layer, Tile.Cross, at, 1.75f + 0.5f * fresh, 0.34f + 0.1f * fresh, Wine, 0.9f * alpha, 1f, IncisionRoll);
                OnceSprite(layer, Tile.Cross, at, 1.6f + 0.5f * fresh, 0.17f + 0.1f * fresh, Color.Lerp(Gold, White, fresh), alpha, 0.9f, IncisionRoll);
            }
        }

        public void StepIncisions(float dt, Camera view, bool visible = true)
        {
            if (incision != null && !incision.IsIdle) incision.Step(dt, Vector3.zero, Quaternion.identity, view, visible);
        }

        /// <summary>The cut bursts open along its own line: one long slash, then sparks and smoke out of both ends.</summary>
        public void TearIncision(Vector3 body, Camera view)
        {
            var layer = IncisionLayer();
            if (view == null) view = camera;
            if (view != null) body += (view.transform.position - body).normalized * 0.9f;
            var along = AlongCut(view);
            void Slash(float from, float to, float thick, float life, Color a, Color b, float delay) => layer.Emit(new SkillFxLayer.Sprite
            {
                Tile = Tile.Cross, Position = body, Roll = IncisionRoll, Delay = delay, Life = life,
                SizeFrom = new Vector2(from, thick), SizeTo = new Vector2(to, thick * 0.25f), From = a, To = b, Cover = 1f,
            });
            Slash(3.2f, 7.0f, 1.10f, 0.16f, White, Gold, 0f);
            Slash(4.0f, 8.0f, 0.70f, 0.46f, Hdr(0xF8241F, 2.4f), Wine, 0.05f);
            layer.Emit(new SkillFxLayer.Sprite { Tile = Tile.Dot, Position = body, SizeFrom = Vector2.one * 4.5f, SizeTo = Vector2.one * 5.5f, Life = 0.22f, From = Halo, To = RedHaloEnd });
            for (int i = 0; i < 30; i++)
            {
                float end = i % 2 == 0 ? 1f : -1f;
                var dir = (along * end + UnityEngine.Random.insideUnitSphere * 0.45f).normalized;
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = Tile.Dot, Stretch = true, Position = body + dir * UnityEngine.Random.Range(0.1f, 1f), Velocity = dir * UnityEngine.Random.Range(7f, 17f), Drag = 5f, Gravity = 2f,
                    SizeFrom = new Vector2(0.09f, UnityEngine.Random.Range(0.3f, 0.7f)), SizeTo = new Vector2(0.05f, 0.2f), Life = UnityEngine.Random.Range(0.22f, 0.45f), From = Cream, To = Coral, Cover = 0.3f,
                });
            }
            layer.Flash(body, new Color(1f, 0.6f, 0.28f), 14f, 8f, 0.28f);
        }

        SkillFxLayer IncisionLayer() => incision ??= new SkillFxLayer("Valencina incision", layer.Root.parent, Folder + "valencina_sprites");

        /// <summary>The direction of the cut in the world: it lies in the plane of the screen.</summary>
        static Vector3 AlongCut(Camera view)
        {
            float roll = IncisionRoll * Mathf.Deg2Rad;
            var right = view != null ? view.transform.right : Vector3.right;
            var up = view != null ? view.transform.up : Vector3.up;
            return right * Mathf.Cos(roll) + up * Mathf.Sin(roll);
        }
    }
}