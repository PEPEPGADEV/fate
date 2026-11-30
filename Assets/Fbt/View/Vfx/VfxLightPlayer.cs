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
        const int MaxLights = 24;
        const float MinRangeMeters = 0.05f;
        const float MaxRangeMeters = 25f;
        const float MaxUnityIntensity = 14f;

        readonly Transform parent;
        readonly List<Light> pool = new List<Light>(MaxLights);
        readonly List<LightInstance> frameLights = new List<LightInstance>(64);

        public VfxLightPlayer(Transform parent) => this.parent = parent;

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

        public void EndFrame()
        {
            int count = frameLights.Count;
            if (count > MaxLights)
            {
                frameLights.Sort(CompareByWeightDesc);
                count = MaxLights;
            }
            while (pool.Count < count) pool.Add(CreateLight(pool.Count));

            for (int i = 0; i < count; i++)
            {
                var inst = frameLights[i];
                var light = pool[i];
                float range = Mathf.Clamp(inst.Range * WorldScale.MetersPerUnit, MinRangeMeters, MaxRangeMeters);
                // Source 2 deferred light alpha scales up to 20–35 on flashes; softly compress high values so
                // URP inverse-square point lights match Fuyuki's lighting without clipping bloom to solid white.
                float compressed = inst.Intensity / (1f + inst.Intensity * 0.06f);
                float unityIntensity = Mathf.Clamp(0.05f * compressed * range * range, 0f, MaxUnityIntensity);

                light.type = inst.IsSpot ? LightType.Spot : LightType.Point;
                light.color = new Color(inst.Color.X, inst.Color.Y, inst.Color.Z, 1f);
                light.range = range;
                light.intensity = unityIntensity;
                var tr = light.transform;
                tr.position = VfxPlayer.ToUnity(inst.Position);
                if (inst.IsSpot)
                {
                    light.spotAngle = Mathf.Clamp(inst.SpotAngle, 1f, 179f);
                    var dir = new Vector3(inst.Direction.X, inst.Direction.Z, inst.Direction.Y);
                    if (dir.sqrMagnitude > 1e-6f) tr.rotation = Quaternion.LookRotation(dir);
                }
                if (!light.enabled) light.enabled = true;
            }

            for (int i = count; i < pool.Count; i++)
                if (pool[i] != null && pool[i].enabled)
                    pool[i].enabled = false;
        }

        static int CompareByWeightDesc(LightInstance a, LightInstance b) =>
            (b.Intensity * b.Range).CompareTo(a.Intensity * a.Range);

        Light CreateLight(int index)
        {
            var go = new GameObject($"VFX light {index}");
            go.transform.SetParent(parent, false);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.Auto;
            light.enabled = false;
            return light;
        }

        public void Dispose()
        {
            for (int i = 0; i < pool.Count; i++)
                if (pool[i] != null) UnityEngine.Object.Destroy(pool[i].gameObject);
            pool.Clear();
            frameLights.Clear();
        }
    }
}
