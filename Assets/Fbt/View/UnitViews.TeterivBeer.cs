using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        // Bespoke stylized VFX for ItemId.TeterivBeer (Пиво "Тетерiв"):
        // 1. Stencil-masked projected "ТЕТЕРІВ" crest medallion + rotating golden fizz ring on the ground
        //    (drapes cleanly over curbs, sidewalks, stairs, and slopes while heroes stand on top).
        // 2. Continuous rising translucent glossy beer bubbles (world-space upward column tight around the hero).
        // 3. Rising emerald-gold "+" heal crosses so active HP regen reads clearly from MOBA camera.
        // 4. World-space creamy beer-foam fountain burst on activation and amber splash on damage cancel.
        const float BeerGroundDecalHeight = 1.80f;
        static Texture2D beerBubbleTex, beerFoamTex, beerPlusTex, beerGroundRingTex, beerGroundSealTex;
        static Material beerBubbleMat, beerPlusMat, beerFoamMat;
        static readonly int BeerTintId = Shader.PropertyToID("_Tint");

        sealed class TeterivBeerRig
        {
            public GameObject Root;
            public ParticleSystem BubblesPs;
            public ParticleSystem PlusesPs;
            public ParticleSystem FoamBurstPs;
            public ParticleSystem SplashBurstPs;
            public float Phase;
            public float ActiveElapsed;
            public float PopPulse;
            public float LastRemaining;
            public bool Active;
            public bool WasPaused;
        }

        readonly Dictionary<int, TeterivBeerRig> teterivBeerRigs = new Dictionary<int, TeterivBeerRig>(8);
        readonly List<HoverOutlineRenderFeature.GroundDecalEntry> groundDecalDrawList =
            new List<HoverOutlineRenderFeature.GroundDecalEntry>(8);
        readonly List<HoverOutlineRenderFeature.GroundDecalOccluderEntry> groundDecalOccluderList =
            new List<HoverOutlineRenderFeature.GroundDecalOccluderEntry>(8);

        void BeginGroundDecalsFrame()
        {
            groundDecalDrawList.Clear();
            groundDecalOccluderList.Clear();
        }

        void CommitGroundDecalsFrame()
        {
            if (groundDecalDrawList.Count == 0)
            {
                HoverOutlineRenderFeature.ClearGroundDecals();
                return;
            }
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.Transform == null || e.HiddenByFog || e.MeshHidden || e.UsingTranslucentMaterials
                    || e.Renderers == null || e.Renderers.Length == 0 || !e.Transform.gameObject.activeInHierarchy)
                    continue;
                var pos = e.Transform.position;
                bool nearAny = false;
                for (int d = 0; d < groundDecalDrawList.Count; d++)
                {
                    var dec = groundDecalDrawList[d];
                    float dx = pos.x - dec.Center.x;
                    float dz = pos.z - dec.Center.z;
                    float reach = dec.Diameter * 0.5f + 1.4f;
                    if (dx * dx + dz * dz <= reach * reach && Mathf.Abs(pos.y - dec.Center.y) <= dec.Height * 0.5f + 2.5f)
                    {
                        nearAny = true;
                        break;
                    }
                }
                if (nearAny)
                    groundDecalOccluderList.Add(new HoverOutlineRenderFeature.GroundDecalOccluderEntry { Renderers = e.Renderers, Skip = e.Ring });
            }
            HoverOutlineRenderFeature.SetGroundDecals(groundDecalDrawList, groundDecalOccluderList);
        }

        static bool EnsureTeterivBeerAssets()
        {
            if (beerBubbleMat != null && beerPlusMat != null && beerFoamMat != null
                && beerGroundRingTex != null)
                return true;

            var shader = Shader.Find("Fbt/ShinParticle");
            if (shader == null)
            {
                var refMat = Resources.Load<Material>("Vfx/ShinParticleRef");
                if (refMat != null) shader = refMat.shader;
            }
            if (shader == null) return false;

            if (beerBubbleTex == null) beerBubbleTex = BuildBeerBubbleTexture(64);
            if (beerFoamTex == null) beerFoamTex = BuildBeerFoamTexture(64);
            if (beerPlusTex == null) beerPlusTex = BuildBeerPlusTexture(64);
            if (beerGroundRingTex == null) beerGroundRingTex = BuildBeerGroundRingTexture(128);
            if (beerGroundSealTex == null) beerGroundSealTex = Resources.Load<Texture2D>("Vfx/teteriv_ground_seal");

            if (beerBubbleMat == null)
                beerBubbleMat = MakeBeerMat(shader, beerBubbleTex, new Color(1.55f, 1.38f, 1.05f, 1f), additive: false, queue: 3046);
            if (beerPlusMat == null)
                beerPlusMat = MakeBeerMat(shader, beerPlusTex, new Color(2.15f, 2.35f, 1.45f, 1f), additive: true, queue: 3048);
            if (beerFoamMat == null)
                beerFoamMat = MakeBeerMat(shader, beerFoamTex, new Color(1.45f, 1.32f, 1.05f, 1f), additive: false, queue: 3047);

            return true;
        }

        static Material MakeBeerMat(Shader shader, Texture2D tex, Color hdrTint, bool additive, int queue)
        {
            var mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, renderQueue = queue };
            mat.SetTexture("_MainTex", tex);
            mat.SetColor(BeerTintId, hdrTint);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            return mat;
        }

        static Texture2D BuildBeerBubbleTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "TeterivBeerBubble",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 0.90f) { px[y * size + x] = Color.clear; continue; }

                float outerFade = Mathf.Clamp01((0.90f - r) / 0.14f);
                float rim = Mathf.Exp(-Mathf.Pow((r - 0.72f) / 0.14f, 2f));
                float body = 0.24f * Mathf.Clamp01(1f - r * r);

                // Glossy top-left highlight & warm lower-right beer refraction bounce.
                float hx = u + 0.30f, hy = v - 0.30f;
                float spec = Mathf.Exp(-(hx * hx + hy * hy) / 0.042f);
                float bx = u - 0.25f, by = v + 0.28f;
                float bounce = 0.42f * Mathf.Exp(-(bx * bx + by * by) / 0.11f);

                float alpha = Mathf.Clamp01((body + rim * 0.82f + spec * 0.95f + bounce * 0.35f) * outerFade);
                var amber = new Color(1.0f, 0.76f, 0.24f, 1f);
                var cream = new Color(1.0f, 0.98f, 0.88f, 1f);
                float whiteMix = Mathf.Clamp01(spec * 0.92f + rim * 0.32f);
                var col = Color.Lerp(amber, cream, whiteMix);
                col.a = alpha;
                px[y * size + x] = col;
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D BuildBeerFoamTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "TeterivBeerFoam",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float ang = Mathf.Atan2(v, u);
                float r = Mathf.Sqrt(u * u + v * v);
                float edge = 0.84f + 0.07f * Mathf.Sin(ang * 5f + 0.7f) + 0.04f * Mathf.Cos(ang * 3f - 1.1f);
                float d = r / edge;
                if (d >= 1f) { px[y * size + x] = Color.clear; continue; }

                float falloff = 1f - d * d;
                float alpha = falloff * falloff * 0.95f;
                float warmShade = Mathf.Clamp01(0.5f - v * 0.35f + d * 0.35f);
                var col = Color.Lerp(new Color(1.0f, 0.97f, 0.86f, 1f), new Color(0.98f, 0.76f, 0.30f, 1f), warmShade * 0.55f);
                col.a = alpha;
                px[y * size + x] = col;
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D BuildBeerPlusTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "TeterivBeerPlus",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 0.95f) { px[y * size + x] = Color.clear; continue; }

                float outerFade = Mathf.Clamp01((0.95f - r) / 0.25f);
                // Distance to rounded "+" cross arms.
                float dVert = Mathf.Max(Mathf.Abs(u) - 0.14f, Mathf.Abs(v) - 0.52f);
                float dHoriz = Mathf.Max(Mathf.Abs(v) - 0.14f, Mathf.Abs(u) - 0.52f);
                float dCross = Mathf.Min(dVert, dHoriz);
                float crossCore = Mathf.Clamp01((0.06f - dCross) / 0.12f);
                float crossHalo = Mathf.Exp(-Mathf.Max(0f, dCross) * 5.2f) * 0.55f * outerFade;
                float alpha = Mathf.Clamp01(Mathf.Max(crossCore, crossHalo));

                var col = Color.Lerp(new Color(0.95f, 0.86f, 0.32f, 1f), new Color(0.72f, 1.0f, 0.62f, 1f), crossCore);
                col.a = alpha;
                px[y * size + x] = col;
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D BuildBeerGroundRingTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "TeterivBeerGroundRing",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 0.96f) { px[y * size + x] = Color.clear; continue; }

                float ang = Mathf.Atan2(v, u);
                float outerFade = Mathf.Clamp01((0.96f - r) / 0.12f);
                float mainRing = Mathf.Exp(-Mathf.Pow((r - 0.78f) / 0.065f, 2f));
                float innerRing = 0.55f * Mathf.Exp(-Mathf.Pow((r - 0.54f) / 0.055f, 2f));
                float fillGlow = 0.16f * Mathf.Clamp01(1f - r / 0.82f);

                // Carbonated foam sparkles along the outer rim.
                float fizzWave = 0.5f + 0.5f * Mathf.Sin(ang * 14f);
                float frothRing = 0.45f * fizzWave * Mathf.Exp(-Mathf.Pow((r - 0.75f - 0.03f * Mathf.Sin(ang * 7f)) / 0.045f, 2f));

                float intensity = Mathf.Clamp01((mainRing * 0.95f + innerRing + fillGlow + frothRing) * outerFade);
                var col = Color.Lerp(new Color(0.95f, 0.55f, 0.10f, 1f), new Color(1.0f, 0.93f, 0.62f, 1f), Mathf.Clamp01(mainRing + frothRing));
                col.a = intensity;
                px[y * size + x] = col;
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        TeterivBeerRig GetOrCreateTeterivBeerRig(Entry e, int unitId)
        {
            if (teterivBeerRigs.TryGetValue(unitId, out var existing) && existing != null && existing.Root != null)
                return existing;
            if (!EnsureTeterivBeerAssets()) return null;

            // Keep rig under UnitViews (world orientation) so hero yaw turns never whip particles.
            var root = new GameObject($"TeterivBeerFx_{unitId}");
            root.transform.SetParent(transform, false);
            root.transform.SetPositionAndRotation(e.Transform.position, Quaternion.identity);

            var bubblesPs = CreateBeerBubblesPs(root.transform);
            var plusesPs = CreateBeerPlusesPs(root.transform);
            var foamBurstPs = CreateBeerFoamBurstPs(root.transform, "BeerFoamPop", upward: true);
            var splashBurstPs = CreateBeerFoamBurstPs(root.transform, "BeerCancelSplash", upward: false);

            var rig = new TeterivBeerRig
            {
                Root = root,
                BubblesPs = bubblesPs,
                PlusesPs = plusesPs,
                FoamBurstPs = foamBurstPs,
                SplashBurstPs = splashBurstPs,
            };
            teterivBeerRigs[unitId] = rig;
            return rig;
        }

        static ParticleSystem CreateBeerBubblesPs(Transform parent)
        {
            var go = new GameObject("BeerBubbles");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.15f, 1.75f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.86f, 0.34f, 0.92f),
                new Color(1.0f, 0.96f, 0.72f, 0.96f));
            main.maxParticles = 48;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 24f;

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 3f;
            sh.radius = 0.30f;
            sh.radiusThickness = 0.85f;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.08f;
            noise.frequency = 2.4f;
            noise.scrollSpeed = 1.2f;
            noise.octaveCount = 2;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.88f, 0.40f), 0f), new GradientColorKey(new Color(1f, 0.97f, 0.78f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.14f), new GradientAlphaKey(0.88f, 0.78f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.35f),
                new Keyframe(0.18f, 1.0f),
                new Keyframe(0.82f, 1.08f),
                new Keyframe(1f, 0.10f)));

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = beerBubbleMat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            return ps;
        }

        static ParticleSystem CreateBeerPlusesPs(Transform parent)
        {
            var go = new GameObject("BeerHealPluses");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.70f, 0f);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.60f, 0.90f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.85f, 1.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.23f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.55f, 1.0f, 0.45f, 0.92f),
                new Color(1.0f, 0.90f, 0.35f, 0.92f));
            main.maxParticles = 16;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 6.5f;

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 2f;
            sh.radius = 0.34f;
            sh.radiusThickness = 0.75f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(0.65f, 1f, 0.52f), 0f), new GradientColorKey(new Color(1f, 0.92f, 0.42f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.16f), new GradientAlphaKey(0.75f, 0.72f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.4f),
                new Keyframe(0.22f, 1.0f),
                new Keyframe(0.80f, 0.92f),
                new Keyframe(1f, 0.25f)));

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = beerPlusMat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            return ps;
        }

        static ParticleSystem CreateBeerFoamBurstPs(Transform parent, string name, bool upward)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, upward ? 1.15f : 1.05f, 0f);
            go.transform.localRotation = upward ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = upward
                ? new ParticleSystem.MinMaxCurve(0.35f, 0.58f)
                : new ParticleSystem.MinMaxCurve(0.25f, 0.42f);
            main.startSpeed = upward
                ? new ParticleSystem.MinMaxCurve(1.6f, 2.9f)
                : new ParticleSystem.MinMaxCurve(1.7f, 2.8f);
            main.startSize = upward
                ? new ParticleSystem.MinMaxCurve(0.11f, 0.23f)
                : new ParticleSystem.MinMaxCurve(0.10f, 0.20f);
            main.gravityModifier = upward ? 0.65f : 1.05f;
            main.startColor = upward
                ? new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.96f, 0.82f, 0.96f), new Color(1.0f, 0.80f, 0.28f, 0.92f))
                : new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.74f, 0.18f, 0.92f), new Color(1.0f, 0.94f, 0.72f, 0.88f));
            main.maxParticles = 32;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 0f;

            var sh = ps.shape;
            sh.enabled = true;
            if (upward)
            {
                sh.shapeType = ParticleSystemShapeType.Cone;
                sh.angle = 24f;
                sh.radius = 0.14f;
            }
            else
            {
                sh.shapeType = ParticleSystemShapeType.Sphere;
                sh.radius = 0.20f;
            }

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.82f, 0.32f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.85f, 0.45f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.25f, 1.05f),
                new Keyframe(1f, 0.20f)));

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = beerFoamMat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            return ps;
        }

        void TriggerTeterivBeerUse(Entry e, Unit unit)
        {
            if (e == null || unit == null || e.Transform == null) return;
            var rig = GetOrCreateTeterivBeerRig(e, unit.Id);
            if (rig == null) return;
            rig.Root.transform.position = e.Transform.position;
            rig.PopPulse = 1f;
            rig.FoamBurstPs?.Emit(16);
        }

        void UpdateTeterivBeerFx(Entry e, Unit unit, bool hidden, bool worldPaused)
        {
            if (e == null || unit == null || e.Transform == null) return;
            var mod = TeterivBeerModifier.Of(unit);
            bool active = !hidden && !e.MeshHidden && unit.IsAlive && mod != null;

            if (!active && !teterivBeerRigs.ContainsKey(unit.Id)) return;
            var rig = GetOrCreateTeterivBeerRig(e, unit.Id);
            if (rig == null) return;

            var targetPos = e.Transform.position;
            bool teleported = rig.Active && (targetPos - rig.Root.transform.position).sqrMagnitude > 9f;
            rig.Root.transform.position = targetPos;
            if (teleported)
            {
                rig.BubblesPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                rig.PlusesPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (active) { rig.BubblesPs.Play(); rig.PlusesPs.Play(); }
            }

            float simSpeed = Mathf.Max(0.001f, unit.TimeScale);
            if (worldPaused)
            {
                if (!rig.WasPaused)
                {
                    PauseBeerPs(rig.BubblesPs, true);
                    PauseBeerPs(rig.PlusesPs, true);
                    PauseBeerPs(rig.FoamBurstPs, true);
                    PauseBeerPs(rig.SplashBurstPs, true);
                    rig.WasPaused = true;
                }
                if (active)
                    PushTeterivGroundDecals(rig, targetPos, mod.Remaining);
                return;
            }
            if (rig.WasPaused)
            {
                PauseBeerPs(rig.BubblesPs, false);
                PauseBeerPs(rig.PlusesPs, false);
                PauseBeerPs(rig.FoamBurstPs, false);
                PauseBeerPs(rig.SplashBurstPs, false);
                rig.WasPaused = false;
            }

            SetBeerPsSpeed(rig.BubblesPs, simSpeed);
            SetBeerPsSpeed(rig.PlusesPs, simSpeed);
            SetBeerPsSpeed(rig.FoamBurstPs, simSpeed);
            SetBeerPsSpeed(rig.SplashBurstPs, simSpeed);

            if (active)
            {
                if (!rig.Active)
                {
                    rig.Active = true;
                    rig.ActiveElapsed = 0f;
                    rig.PopPulse = Mathf.Max(rig.PopPulse, 1f);
                    rig.BubblesPs.Play();
                    rig.PlusesPs.Play();
                }
                float dt = frameDt * simSpeed;
                rig.Phase += dt;
                rig.ActiveElapsed += dt;
                rig.PopPulse = Mathf.Max(0f, rig.PopPulse - dt / 0.34f);
                rig.LastRemaining = mod.Remaining;

                PushTeterivGroundDecals(rig, targetPos, mod.Remaining);
            }
            else if (rig.Active)
            {
                bool cancelledEarly = !hidden && !e.MeshHidden && unit.IsAlive && rig.LastRemaining > 0.22f;
                rig.Active = false;
                rig.LastRemaining = 0f;
                rig.PopPulse = 0f;
                if (hidden || e.MeshHidden || !unit.IsAlive)
                {
                    rig.BubblesPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    rig.PlusesPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    rig.FoamBurstPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    rig.SplashBurstPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
                else
                {
                    rig.BubblesPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    rig.PlusesPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    if (cancelledEarly) rig.SplashBurstPs?.Emit(14);
                }
            }
        }

        void PushTeterivGroundDecals(TeterivBeerRig rig, Vector3 unitPos, float remaining)
        {
            float fadeIn = Mathf.Clamp01(rig.ActiveElapsed / 0.16f);
            float fadeOut = Mathf.Clamp01(remaining / 0.30f);
            float breath = 1f + 0.035f * Mathf.Sin(rig.Phase * 6.5f);
            float popScale = 1f + 0.15f * Mathf.Sin(rig.PopPulse * Mathf.PI);
            var center = new Vector3(unitPos.x, WorldScale.GroundY(unitPos.x, unitPos.z), unitPos.z);

            if (beerGroundRingTex != null)
            {
                float ringAlpha = fadeIn * fadeOut * (0.68f + 0.32f * rig.PopPulse);
                groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = center,
                    Diameter = 1.56f * breath * popScale,
                    Height = BeerGroundDecalHeight,
                    YawDeg = rig.Phase * 46f,
                    Texture = beerGroundRingTex,
                    Tint = new Color(2.2f, 1.70f, 0.65f, ringAlpha),
                    Additive = true,
                });
            }

            if (beerGroundSealTex != null)
            {
                var cam = Camera.main;
                float camYaw = cam != null ? Mathf.Atan2(cam.transform.forward.x, cam.transform.forward.z) * Mathf.Rad2Deg : 0f;
                float sealAlpha = fadeIn * fadeOut * 0.88f;
                float popBoost = 1f + 0.25f * rig.PopPulse;
                groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                {
                    Center = center,
                    Diameter = 1.38f * breath * popScale,
                    Height = BeerGroundDecalHeight,
                    YawDeg = camYaw,
                    Texture = beerGroundSealTex,
                    Tint = new Color(1.12f * popBoost, 1.08f * popBoost, 1.02f * popBoost, sealAlpha),
                    Additive = false,
                });
            }
        }

        static void PauseBeerPs(ParticleSystem ps, bool pause)
        {
            if (ps == null) return;
            if (pause) ps.Pause(true);
            else if (ps.isPaused) ps.Play(true);
        }

        static void SetBeerPsSpeed(ParticleSystem ps, float speed)
        {
            if (ps == null) return;
            var main = ps.main;
            if (!Mathf.Approximately(main.simulationSpeed, speed))
                main.simulationSpeed = speed;
        }

        void CleanupTeterivBeerRig(int unitId)
        {
            if (!teterivBeerRigs.TryGetValue(unitId, out var rig) || rig == null) return;
            rig.Active = false;
            rig.LastRemaining = 0f;
            rig.PopPulse = 0f;
            rig.WasPaused = false;
            rig.BubblesPs?.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            rig.PlusesPs?.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            rig.FoamBurstPs?.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            rig.SplashBurstPs?.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void ClearTeterivBeerFx()
        {
            foreach (var rig in teterivBeerRigs.Values)
                if (rig?.Root != null) Destroy(rig.Root);
            teterivBeerRigs.Clear();
            groundDecalDrawList.Clear();
            groundDecalOccluderList.Clear();
            HoverOutlineRenderFeature.ClearGroundDecals();
        }

        static void DisposeSharedTeterivBeerAssets()
        {
            DestroyRuntimeObj(ref beerBubbleTex);
            DestroyRuntimeObj(ref beerFoamTex);
            DestroyRuntimeObj(ref beerPlusTex);
            DestroyRuntimeObj(ref beerGroundRingTex);
            beerGroundSealTex = null;
            DestroyRuntimeObj(ref beerBubbleMat);
            DestroyRuntimeObj(ref beerPlusMat);
            DestroyRuntimeObj(ref beerFoamMat);
        }
    }
}
