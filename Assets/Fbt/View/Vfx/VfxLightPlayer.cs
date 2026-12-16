using System;
using System.Collections.Generic;
using Fbt.Vfx;
using UnityEngine;
using ParticleSystem = Fbt.Vfx.ParticleSystem;

namespace Fbt.View
{
    /// <summary>
    /// Renders <see cref="RenderDeferredLight"/> (<c>C_OP_RenderDeferredLight</c>) particle lights on a
    /// pool of shadowless URP Point/Spot <see cref="Light"/> components (Forward+ renderer supports all
    /// pooled lights without the 4-light Forward cap).
    /// </summary>
    sealed class VfxLightPlayer
    {
        internal const int MaxLights = 24;
        const float MinRangeMeters = 0.05f;
        const float MaxRangeMeters = 25f;
        const float MaxUnityIntensity = 14f;

        sealed class PooledLight
        {
            public Light Light;
            public Transform Transform;
            public LightType Type = LightType.Point;
            public Color Color;
            public float Range = -1f;
            public float Intensity = -1f;
            public float SpotAngle = -1f;
            public Vector3 Position;
            public Quaternion Rotation = Quaternion.identity;
            public bool HasTransform;
            public bool HasColor;
            public bool Enabled;
        }

        static readonly Comparison<LightInstance> CompareByWeightDescDelegate = CompareByWeightDesc;

        readonly Transform parent;
        readonly List<PooledLight> pool = new List<PooledLight>(MaxLights);
        readonly List<LightInstance> frameLights = new List<LightInstance>(64);

        internal int ActiveLightCount { get; private set; }

        public VfxLightPlayer(Transform parent, int initialPrewarm = 0)
        {
            this.parent = parent;
            if (parent != null && initialPrewarm > 0) Prewarm(initialPrewarm);
        }

        public void Prewarm(int count)
        {
            int target = Mathf.Clamp(count, 0, MaxLights);
            while (pool.Count < target) pool.Add(CreateLight(pool.Count));
        }

        public void BeginFrame() => frameLights.Clear();

        public void Collect(ParticleSystem s, RenderContext ctx)
        {
            if (s.Disabled) return;
            var renderers = s.Definition.Renderers;
            for (int i = 0; i < renderers.Count; i++)
                if (renderers[i] is RenderDeferredLight light)
                    light.Fill(s, ctx, frameLights);
            var children = s.Children;
            for (int c = 0; c < children.Count; c++)
                Collect(children[c], ctx);
        }

        public void EndFrame(int maxActiveLights)
        {
            int limit = Mathf.Clamp(maxActiveLights, 0, MaxLights);
            int used = 0;

            if (limit > 0)
            {
                int count = frameLights.Count;
                if (count > limit)
                    frameLights.Sort(CompareByWeightDescDelegate);

                for (int i = 0; i < count && used < limit; i++)
                {
                    var inst = frameLights[i];
                    float range = Mathf.Clamp(inst.Range * WorldScale.MetersPerUnit, MinRangeMeters, MaxRangeMeters);
                    // Source 2 deferred light alpha scales up to 20–35 on flashes; softly compress high values so
                    // URP inverse-square point lights match Fuyuki's lighting without clipping bloom to solid white.
                    float compressed = inst.Intensity / (1f + inst.Intensity * 0.06f);
                    float unityIntensity = Mathf.Clamp(0.05f * compressed * range * range, 0f, MaxUnityIntensity);
                    if (unityIntensity <= 1e-4f) continue;

                    while (pool.Count <= used) pool.Add(CreateLight(pool.Count));
                    var slot = pool[used++];
                    var light = slot.Light;
                    if (light == null) continue;

                    var type = inst.IsSpot ? LightType.Spot : LightType.Point;
                    if (slot.Type != type) { light.type = type; slot.Type = type; }

                    var color = new Color(inst.Color.X, inst.Color.Y, inst.Color.Z, 1f);
                    if (!slot.HasColor || slot.Color.r != color.r || slot.Color.g != color.g || slot.Color.b != color.b)
                    {
                        light.color = color;
                        slot.Color = color;
                        slot.HasColor = true;
                    }

                    if (slot.Range != range) { light.range = range; slot.Range = range; }
                    if (slot.Intensity != unityIntensity) { light.intensity = unityIntensity; slot.Intensity = unityIntensity; }

                    var pos = VfxPlayer.ToUnity(inst.Position);
                    if (inst.IsSpot)
                    {
                        float spotAngle = Mathf.Clamp(inst.SpotAngle, 1f, 179f);
                        if (slot.SpotAngle != spotAngle) { light.spotAngle = spotAngle; slot.SpotAngle = spotAngle; }
                        var dir = new Vector3(inst.Direction.X, inst.Direction.Z, inst.Direction.Y);
                        if (dir.sqrMagnitude > 1e-6f)
                        {
                            var rot = Quaternion.LookRotation(dir);
                            if (!slot.HasTransform
                                || slot.Position.x != pos.x || slot.Position.y != pos.y || slot.Position.z != pos.z
                                || slot.Rotation.x != rot.x || slot.Rotation.y != rot.y || slot.Rotation.z != rot.z || slot.Rotation.w != rot.w)
                            {
                                slot.Transform.SetPositionAndRotation(pos, rot);
                                slot.Position = pos;
                                slot.Rotation = rot;
                                slot.HasTransform = true;
                            }
                        }
                        else if (!slot.HasTransform || slot.Position.x != pos.x || slot.Position.y != pos.y || slot.Position.z != pos.z)
                        {
                            slot.Transform.position = pos;
                            slot.Position = pos;
                            slot.HasTransform = true;
                        }
                    }
                    else if (!slot.HasTransform || slot.Position.x != pos.x || slot.Position.y != pos.y || slot.Position.z != pos.z)
                    {
                        slot.Transform.position = pos;
                        slot.Position = pos;
                        slot.HasTransform = true;
                    }

                    if (!slot.Enabled) { light.enabled = true; slot.Enabled = true; }
                }
            }

            ActiveLightCount = used;
            for (int i = used; i < pool.Count; i++)
            {
                var slot = pool[i];
                if (slot.Enabled && slot.Light != null)
                {
                    slot.Light.enabled = false;
                    slot.Enabled = false;
                }
            }
        }

        static int CompareByWeightDesc(LightInstance a, LightInstance b) =>
            (b.Intensity * b.Range).CompareTo(a.Intensity * a.Range);

        PooledLight CreateLight(int index)
        {
            var go = new GameObject($"VFX light {index}");
            go.transform.SetParent(parent, false);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.Auto;
            light.enabled = false;
            return new PooledLight { Light = light, Transform = go.transform };
        }

        public void Dispose()
        {
            for (int i = 0; i < pool.Count; i++)
                if (pool[i].Light != null) VfxPlayer.DestroySafe(pool[i].Light.gameObject);
            pool.Clear();
            frameLights.Clear();
        }
    }
}
