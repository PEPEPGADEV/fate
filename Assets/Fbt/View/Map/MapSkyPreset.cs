using UnityEngine;

namespace Fbt.View
{
    /// <summary>Time-of-day lighting, ambient, fog, background, and night-lamp intensity preset.</summary>
    [CreateAssetMenu(menuName = "Fbt/Map/Sky Preset", fileName = "SkyPreset")]
    public sealed class MapSkyPreset : ScriptableObject
    {
        public string PresetName = "day";
        [Tooltip("Unity Euler pitch/yaw (derived from Godot MapSky (-rx, -ry)).")]
        public Vector2 SunAngles = new Vector2(55f, -35f);
        public Color SunColor = Color.white;
        public float SunIntensity = 1f;
        public Color AmbientColor = new Color(0.75f, 0.78f, 0.85f, 1f);
        public float AmbientIntensity = 0.7f;
        public Color BackgroundColor = new Color(0.09f, 0.1f, 0.12f, 1f);
        public Color FogColor = new Color(0.75f, 0.82f, 0.9f, 1f);
        public float FogDensity = 0f;
        [Range(0f, 1f)]
        public float LampShare = 0f;
    }
}
