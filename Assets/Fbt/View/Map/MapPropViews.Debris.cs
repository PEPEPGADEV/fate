using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    internal sealed partial class MapPropViews
    {
        const int MaxDebrisPieces = 128;

        enum DebrisShape : byte
        {
            Rock = 0,
            Slab = 1,
            Plank = 2,
            Wedge = 3,
            Rod = 4,
        }

        enum DebrisMat : byte
        {
            AsphaltDark = 0,
            ConcretePale = 1,
            GraniteMid = 2,
            SoilEarth = 3,
            CrimsonCore = 4,
            WoodCedar = 5,
            IronDark = 6,
            SteelGalv = 7,
            ChromeBright = 8,
            RubberBlack = 9,
            HydrantRed = 10,
            WaterMist = 11,
            ConeOrange = 12,
            GlassGlow = 13,
            VendingWhite = 14,
            BarkBrown = 15,
            LeafBlossom = 16,
            Count = 17,
        }

        struct DebrisPiece
        {
            public bool Active;
            public GameObject Go;
            public Transform Tr;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public Vector3 Pos;
            public Vector3 Vel;
            public Vector3 AngVel;
            public Vector3 BaseScale;
            public float Age;
            public float Life;
            public float GroundOffset;
            public float Restitution;
            public float Gravity;
            public int Bounces;
        }

        GameObject debrisRootGo;
        Mesh[] debrisMeshes;
        Material[] debrisMats;
        DebrisPiece[] debrisPool;
        int debrisCursor;
        uint debrisRng = 0x51A7F3C1u;

        float NextDebrisRand()
        {
            uint x = debrisRng;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            debrisRng = x != 0u ? x : 0xA341316Cu;
            return (debrisRng & 0x00FFFFFFu) / 16777216f;
        }

        float DebrisRange(float min, float max) => min + (max - min) * NextDebrisRand();

        void EnsureDebrisAssets()
        {
            if (debrisRootGo == null)
            {
                debrisRootGo = new GameObject("MapPropViews_Debris") { hideFlags = HideFlags.DontSave };
                if (rootGo != null) debrisRootGo.transform.SetParent(rootGo.transform, false);
            }
            if (debrisMeshes == null)
            {
                debrisMeshes = new[]
                {
                    BuildFacetedRockMesh(),
                    BuildFracturedSlabMesh(),
                    BuildShardPlankMesh(),
                    BuildShardWedgeMesh(),
                    BuildShardRodMesh(),
                };
                for (int i = 0; i < debrisMeshes.Length; i++) ownedMeshes.Add(debrisMeshes[i]);
            }
            if (debrisMats == null)
            {
                debrisMats = new Material[(int)DebrisMat.Count];
                debrisMats[(int)DebrisMat.AsphaltDark]  = CreateLitMat("Debris_Asphalt",   new Color(0.14f, 0.15f, 0.18f, 1f), metallic: 0.04f, smoothness: 0.16f);
                debrisMats[(int)DebrisMat.ConcretePale] = CreateLitMat("Debris_Concrete",  new Color(0.56f, 0.58f, 0.62f, 1f), metallic: 0.05f, smoothness: 0.22f);
                debrisMats[(int)DebrisMat.GraniteMid]   = CreateLitMat("Debris_Granite",   new Color(0.32f, 0.34f, 0.39f, 1f), metallic: 0.10f, smoothness: 0.28f);
                debrisMats[(int)DebrisMat.SoilEarth]    = CreateLitMat("Debris_Soil",      new Color(0.30f, 0.23f, 0.18f, 1f), metallic: 0.02f, smoothness: 0.12f);
                debrisMats[(int)DebrisMat.CrimsonCore]  = CreateLitMat("Debris_Crimson",   new Color(0.24f, 0.12f, 0.14f, 1f), metallic: 0.22f, smoothness: 0.38f);
                debrisMats[(int)DebrisMat.WoodCedar]    = CreateLitMat("Debris_Wood",      new Color(0.56f, 0.40f, 0.25f, 1f), metallic: 0.04f, smoothness: 0.22f);
                debrisMats[(int)DebrisMat.IronDark]     = CreateLitMat("Debris_Iron",      new Color(0.24f, 0.27f, 0.32f, 1f), metallic: 0.76f, smoothness: 0.50f);
                debrisMats[(int)DebrisMat.SteelGalv]    = CreateLitMat("Debris_Steel",     new Color(0.42f, 0.47f, 0.54f, 1f), metallic: 0.68f, smoothness: 0.58f);
                debrisMats[(int)DebrisMat.ChromeBright] = CreateLitMat("Debris_Chrome",    new Color(0.78f, 0.84f, 0.92f, 1f), metallic: 0.86f, smoothness: 0.80f);
                debrisMats[(int)DebrisMat.RubberBlack]  = CreateLitMat("Debris_Rubber",    new Color(0.10f, 0.11f, 0.13f, 1f), metallic: 0.04f, smoothness: 0.18f);
                debrisMats[(int)DebrisMat.HydrantRed]   = CreateLitMat("Debris_Hydrant",   new Color(0.78f, 0.16f, 0.14f, 1f), metallic: 0.28f, smoothness: 0.60f);
                debrisMats[(int)DebrisMat.WaterMist]    = CreateLitMat("Debris_Water",     new Color(0.76f, 0.92f, 1.00f, 1f), metallic: 0.10f, smoothness: 0.90f);
                debrisMats[(int)DebrisMat.ConeOrange]   = CreateLitMat("Debris_Cone",      new Color(0.95f, 0.38f, 0.08f, 1f), metallic: 0.06f, smoothness: 0.48f);
                debrisMats[(int)DebrisMat.GlassGlow]    = CreateLitMat("Debris_Glass",     new Color(0.88f, 0.94f, 1.00f, 1f), metallic: 0.20f, smoothness: 0.94f);
                debrisMats[(int)DebrisMat.VendingWhite] = CreateLitMat("Debris_VendWhite", new Color(0.88f, 0.90f, 0.93f, 1f), metallic: 0.35f, smoothness: 0.66f);
                debrisMats[(int)DebrisMat.BarkBrown]    = CreateLitMat("Debris_Bark",      new Color(0.32f, 0.23f, 0.16f, 1f), metallic: 0.02f, smoothness: 0.15f);
                debrisMats[(int)DebrisMat.LeafBlossom]  = CreateLitMat("Debris_Leaf",      new Color(0.86f, 0.56f, 0.64f, 1f), metallic: 0.02f, smoothness: 0.24f);
            }
            if (debrisPool == null)
                debrisPool = new DebrisPiece[MaxDebrisPieces];
        }

        void SpawnDebrisPiece(
            DebrisShape shape, DebrisMat mat, Vector3 pos, Vector3 vel,
            Vector3 scale, float life, float restitution = 0.38f, float gravity = 23.5f)
        {
            EnsureDebrisAssets();
            int idx = debrisCursor;
            debrisCursor = (debrisCursor + 1) % MaxDebrisPieces;
            ref var p = ref debrisPool[idx];

            if (p.Go == null)
            {
                var go = new GameObject($"Debris_{idx}") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(debrisRootGo.transform, false);
                p.Go = go;
                p.Tr = go.transform;
                p.Filter = go.AddComponent<MeshFilter>();
                p.Renderer = go.AddComponent<MeshRenderer>();
                p.Renderer.shadowCastingMode = ShadowCastingMode.On;
                p.Renderer.receiveShadows = true;
            }

            p.Active = true;
            p.Filter.sharedMesh = debrisMeshes[(int)shape];
            p.Renderer.sharedMaterial = debrisMats[(int)mat];
            p.Pos = pos;
            p.Vel = vel;
            p.AngVel = new Vector3(DebrisRange(-680f, 680f), DebrisRange(-680f, 680f), DebrisRange(-680f, 680f));
            p.BaseScale = scale;
            p.Age = 0f;
            p.Life = Mathf.Max(0.25f, life);
            p.GroundOffset = Mathf.Clamp(Mathf.Min(scale.x, Mathf.Min(scale.y, scale.z)) * 0.42f, 0.03f, 0.22f);
            p.Restitution = restitution;
            p.Gravity = gravity;
            p.Bounces = 0;

            p.Tr.SetPositionAndRotation(pos, Quaternion.Euler(DebrisRange(0f, 360f), DebrisRange(0f, 360f), DebrisRange(0f, 360f)));
            p.Tr.localScale = scale;
            if (!p.Go.activeSelf) p.Go.SetActive(true);
        }

        void StepDebris(float dt, bool inArena)
        {
            if (debrisPool == null) return;
            if (debrisRootGo != null && debrisRootGo.activeSelf != inArena)
                debrisRootGo.SetActive(inArena);
            if (!inArena || dt <= 1e-6f) return;

            for (int i = 0; i < debrisPool.Length; i++)
            {
                ref var p = ref debrisPool[i];
                if (!p.Active) continue;

                p.Age += dt;
                if (p.Age >= p.Life)
                {
                    p.Active = false;
                    if (p.Go != null) p.Go.SetActive(false);
                    continue;
                }

                p.Vel.y -= p.Gravity * dt;
                p.Pos += p.Vel * dt;

                float floorY = SamplePropGroundY(p.Pos.x, p.Pos.z) + p.GroundOffset;
                if (p.Pos.y <= floorY)
                {
                    p.Pos.y = floorY;
                    if (p.Vel.y < -1.1f && p.Bounces < 3)
                    {
                        p.Vel.y = -p.Vel.y * p.Restitution;
                        p.Vel.x *= 0.66f;
                        p.Vel.z *= 0.66f;
                        p.AngVel *= 0.62f;
                        p.Bounces++;
                    }
                    else
                    {
                        p.Vel.y = 0f;
                        p.Vel.x *= Mathf.Max(0f, 1f - 9f * dt);
                        p.Vel.z *= Mathf.Max(0f, 1f - 9f * dt);
                        p.AngVel *= Mathf.Max(0f, 1f - 10f * dt);
                    }
                }

                p.Tr.position = p.Pos;
                p.Tr.Rotate(p.AngVel * dt, Space.World);

                float remFrac = 1f - (p.Age / p.Life);
                float scaleMul = remFrac < 0.28f ? Mathf.Clamp01(remFrac / 0.28f) : 1f;
                p.Tr.localScale = p.BaseScale * scaleMul;
            }
        }

        void ClearDebrisOnly()
        {
            if (debrisPool == null) return;
            for (int i = 0; i < debrisPool.Length; i++)
            {
                debrisPool[i].Active = false;
                if (debrisPool[i].Go != null) debrisPool[i].Go.SetActive(false);
            }
        }

        void DisposeDebrisAssets()
        {
            ClearDebrisOnly();
            SafeDestroy(debrisRootGo);
            debrisRootGo = null;
            debrisMeshes = null;
            debrisMats = null;
            debrisPool = null;
        }

        /// <summary>
        /// Spawns realistic 3D shattering shards when a launched street prop hits an enemy and breaks
        /// (or lighter scuff/bumper debris when a Car slams or a small prop lands intact).
        /// </summary>
        internal void SpawnPropImpactVisuals(MapPropKind kind, Vector3 pos, Quaternion moveRot, bool shattered, Color tint)
        {
            var fwd = moveRot * Vector3.forward;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            var right = Vector3.Cross(Vector3.up, fwd).normalized;

            if (!shattered)
            {
                var burst = VfxPlayer.Play(AbilityVisual.MetalBatBlinkMdx, pos, moveRot);
                if (burst != null)
                {
                    burst.SetUniformScale(kind == MapPropKind.Car || kind == MapPropKind.Tree ? 1.20f : 0.72f);
                    if (tint != Color.white) burst.SetTint(tint);
                }

                if (kind == MapPropKind.Car)
                {
                    // Cars remain intact on the street, but still spray violent chrome/glass/asphalt crash debris!
                    for (int i = 0; i < 12; i++)
                    {
                        var dir = (fwd * DebrisRange(-0.45f, 1.05f) + right * DebrisRange(-0.95f, 0.95f)).normalized;
                        var vel = dir * DebrisRange(3.2f, 9.4f) + Vector3.up * DebrisRange(2.4f, 6.8f);
                        bool glass = (i % 3) == 0;
                        bool rock = (i % 3) == 1;
                        var shape = glass ? DebrisShape.Wedge : rock ? DebrisShape.Rock : DebrisShape.Plank;
                        var mat = glass ? DebrisMat.GlassGlow : rock ? DebrisMat.AsphaltDark : DebrisMat.ChromeBright;
                        var sc = glass ? new Vector3(0.14f, 0.05f, 0.16f) : new Vector3(0.18f, 0.12f, 0.22f) * DebrisRange(0.7f, 1.3f);
                        SpawnDebrisPiece(shape, mat, pos + dir * DebrisRange(0.15f, 0.55f), vel, sc, DebrisRange(0.85f, 1.45f));
                    }
                }
                else
                {
                    // Light gravel scuff when a small prop lands intact (miss/wall).
                    for (int i = 0; i < 5; i++)
                    {
                        var dir = (fwd * DebrisRange(-0.3f, 0.9f) + right * DebrisRange(-0.8f, 0.8f)).normalized;
                        var vel = dir * DebrisRange(1.8f, 4.6f) + Vector3.up * DebrisRange(1.4f, 3.6f);
                        SpawnDebrisPiece(DebrisShape.Rock, (i & 1) == 0 ? DebrisMat.AsphaltDark : DebrisMat.ConcretePale,
                            pos, vel, Vector3.one * DebrisRange(0.08f, 0.14f), DebrisRange(0.55f, 0.95f));
                    }
                }
                return;
            }

            // FULL 3D SHATTER EXPLOSION ON ENEMY HIT (crisp tight flash so the 3D flying shards dominate silhouette)!
            var impactFx = VfxPlayer.Play(AbilityVisual.MetalBatBlinkMdx, pos, moveRot);
            if (impactFx != null)
            {
                impactFx.SetUniformScale(kind == MapPropKind.Tree || kind == MapPropKind.VendingMachine ? 0.78f : 0.58f);
                if (tint != Color.white) impactFx.SetTint(tint);
            }
            var sparksFx = VfxPlayer.Play(AbilityVisual.MetalBatBatBurstMdx, pos, moveRot);
            if (sparksFx != null)
            {
                sparksFx.SetUniformScale(kind == MapPropKind.Tree || kind == MapPropKind.VendingMachine ? 0.76f : 0.60f);
                if (tint != Color.white) sparksFx.SetTint(tint);
            }

            int count = kind switch
            {
                MapPropKind.Tree => 20,
                MapPropKind.VendingMachine => 18,
                MapPropKind.Hydrant => 18,
                MapPropKind.Bench => 17,
                MapPropKind.Crate => 17,
                MapPropKind.TrashBin => 17,
                MapPropKind.Manhole => 16,
                MapPropKind.StreetLamp => 16,
                MapPropKind.Tire => 16,
                _ => 15,
            };

            for (int i = 0; i < count; i++)
            {
                // Violent forward-biased shatter cone carrying impact momentum + radial scatter!
                float a = (i / (float)count) * Mathf.PI * 2f + DebrisRange(-0.28f, 0.28f);
                var radial = fwd * Mathf.Cos(a) + right * Mathf.Sin(a);
                var launchDir = (fwd * 0.72f + radial * DebrisRange(0.55f, 1.15f)).normalized;
                float speed = DebrisRange(3.6f, 10.6f);
                float up = DebrisRange(2.4f, 7.6f);
                var spawnPos = pos + radial * DebrisRange(0.05f, 0.34f) + Vector3.up * DebrisRange(-0.12f, 0.24f);

                ResolvePropShard(kind, i, out var shape, out var mat, out var sc, out float bounce, out float grav);
                SpawnDebrisPiece(shape, mat, spawnPos, launchDir * speed + Vector3.up * up,
                    sc * DebrisRange(0.74f, 1.28f), DebrisRange(0.95f, 1.65f), bounce, grav);
            }
        }

        void ResolvePropShard(MapPropKind kind, int i, out DebrisShape shape, out DebrisMat mat, out Vector3 scale, out float bounce, out float gravity)
        {
            bounce = 0.38f;
            gravity = 23.5f;
            switch (kind)
            {
                case MapPropKind.Crate:
                    if (i % 4 == 0) { shape = DebrisShape.Rod; mat = DebrisMat.IronDark; scale = new Vector3(0.09f, 0.09f, 0.36f); }
                    else { shape = DebrisShape.Plank; mat = DebrisMat.WoodCedar; scale = new Vector3(0.22f, 0.05f, 0.42f); }
                    break;
                case MapPropKind.Bench:
                    if (i % 4 == 0) { shape = DebrisShape.Rod; mat = DebrisMat.IronDark; scale = new Vector3(0.08f, 0.08f, 0.42f); }
                    else { shape = DebrisShape.Plank; mat = DebrisMat.WoodCedar; scale = new Vector3(0.18f, 0.05f, 0.56f); }
                    break;
                case MapPropKind.TrashBin:
                    if (i % 3 == 0) { shape = DebrisShape.Wedge; mat = DebrisMat.ChromeBright; scale = new Vector3(0.24f, 0.06f, 0.28f); }
                    else { shape = DebrisShape.Plank; mat = DebrisMat.SteelGalv; scale = new Vector3(0.26f, 0.05f, 0.34f); }
                    bounce = 0.46f;
                    break;
                case MapPropKind.VendingMachine:
                    if (i % 4 == 0) { shape = DebrisShape.Wedge; mat = DebrisMat.GlassGlow; scale = new Vector3(0.20f, 0.04f, 0.24f); }
                    else if (i % 4 == 1) { shape = DebrisShape.Plank; mat = DebrisMat.HydrantRed; scale = new Vector3(0.32f, 0.06f, 0.42f); }
                    else { shape = DebrisShape.Plank; mat = DebrisMat.VendingWhite; scale = new Vector3(0.32f, 0.06f, 0.42f); }
                    bounce = 0.42f;
                    break;
                case MapPropKind.Tire:
                    if (i % 4 == 0) { shape = DebrisShape.Wedge; mat = DebrisMat.ChromeBright; scale = new Vector3(0.16f, 0.07f, 0.20f); }
                    else { shape = DebrisShape.Slab; mat = DebrisMat.RubberBlack; scale = new Vector3(0.26f, 0.14f, 0.30f); }
                    bounce = 0.64f; // Real bouncy rubber tire chunks!
                    break;
                case MapPropKind.Hydrant:
                    if (i % 3 == 0)
                    {
                        // Pressurized water spray droplets bursting out of the sheared hydrant!
                        shape = DebrisShape.Rock; mat = DebrisMat.WaterMist; scale = new Vector3(0.16f, 0.16f, 0.24f);
                        bounce = 0.12f; gravity = 19.5f;
                    }
                    else if (i % 3 == 1) { shape = DebrisShape.Rod; mat = DebrisMat.ChromeBright; scale = new Vector3(0.09f, 0.09f, 0.26f); bounce = 0.48f; }
                    else { shape = DebrisShape.Wedge; mat = DebrisMat.HydrantRed; scale = new Vector3(0.24f, 0.12f, 0.28f); bounce = 0.45f; }
                    break;
                case MapPropKind.Cone:
                    if (i % 3 == 0) { shape = DebrisShape.Slab; mat = DebrisMat.RubberBlack; scale = new Vector3(0.22f, 0.08f, 0.22f); bounce = 0.52f; }
                    else if (i % 4 == 1) { shape = DebrisShape.Wedge; mat = DebrisMat.ChromeBright; scale = new Vector3(0.18f, 0.05f, 0.22f); }
                    else { shape = DebrisShape.Wedge; mat = DebrisMat.ConeOrange; scale = new Vector3(0.24f, 0.06f, 0.30f); bounce = 0.46f; }
                    break;
                case MapPropKind.Manhole:
                    shape = (i % 3 == 0) ? DebrisShape.Wedge : DebrisShape.Slab;
                    mat = (i % 3 == 0) ? DebrisMat.ChromeBright : DebrisMat.IronDark;
                    scale = new Vector3(0.28f, 0.08f, 0.32f);
                    bounce = 0.32f; gravity = 27.5f;
                    break;
                case MapPropKind.StreetLamp:
                    if (i % 3 == 0) { shape = DebrisShape.Wedge; mat = DebrisMat.GlassGlow; scale = new Vector3(0.18f, 0.04f, 0.22f); }
                    else { shape = DebrisShape.Rod; mat = DebrisMat.IronDark; scale = new Vector3(0.10f, 0.10f, 0.56f); }
                    bounce = 0.44f;
                    break;
                case MapPropKind.Tree:
                    if (i % 2 == 0)
                    {
                        shape = DebrisShape.Plank; mat = DebrisMat.BarkBrown; scale = new Vector3(0.16f, 0.10f, 0.52f);
                    }
                    else
                    {
                        shape = DebrisShape.Wedge; mat = DebrisMat.LeafBlossom; scale = new Vector3(0.28f, 0.12f, 0.30f);
                        bounce = 0.18f; gravity = 13.5f; // Fluttering cherry/foliage clusters!
                    }
                    break;
                default:
                    shape = DebrisShape.Rock; mat = DebrisMat.GraniteMid; scale = new Vector3(0.20f, 0.16f, 0.22f);
                    break;
            }
        }

        /// <summary>
        /// Spawns a violent radial eruption of real lit 3D bouncing asphalt slabs, granite rocks, and earth clods
        /// (used for Red 1 T «НЕ УПАЛ», G Finisher, Catch Slam, and Wall Slam).
        /// </summary>
        internal void SpawnEarthEruption(Vector3 center, float radiusMeters, int count, float power = 1.0f, bool crimsonCore = false)
        {
            float baseGroundY = SamplePropGroundY(center.x, center.z);
            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + DebrisRange(-0.24f, 0.24f);
                float rFrac = DebrisRange(0.08f, 0.78f);
                var radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                var spawnPos = new Vector3(center.x + radial.x * radiusMeters * rFrac, baseGroundY + DebrisRange(0.06f, 0.24f), center.z + radial.z * radiusMeters * rFrac);

                bool bigSlab = (i % 4) == 0;
                bool soilClod = (i % 3) == 1;
                var shape = bigSlab ? DebrisShape.Slab : (i % 5 == 2 ? DebrisShape.Wedge : DebrisShape.Rock);
                var mat = crimsonCore && i < count / 5
                    ? DebrisMat.CrimsonCore
                    : bigSlab ? DebrisMat.AsphaltDark
                    : soilClod ? DebrisMat.SoilEarth
                    : (i % 2 == 0) ? DebrisMat.GraniteMid : DebrisMat.ConcretePale;

                float radialSpeed = DebrisRange(2.4f, 8.2f) * power * (0.65f + 0.55f * rFrac);
                float upSpeed = (bigSlab ? DebrisRange(4.8f, 9.2f) : DebrisRange(5.6f, 12.2f)) * power;
                var sc = bigSlab
                    ? new Vector3(DebrisRange(0.26f, 0.44f), DebrisRange(0.09f, 0.16f), DebrisRange(0.24f, 0.42f)) * Mathf.Lerp(0.85f, 1.25f, power - 0.5f)
                    : new Vector3(DebrisRange(0.14f, 0.30f), DebrisRange(0.12f, 0.26f), DebrisRange(0.14f, 0.30f)) * Mathf.Lerp(0.85f, 1.22f, power - 0.5f);

                SpawnDebrisPiece(shape, mat, spawnPos, radial * radialSpeed + Vector3.up * upSpeed,
                    sc, DebrisRange(1.05f, 1.85f), restitution: bigSlab ? 0.28f : 0.42f, gravity: 25.5f);
            }
        }

        /// <summary>
        /// Spawns a directional line-rupture + crater-rim eruption of real 3D asphalt slabs, rocks &amp; earth clods
        /// for Metal Bat R («Dragon Thrashing»).
        /// </summary>
        internal void SpawnTrenchEruption(Vector3 origin, Vector3 forward, float lengthMeters, Vector3 craterCenter, int count)
        {
            var fwd = new Vector3(forward.x, 0f, forward.z);
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            var right = Vector3.Cross(Vector3.up, fwd).normalized;

            int lineCount = count / 2;
            int craterCount = count - lineCount;

            // 1. Directional trench flanks ripping outward left & right along the 6.2 m line!
            for (int i = 0; i < lineCount; i++)
            {
                float frac = (i + 0.5f) / Mathf.Max(1f, lineCount);
                float side = (i & 1) == 0 ? 1f : -1f;
                float along = Mathf.Lerp(0.55f, lengthMeters * 0.92f, frac);
                float lateral = side * DebrisRange(0.35f, 1.15f);
                var spawnPos = origin + fwd * along + right * lateral;
                spawnPos.y = SamplePropGroundY(spawnPos.x, spawnPos.z) + DebrisRange(0.06f, 0.22f);

                var vel = (right * side * DebrisRange(2.8f, 6.8f))
                    + (fwd * DebrisRange(2.2f, 6.2f))
                    + (Vector3.up * DebrisRange(5.2f, 10.6f));
                var shape = (i % 3 == 0) ? DebrisShape.Slab : DebrisShape.Rock;
                var mat = (i % 4 == 0) ? DebrisMat.AsphaltDark
                    : (i % 4 == 1) ? DebrisMat.SoilEarth
                    : (i % 4 == 2) ? DebrisMat.ConcretePale : DebrisMat.GraniteMid;
                var sc = shape == DebrisShape.Slab
                    ? new Vector3(DebrisRange(0.24f, 0.40f), DebrisRange(0.09f, 0.14f), DebrisRange(0.26f, 0.42f))
                    : Vector3.one * DebrisRange(0.16f, 0.30f);
                SpawnDebrisPiece(shape, mat, spawnPos, vel, sc, DebrisRange(1.00f, 1.70f), restitution: 0.36f, gravity: 25.0f);
            }

            // 2. Massive crater boulder eruption at the far 3.3 m crater!
            SpawnEarthEruption(craterCenter, radiusMeters: 3.1f, count: craterCount, power: 1.24f, crimsonCore: false);
        }

        // --- Reusable Flat-Shaded Faceted 3D Debris & Shard Meshes ---

        static Mesh BuildFlatShadedMesh(string name, Vector3[] rawVerts, int[] rawTris)
        {
            var verts = new Vector3[rawTris.Length];
            var norms = new Vector3[rawTris.Length];
            var tris = new int[rawTris.Length];
            for (int i = 0; i < rawTris.Length; i += 3)
            {
                var a = rawVerts[rawTris[i]];
                var b = rawVerts[rawTris[i + 1]];
                var c = rawVerts[rawTris[i + 2]];
                var n = Vector3.Cross(b - a, c - a).normalized;
                verts[i] = a; verts[i + 1] = b; verts[i + 2] = c;
                norms[i] = n; norms[i + 1] = n; norms[i + 2] = n;
                tris[i] = i; tris[i + 1] = i + 1; tris[i + 2] = i + 2;
            }
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildFacetedRockMesh()
        {
            // Asymmetric 8-vertex jagged rock/boulder octahedron-like crystal
            var v = new[]
            {
                new Vector3( 0.08f,  0.56f, -0.05f), // 0 top
                new Vector3(-0.06f, -0.48f,  0.07f), // 1 bottom
                new Vector3( 0.52f,  0.06f,  0.12f), // 2 +x
                new Vector3( 0.14f, -0.08f,  0.54f), // 3 +z
                new Vector3(-0.48f,  0.12f,  0.18f), // 4 -x/+z
                new Vector3(-0.44f, -0.06f, -0.34f), // 5 -x/-z
                new Vector3( 0.22f,  0.14f, -0.46f), // 6 +x/-z
            };
            var t = new[]
            {
                0, 3, 2,  0, 4, 3,  0, 5, 4,  0, 6, 5,  0, 2, 6,
                1, 2, 3,  1, 3, 4,  1, 4, 5,  1, 5, 6,  1, 6, 2,
            };
            return BuildFlatShadedMesh("Debris_Rock", v, t);
        }

        static Mesh BuildFracturedSlabMesh()
        {
            // Thick irregular 5-sided broken asphalt/concrete slab
            var v = new[]
            {
                // Top face (y = +0.5)
                new Vector3(-0.46f,  0.50f, -0.38f),
                new Vector3( 0.42f,  0.46f, -0.46f),
                new Vector3( 0.54f,  0.52f,  0.16f),
                new Vector3( 0.08f,  0.48f,  0.52f),
                new Vector3(-0.48f,  0.44f,  0.28f),
                // Bottom face (y = -0.5)
                new Vector3(-0.42f, -0.50f, -0.34f),
                new Vector3( 0.38f, -0.48f, -0.42f),
                new Vector3( 0.48f, -0.52f,  0.14f),
                new Vector3( 0.06f, -0.46f,  0.46f),
                new Vector3(-0.44f, -0.48f,  0.24f),
            };
            var t = new[]
            {
                // Top
                0, 4, 1,  1, 4, 3,  1, 3, 2,
                // Bottom
                5, 6, 9,  6, 8, 9,  6, 7, 8,
                // 5 sides
                0, 1, 6,  0, 6, 5,
                1, 2, 7,  1, 7, 6,
                2, 3, 8,  2, 8, 7,
                3, 4, 9,  3, 9, 8,
                4, 0, 5,  4, 5, 9,
            };
            return BuildFlatShadedMesh("Debris_Slab", v, t);
        }

        static Mesh BuildShardPlankMesh()
        {
            // Jagged snapped wooden plank / torn sheet-metal strip
            var v = new[]
            {
                new Vector3(-0.50f,  0.50f, -0.48f),
                new Vector3( 0.50f,  0.46f, -0.52f),
                new Vector3( 0.44f,  0.50f,  0.46f),
                new Vector3(-0.38f,  0.48f,  0.54f),
                new Vector3(-0.50f, -0.50f, -0.48f),
                new Vector3( 0.50f, -0.46f, -0.52f),
                new Vector3( 0.44f, -0.50f,  0.46f),
                new Vector3(-0.38f, -0.48f,  0.54f),
            };
            var t = new[]
            {
                0, 3, 1,  1, 3, 2,
                4, 5, 7,  5, 6, 7,
                0, 1, 5,  0, 5, 4,
                1, 2, 6,  1, 6, 5,
                2, 3, 7,  2, 7, 6,
                3, 0, 4,  3, 4, 7,
            };
            return BuildFlatShadedMesh("Debris_Plank", v, t);
        }

        static Mesh BuildShardWedgeMesh()
        {
            // Sharp triangular shard wedge (cone/glass/iron/leaf/hydrant fragment)
            var v = new[]
            {
                new Vector3( 0.00f,  0.50f,  0.58f),
                new Vector3( 0.48f,  0.46f, -0.42f),
                new Vector3(-0.46f,  0.48f, -0.34f),
                new Vector3( 0.00f, -0.50f,  0.52f),
                new Vector3( 0.44f, -0.46f, -0.38f),
                new Vector3(-0.42f, -0.48f, -0.30f),
            };
            var t = new[]
            {
                0, 1, 2,
                3, 5, 4,
                0, 3, 4,  0, 4, 1,
                1, 4, 5,  1, 5, 2,
                2, 5, 3,  2, 3, 0,
            };
            return BuildFlatShadedMesh("Debris_Wedge", v, t);
        }

        static Mesh BuildShardRodMesh()
        {
            // Hexagonal pipe/pole/bar segment
            var v = new Vector3[12];
            for (int i = 0; i < 6; i++)
            {
                float a = (i / 6f) * Mathf.PI * 2f;
                float cx = Mathf.Cos(a) * 0.5f;
                float cy = Mathf.Sin(a) * 0.5f;
                v[i] = new Vector3(cx, cy, -0.5f);
                v[6 + i] = new Vector3(cx, cy, 0.5f);
            }
            var t = new int[6 * 6 + 4 * 6];
            int k = 0;
            for (int i = 0; i < 6; i++)
            {
                int n = (i + 1) % 6;
                t[k++] = i; t[k++] = n; t[k++] = 6 + n;
                t[k++] = i; t[k++] = 6 + n; t[k++] = 6 + i;
            }
            for (int i = 1; i < 5; i++)
            {
                t[k++] = 0; t[k++] = i + 1; t[k++] = i;
                t[k++] = 6; t[k++] = 6 + i; t[k++] = 6 + i + 1;
            }
            return BuildFlatShadedMesh("Debris_Rod", v, t);
        }
    }
}
