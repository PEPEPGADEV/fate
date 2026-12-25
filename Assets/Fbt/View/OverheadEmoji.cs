using System;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>A small picture that floats over a unit's head for a few seconds, always facing the camera.</summary>
    public sealed class OverheadEmoji : MonoBehaviour
    {
        const float SizeMeters = 0.75f;
        const float PopSeconds = 0.18f;
        const float FadeSeconds = 0.35f;

        SpriteRenderer picture;
        Transform followed;
        Func<bool> isVisible;
        float height, duration, age;

        /// <summary>Shows Resources texture <paramref name="texturePath"/>; replaces the picture already over this unit.</summary>
        public static void Show(Transform unit, string texturePath, float height, float duration, Func<bool> isVisible)
        {
            var texture = Resources.Load<Texture2D>(texturePath);
            if (unit == null || texture == null || duration <= 0f) return;
            string key = "OverheadEmoji " + unit.GetInstanceID();
            var old = GameObject.Find(key);
            if (old != null) Destroy(old);

            var go = new GameObject(key);
            var emoji = go.AddComponent<OverheadEmoji>();
            emoji.picture = go.AddComponent<SpriteRenderer>();
            emoji.picture.sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), texture.height);
            emoji.picture.sortingOrder = 100;
            emoji.followed = unit;
            emoji.height = height;
            emoji.duration = duration;
            emoji.isVisible = isVisible;
            emoji.Refresh();
        }

        void LateUpdate()
        {
            age += Time.deltaTime;
            Refresh();
        }

        void Refresh()
        {
            if (followed == null || age >= duration)
            {
                Destroy(gameObject);
                return;
            }
            picture.enabled = isVisible == null || isVisible();
            float pop = Mathf.Clamp01(age / PopSeconds);
            float scale = pop < 1f ? Mathf.Sin(pop * Mathf.PI * 0.5f) * 1.12f : Mathf.Lerp(1.12f, 1f, (age - PopSeconds) / PopSeconds);
            transform.localScale = Vector3.one * (SizeMeters * scale);
            transform.position = followed.position + Vector3.up * (height + Mathf.Sin(age * 4f) * 0.04f);
            var cam = Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation;
            picture.color = new Color(1f, 1f, 1f, Mathf.Clamp01((duration - age) / FadeSeconds));
        }

        void OnDestroy()
        {
            if (picture != null && picture.sprite != null) Destroy(picture.sprite);
        }
    }
}