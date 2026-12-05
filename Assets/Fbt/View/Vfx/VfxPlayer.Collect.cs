using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Fbt.Vfx;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Num = System.Numerics;
using ParticleSystem = Fbt.Vfx.ParticleSystem;

namespace Fbt.View
{
    public sealed partial class VfxPlayer
    {
        GraphicsBuffer quadIndexBuffer;

        void EnsureQuadIndexBuffer(int maxQuads)
        {
            if (maxQuads <= 0) return;
            int neededIndices = maxQuads * 6;
            if (quadIndexBuffer != null && quadIndexBuffer.count >= neededIndices) return;
            int capQuads = Mathf.NextPowerOfTwo(Mathf.Max(maxQuads, 256));
            int indexCount = capQuads * 6;
            quadIndexBuffer?.Release();
            quadIndexBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Index, indexCount, 4);
            var indices = new uint[indexCount];
            for (int q = 0; q < capQuads; q++)
            {
                uint v = (uint)(q * 4);
                int b = q * 6;
                indices[b] = v;
                indices[b + 1] = v + 1;
                indices[b + 2] = v + 2;
                indices[b + 3] = v + 2;
                indices[b + 4] = v + 1;
                indices[b + 5] = v + 3;
            }
            quadIndexBuffer.SetData(indices);
        }

        public static bool CameraWantsSceneColor(Camera camera)
        {
            if (!WantsSceneColor || instance == null || camera == null) return false;
            bool planesReady = false, viewReady = false;
            RenderView view = default;
            var list = instance.effects;
            for (int i = 0; i < list.Count; i++)
            {
                var effect = list[i];
                if (effect.Destroyed || effect.Hidden || effect.Mdx != null || effect.System.Disabled) continue;
                var def = effect.System.Definition;
                if (!def.TreeWantsSceneColor) continue;
                if (!def.IsScreenSpaceEffect && !def.InfiniteBounds && effect.HasBounds)
                {
                    if (!planesReady) { GeometryUtility.CalculateFrustumPlanes(camera, instance.frustumPlanes); planesReady = true; }
                    var minU = ToUnity(effect.BoundsMin);
                    var maxU = ToUnity(effect.BoundsMax);
                    var bounds = new Bounds((minU + maxU) * 0.5f, Vector3.Max(maxU - minU, Vector3.zero));
                    if (!GeometryUtility.TestPlanesAABB(instance.frustumPlanes, bounds)) continue;
                }
                if (!viewReady) { view = CameraView(camera); viewReady = true; }
                DrawAlpha(effect, in view, out bool within);
                if (!within) continue;
                if (HasDrawingRefractingCard(effect.System)) return true;
            }
            return false;
        }

        static bool HasDrawingRefractingCard(ParticleSystem s)
        {
            if (s.Disabled) return false;
            var renderers = s.Definition.Renderers;
            for (int i = 0; i < renderers.Count; i++)
                if (renderers[i] is SpriteCard card && card.WantsSceneColor && card.Draws(s))
                    return true;
            var children = s.Children;
            for (int i = 0; i < children.Count; i++)
                if (HasDrawingRefractingCard(children[i])) return true;
            return false;
        }

        /// <summary>Uploads per-camera globals once before issuing this camera's draw calls.</summary>
        public static void BindGlobals(RasterCommandBuffer cmd, in CameraGlobals g)
        {
            cmd.SetGlobalVector(IdVfxCameraPosition, g.CameraPosition);
            cmd.SetGlobalVector(IdVfxCameraForward, g.CameraForward);
            cmd.SetGlobalFloat(IdVfxMetersPerUnit, g.MetersPerUnit);
            cmd.SetGlobalFloat(IdVfxScreenSpace, 0f);
            cmd.SetGlobalFloat(IdSheetCacheHeight, g.SheetCacheHeight);
        }

        /// <summary>
        /// Builds this frame's draws for <paramref name="camera"/>: effects farthest first by their sort
        /// distance (VRF ParticleSceneNode.GetCameraDistance), each system before its children, renderers
        /// in definition order; commutative ADD/LIGHTEN static-uniform renderers are merged across instances;
        /// screen-space effects draw last, over the scene.
        /// </summary>
        public static List<DrawCall> Collect(Camera camera, out CameraGlobals globals)
        {
            if (instance == null) { globals = default; return null; }
            return instance.CollectFor(camera, out globals);
        }

        List<DrawCall> CollectFor(Camera camera, out CameraGlobals globals)
        {
            globals = default;
            if (!batches.TryGetValue(camera, out var batch)) batches[camera] = batch = new CameraBatch();
            batch.Draws.Clear();
            bool hasActiveRibbons = HasActiveWc3Ribbons();
            if (effects.Count == 0 && !hasActiveRibbons) return batch.Draws;

            var view = CameraView(camera);
            var screenView = RenderView.ScreenSpace(view.WindowSize);
            context.Camera = view;
            GeometryUtility.CalculateFrustumPlanes(camera, frustumPlanes);

            order.Clear();
            for (int i = 0; i < effects.Count; i++)
            {
                var effect = effects[i];
                if (effect.Destroyed || effect.Hidden) continue;
                if (effect.Mdx != null)
                {
                    bool hasBounds = effect.Mdx.HasBounds;
                    if (hasBounds)
                    {
                        var minU = ToUnity(effect.Mdx.BoundsMin);
                        var maxU = ToUnity(effect.Mdx.BoundsMax);
                        var bounds = new Bounds((minU + maxU) * 0.5f, Vector3.Max(maxU - minU, Vector3.zero));
                        if (!GeometryUtility.TestPlanesAABB(frustumPlanes, bounds)) continue;
                    }
                    var mdxPos = hasBounds ? (effect.Mdx.BoundsMin + effect.Mdx.BoundsMax) * 0.5f : effect.LastPosition;
                    order.Add((Num.Vector3.Distance(mdxPos, view.Location), effect));
                    continue;
                }
                if (spritecardShader == null || effect.System.Disabled) continue;
                var def = effect.System.Definition;
                if (!def.IsScreenSpaceEffect && !def.InfiniteBounds && effect.HasBounds)
                {
                    var minU = ToUnity(effect.BoundsMin);
                    var maxU = ToUnity(effect.BoundsMax);
                    var ext = maxU - minU;
                    if (float.IsFinite(minU.x) && float.IsFinite(minU.y) && float.IsFinite(minU.z)
                        && float.IsFinite(maxU.x) && float.IsFinite(maxU.y) && float.IsFinite(maxU.z))
                    {
                        var bounds = new Bounds((minU + maxU) * 0.5f, new Vector3(Mathf.Abs(ext.x), Mathf.Abs(ext.y), Mathf.Abs(ext.z)));
                        if (!GeometryUtility.TestPlanesAABB(frustumPlanes, bounds)) continue;
                    }
                }
                var center = (effect.BoundsMin + effect.BoundsMax) * 0.5f;
                var sortPosition = def.SortOverridePositionControlPoint >= 0
                    ? effect.System.ControlPoint(def.SortOverridePositionControlPoint).Position : center;
                float distance = Mathf.Max(0f, Num.Vector3.Distance(sortPosition, view.Location) + def.DepthSortBias);
                // Screen-space effects draw after the scene (VRF's screen-space layer).
                order.Add((def.IsScreenSpaceEffect ? float.NegativeInfinity : distance, effect));
            }
            order.Sort((a, b) => b.distance.CompareTo(a.distance));

            visibleEffects.Clear();
            bool hasVisibleMdx = false, hasVisibleProjected = false;
            for (int i = 0; i < order.Count; i++)
            {
                var effect = order[i].effect;
                float alpha = DrawAlpha(effect, view, out bool within);
                if (!within) continue;
                if (effect.Mdx != null) hasVisibleMdx = true;
                else if (effect.System.Definition.HasProjectedRenderer) hasVisibleProjected = true;
                visibleEffects.Add((effect, alpha));
            }
            if (visibleEffects.Count == 0 && !hasActiveRibbons) return batch.Draws;

            foreach (var kv in batch.DynamicBlocks) kv.Value.Used = 0;

            fillNodes.Clear();
            int heavyFillNodes = 0, ropeNodeCount = 0, totalParticles = 0;
            for (int e = 0; e < visibleEffects.Count; e++)
            {
                if (visibleEffects[e].effect.System != null)
                    CollectFillNodes(e, visibleEffects[e].effect.System, visibleEffects[e].alpha, fillNodes, ref heavyFillNodes, ref ropeNodeCount, ref totalParticles);
            }

            batch.Cards.Clear();
            batch.Trails.Clear();
            batch.Ropes.Clear();
            batch.Wc3Vertices.Clear();
            batch.Decals.Clear();
            if (fillNodes.Count == 0 && !hasVisibleMdx && !hasActiveRibbons && !hasVisibleProjected) return batch.Draws;

            activeBatchMap.Clear();
            sharedRopeStarts.Clear();
            for (int i = 0; i < activeBatches.Count; i++)
            {
                activeBatches[i].Slices.Clear();
                batchGroupPool.Add(activeBatches[i]);
            }
            activeBatches.Clear();
            unbatchedDraws.Clear();

            if (fillNodes.Count > 0)
            {
                while (workerFills.Count < MaxWorkerSlots) workerFills.Add(new WorkerFill());
                while (nodeDraws.Count < fillNodes.Count) nodeDraws.Add(new List<FilledDraw>(4));
                currentView = view;
                currentScreenView = screenView;
                currentMaxRopeSubdivisions = ropeNodeCount >= 48 ? 1 : ropeNodeCount >= 24 ? 2 : 0;
                bool parallelFill = bgWorkerCount >= 0 && fillNodes.Count >= 2
                    && (heavyFillNodes >= 2 || ropeNodeCount >= 4 || totalParticles >= 256 || fillNodes.Count >= 12);
                int usedWorkers = parallelFill ? MaxWorkerSlots : 1;
                for (int w = 0; w < usedWorkers; w++) workerFills[w].Clear();
                if (parallelFill)
                {
                    fillOrder.Clear();
                    if (heavyFillNodes > 0)
                    {
                        for (int n = 0; n < fillNodes.Count; n++)
                            if (fillNodes[n].Heavy) fillOrder.Add(n);
                        for (int n = 0; n < fillNodes.Count; n++)
                            if (!fillNodes[n].Heavy) fillOrder.Add(n);
                    }
                    else
                    {
                        for (int n = 0; n < fillNodes.Count; n++) fillOrder.Add(n);
                    }
                    RunParallel(ParallelJob.Fill, fillNodes.Count, heavyFillNodes > 0 || fillNodes.Count < 64 ? 1 : 4);
                }
                else
                {
                    for (int n = 0; n < fillNodes.Count; n++) FillNodeAt(n, 0);
                }

                int totalCards = 0, totalTrails = 0, totalRopes = 0;
                for (int w = 0; w < usedWorkers; w++)
                {
                    var wf = workerFills[w];
                    totalCards += wf.Cards.Count;
                    totalTrails += wf.Trails.Count;
                    totalRopes += wf.Ropes.Count;
                }
                batch.Cards.EnsureCapacity(totalCards);
                batch.Trails.EnsureCapacity(totalTrails);
                batch.Ropes.EnsureCapacity(totalRopes);
            }

            // Phase 0: Projected decals draw onto opaque scene depth beneath world-space sprites/trails.
            if (hasVisibleProjected) CollectProjectedDecals(batch);

            // Phase 1: Pack non-commutative world-space draws and WC3 MDX draws in exact back-to-front camera order;
            // collect commutative ADD/LIGHTEN static-uniform spritecard draws into Phase 2.
            // shortcut: batched ADD/LIGHTEN draws render after ALPHA/MOD2X draws so 32+ interleaved lightning bolts batch instead of flushing per bolt.
            int screenDrawIdx = 0;
            bool hasScreenSpace = false;
            int nodeCursor = 0;

            for (int e = 0; e < visibleEffects.Count; e++)
            {
                var (visEffect, visAlpha) = visibleEffects[e];
                if (visEffect.Mdx != null)
                {
                    CollectWc3Effect(batch, visEffect.Mdx, in view, visAlpha);
                    continue;
                }
                while (nodeCursor < fillNodes.Count && fillNodes[nodeCursor].EffectIndex == e)
                {
                    int n = nodeCursor++;
                    var draws = nodeDraws[n];
                    for (int d = 0; d < draws.Count; d++)
                    {
                        var fd = draws[d];
                        if (fd.ScreenSpace)
                        {
                            hasScreenSpace = true;
                            unbatchedDraws.Add((n, fd));
                            continue;
                        }
                        if (fd.Card.CanBatch && !visEffect.DisableDepthTest)
                        {
                            if (!activeBatchMap.TryGetValue(fd.Card, out var group))
                            {
                                if (batchGroupPool.Count > 0)
                                {
                                    int last = batchGroupPool.Count - 1;
                                    group = batchGroupPool[last];
                                    batchGroupPool.RemoveAt(last);
                                }
                                else group = new BatchGroup();
                                group.Card = fd.Card;
                                group.SampleSystem = fd.System;
                                group.Variant = fd.Variant;
                                group.TotalVertices = 0;
                                activeBatchMap[fd.Card] = group;
                                activeBatches.Add(group);
                            }
                            group.TotalVertices += fd.VertexCount;
                            group.Slices.Add(new BatchSlice { NodeIndex = n, Worker = fd.Worker, LocalStart = fd.LocalStart, LocalCount = fd.LocalCount });
                            continue;
                        }
                        var wf = workerFills[fd.Worker];
                        int globalStart = UploadOrShareSlice(batch, n, wf, fd.Variant, fd.LocalStart, fd.LocalCount);
                        bool opaqueDraw = fd.Card is RenderRopes ro && ro.DrawAsOpaque;
                        var entry = fd.Card.HasStaticUniforms
                            ? GetOrCreateStaticBlock(batch, fd.Card, fd.System, fd.Variant)
                            : AcquireDynamicBlock(batch, fd.Card, fd.System, fd.Variant, visAlpha);
                        if (entry == null) continue;
                        var mat = visEffect.DisableDepthTest
                            ? MaterialFor(fd.Card.BlendMode, opaqueDraw, depthTest: false, reverseDepthTest: false, fd.Variant, fd.Card.IsSimpleFastPath)
                            : entry.Material;
                        if (batch.Draws.Count > 0)
                        {
                            int last = batch.Draws.Count - 1;
                            var prev = batch.Draws[last];
                            int prevRecords = prev.Variant == 0 ? prev.VertexCount / 3 : prev.VertexCount / 6;
                            if (prev.Indexed && prev.Variant == fd.Variant
                                && ReferenceEquals(prev.Material, mat)
                                && ReferenceEquals(prev.Properties, entry.Block)
                                && prev.RecordBase + prevRecords == globalStart)
                            {
                                prev.VertexCount += fd.VertexCount;
                                batch.Draws[last] = prev;
                                continue;
                            }
                        }
                        batch.Draws.Add(new DrawCall { Material = mat, Properties = entry.Block, VertexCount = fd.VertexCount, RecordBase = globalStart, Variant = (byte)fd.Variant, Static = true, Indexed = true });
                    }
                }
            }

            // Phase 2: Emit batched commutative ADD/LIGHTEN draws (1 DrawCall per SpriteCard, preserving first-seen order).
            if (hasActiveRibbons) CollectWc3Ribbons(batch, frustumPlanes);
            for (int g = 0; g < activeBatches.Count; g++)
            {
                var group = activeBatches[g];
                int globalStart;
                if (group.Variant == 0 && group.Slices.Count == 1)
                {
                    var sl = group.Slices[0];
                    globalStart = UploadOrShareSlice(batch, sl.NodeIndex, workerFills[sl.Worker], 0, sl.LocalStart, sl.LocalCount);
                }
                else
                {
                    globalStart = GroupStart(batch, group.Variant);
                    for (int s = 0; s < group.Slices.Count; s++)
                    {
                        var sl = group.Slices[s];
                        int st = AppendSlice(batch, workerFills[sl.Worker], group.Variant, sl.LocalStart, sl.LocalCount);
                        if (group.Variant == 0) sharedRopeStarts.TryAdd((sl.NodeIndex, sl.LocalStart), st);
                    }
                }
                var entry = GetOrCreateStaticBlock(batch, group.Card, group.SampleSystem, group.Variant);
                if (entry != null)
                    batch.Draws.Add(new DrawCall { Material = entry.Material, Properties = entry.Block, VertexCount = group.TotalVertices, RecordBase = globalStart, Variant = (byte)group.Variant, Static = true, Indexed = true });
            }

            var screenCamPos = new Vector4(screenView.Location.X, screenView.Location.Y, screenView.Location.Z, 0f);
            var screenCamFwd = new Vector4(screenView.Forward.X, screenView.Forward.Y, screenView.Forward.Z, 0f);
            Matrix4x4 screenViewProj = default;
            bool screenProjReady = false;

            // Phase 3: Screen-space effects last, over the scene.
            if (hasScreenSpace)
            {
                for (int i = 0; i < unbatchedDraws.Count; i++)
                {
                    var (n, fd) = unbatchedDraws[i];
                    int e = fillNodes[n].EffectIndex;
                    var wf = workerFills[fd.Worker];
                    int globalStart = UploadOrShareSlice(batch, n, wf, fd.Variant, fd.LocalStart, fd.LocalCount);
                    context.EffectAlpha = visibleEffects[e].alpha;
                    context.ScreenSpaceView = screenView;
                    var u = sharedUniforms;
                    fd.Card.Uniforms(fd.System, context, u);
                    var p = batch.ScreenBlock(screenDrawIdx);
                    if (!BindLayers(p, fd.Card)) continue;
                    SetUniforms(p, u);
                    if (!screenProjReady)
                    {
                        var size = RenderView.ScreenSpaceSize(screenView.WindowSize);
                        var viewMatrix = new Matrix4x4(new Vector4(-1f, 0f, 0f, 0f), new Vector4(0f, -1f, 0f, 0f), new Vector4(0f, 0f, 1f, 0f), new Vector4(0f, 0f, 0f, 1f));
                        var projection = Matrix4x4.Ortho(-size.X / 2f, size.X / 2f, -size.Y / 2f, size.Y / 2f, -100f, 100f);
                        screenViewProj = GL.GetGPUProjectionMatrix(projection, false) * viewMatrix;
                        screenProjReady = true;
                    }
                    p.SetVector(IdVfxCameraPosition, screenCamPos);
                    p.SetVector(IdVfxCameraForward, screenCamFwd);
                    p.SetFloat(IdVfxScreenSpace, 1f);
                    p.SetMatrix(IdVfxScreenViewProj, screenViewProj);
                    batch.Draws.Add(new DrawCall { Material = MaterialFor(u, fd.Variant, fd.Card.IsSimpleFastPath), Properties = p, VertexCount = fd.VertexCount, RecordBase = globalStart, Variant = (byte)fd.Variant, Indexed = true });
                    screenDrawIdx++;
                }
            }

            bool cardChanged = Upload(ref batch.CardBuffer, batch.Cards, CardStride);
            bool trailChanged = Upload(ref batch.TrailBuffer, batch.Trails, TrailStride);
            bool ropeChanged = Upload(ref batch.RopeBuffer, batch.Ropes, RopeStride);
            bool wc3Changed = Upload(ref batch.Wc3Buffer, batch.Wc3Vertices, Wc3Stride);
            bool decalChanged = Upload(ref batch.DecalBuffer, batch.Decals, ProjectedStride);
            bool sheetChanged = UploadSheetCache();
            bool sheetRebind = sheetChanged || !ReferenceEquals(batch.BoundSheet, sheetTexture);

            if (wc3Changed) RebindWc3Entries(batch);
            if (decalChanged) RebindProjectedEntries(batch);

            // Rebind cached static and pooled dynamic blocks when a GraphicsBuffer or sheetTexture was created or grew.
            if (cardChanged || trailChanged || ropeChanged || sheetRebind)
            {
                foreach (var entry in batch.StaticBlocks.Values) RebindEntry(batch, entry);
                foreach (var pool in batch.DynamicBlocks.Values)
                    for (int i = 0; i < pool.Entries.Count; i++) RebindEntry(batch, pool.Entries[i]);
                batch.BoundSheet = sheetTexture;
            }
            for (int i = 0; i < batch.Draws.Count; i++)
            {
                var d = batch.Draws[i];
                if (d.Static) continue;
                var buf = d.Variant == 1 ? batch.CardBuffer : d.Variant == 2 ? batch.TrailBuffer : batch.RopeBuffer;
                d.Properties.SetBuffer(IdRecords, buf);
                if (sheetTexture != null) d.Properties.SetTexture(IdSheetCache, sheetTexture);
            }

            int maxQuadCount = 0;
            for (int i = 0; i < batch.Draws.Count; i++)
            {
                var draw = batch.Draws[i];
                if (draw.Indexed)
                {
                    int quads = draw.VertexCount / 6;
                    if (quads > maxQuadCount) maxQuadCount = quads;
                }
            }
            EnsureQuadIndexBuffer(maxQuadCount);

            globals = new CameraGlobals
            {
                CameraPosition = new Vector4(view.Location.X, view.Location.Y, view.Location.Z, 0f),
                CameraForward = new Vector4(view.Forward.X, view.Forward.Y, view.Forward.Z, 0f),
                MetersPerUnit = WorldScale.MetersPerUnit,
                SheetCache = sheetTexture,
                SheetCacheHeight = sheetTexture != null ? sheetTexture.height : 1f,
                QuadIndexBuffer = quadIndexBuffer,
            };
            return batch.Draws;
        }

        void RebindEntry(CameraBatch batch, StaticBatchEntry entry)
        {
            var buf = entry.Variant == 1 ? batch.CardBuffer : entry.Variant == 2 ? batch.TrailBuffer : batch.RopeBuffer;
            if (buf != null && !ReferenceEquals(entry.BoundBuffer, buf))
            {
                entry.Block.SetBuffer(IdRecords, buf);
                entry.BoundBuffer = buf;
            }
            if (sheetTexture != null && !ReferenceEquals(entry.BoundSheet, sheetTexture))
            {
                entry.Block.SetTexture(IdSheetCache, sheetTexture);
                entry.BoundSheet = sheetTexture;
            }
        }

        static int GroupStart(CameraBatch batch, int variant) =>
            variant == 1 ? batch.Cards.Count : variant == 2 ? batch.Trails.Count : batch.Ropes.Count;

        static int AppendSlice(CameraBatch batch, WorkerFill wf, int variant, int localStart, int localCount) =>
            variant == 1 ? batch.Cards.AppendSlice(wf.Cards, localStart, localCount)
            : variant == 2 ? batch.Trails.AppendSlice(wf.Trails, localStart, localCount)
            : batch.Ropes.AppendSlice(wf.Ropes, localStart, localCount);

        int UploadOrShareSlice(CameraBatch batch, int nodeIndex, WorkerFill wf, int variant, int localStart, int localCount)
        {
            if (variant != 0) return AppendSlice(batch, wf, variant, localStart, localCount);
            if (sharedRopeStarts.TryGetValue((nodeIndex, localStart), out int existing)) return existing;
            int start = batch.Ropes.AppendSlice(wf.Ropes, localStart, localCount);
            sharedRopeStarts[(nodeIndex, localStart)] = start;
            return start;
        }

        /// <summary>VRF ParticleSceneNode.IsWithinDrawDistance and GetDistanceFade, by the root's settings and bounds.</summary>
        static float DrawAlpha(Effect effect, in RenderView view, out bool within)
        {
            within = true;
            if (effect.Mdx != null) return 1f;
            var def = effect.System.Definition;
            if (def.IsScreenSpaceEffect || def.InfiniteBounds || !effect.HasBounds) return 1f;
            var nearest = Num.Vector3.Clamp(view.Location, effect.BoundsMin, effect.BoundsMax);
            float d2 = Num.Vector3.DistanceSquared(nearest, view.Location);
            if (def.MaxDrawDistanceSquared != float.MaxValue && d2 >= def.MaxDrawDistanceSquared) { within = false; return 0f; }
            if (def.StartFadeDistanceSquared == float.MaxValue || d2 <= def.StartFadeDistanceSquared) return 1f;
            return 1f - Mathf.Clamp01((d2 - def.StartFadeDistanceSquared) / (def.MaxDrawDistanceSquared - def.StartFadeDistanceSquared));
        }

        static RenderView CameraView(Camera camera) => new RenderView
        {
            Location = ToSource(camera.transform.position),
            Forward = Direction(camera.transform.forward),
            Right = Direction(camera.transform.right),
            Up = Direction(camera.transform.up),
            ProjectionM22 = camera.projectionMatrix.m11,
            WindowSize = new Num.Vector2(camera.pixelWidth, camera.pixelHeight),
        };

        StaticBatchEntry AcquireDynamicBlock(CameraBatch batch, SpriteCard card, ParticleSystem sampleSystem, int variant, float alpha)
        {
            if (!batch.DynamicBlocks.TryGetValue(card, out var pool) || pool.BaseTexture == null)
            {
                var baseTex = VfxLibrary.LayerTexture(card.Layers[0]);
                if (baseTex == null) return null;
                if (pool == null) batch.DynamicBlocks[card] = pool = new DynamicBlockPool();
                pool.BaseTexture = baseTex;
                pool.Entries.Clear();
                pool.Used = 0;
            }
            context.EffectAlpha = alpha;
            context.ScreenSpaceView = null;
            var u = sharedUniforms;
            StaticBatchEntry entry;
            if (pool.Used < pool.Entries.Count)
            {
                entry = pool.Entries[pool.Used++];
                card.UpdateDynamicUniforms(sampleSystem, context, u);
                SetDynamicUniforms(entry.Block, u, card.DynamicUniforms);
                return entry;
            }
            card.Uniforms(sampleSystem, context, u);
            var p = new MaterialPropertyBlock();
            if (!BindLayers(p, card)) return null;
            SetUniforms(p, u);
            entry = new StaticBatchEntry
            {
                Material = MaterialFor(u, variant, card.IsSimpleFastPath),
                Block = p,
                BaseTexture = pool.BaseTexture,
                Variant = (byte)variant,
            };
            var existingBuf = variant == 1 ? batch.CardBuffer : variant == 2 ? batch.TrailBuffer : batch.RopeBuffer;
            if (existingBuf != null)
            {
                p.SetBuffer(IdRecords, existingBuf);
                entry.BoundBuffer = existingBuf;
            }
            if (sheetTexture != null)
            {
                p.SetTexture(IdSheetCache, sheetTexture);
                entry.BoundSheet = sheetTexture;
            }
            pool.Entries.Add(entry);
            pool.Used++;
            return entry;
        }

        void SetDynamicUniforms(MaterialPropertyBlock p, SpritecardUniforms u, DynamicUniformFlags flags)
        {
            static Vector4 V(Num.Vector2 v) => new Vector4(v.X, v.Y, 0f, 0f);
            static Vector4 V3(Num.Vector3 v) => new Vector4(v.X, v.Y, v.Z, 0f);
            static Vector4 V4(Num.Vector4 v) => new Vector4(v.X, v.Y, v.Z, v.W);
            var v4 = scratchVec4;
            if ((flags & DynamicUniformFlags.LayerUvScaleOffset) != 0)
            {
                for (int l = 0; l < v4.Length; l++) v4[l] = V4(u.uLayerUvScaleOffset[l]);
                p.SetVectorArray(IdLayerUvScaleOffset, v4);
            }
            if ((flags & DynamicUniformFlags.LayerUvRotation) != 0) p.SetFloatArray(IdLayerUvRotation, u.uLayerUvRotation);
            if ((flags & DynamicUniformFlags.LayerBlend) != 0) p.SetFloatArray(IdLayerBlend, u.uLayerBlend);
            if ((flags & DynamicUniformFlags.LayerDistortion) != 0) p.SetFloatArray(IdLayerDistortion, u.uLayerDistortion);
            if ((flags & DynamicUniformFlags.LayerZoom) != 0)
            {
                p.SetFloatArray(IdLayerZoomScale, u.uLayerZoomScale);
                p.SetVector(IdFrameZoom, V(u.uFrameZoom));
            }
            if ((flags & DynamicUniformFlags.Overbright) != 0) p.SetFloat(IdOverbrightFactor, u.uOverbrightFactor);
            if ((flags & DynamicUniformFlags.AddSelf) != 0) p.SetFloat(IdAddSelfAmount, u.uAddSelfAmount);
            if ((flags & DynamicUniformFlags.Diffuse) != 0) p.SetFloat(IdDiffuseAmount, u.uDiffuseAmount);
            if ((flags & DynamicUniformFlags.SelfIllum) != 0) p.SetFloat(IdSelfIllumAmount, u.uSelfIllumAmount);
            if ((flags & DynamicUniformFlags.Desaturation) != 0) p.SetFloat(IdDesaturation, u.uDesaturation);
            if ((flags & DynamicUniformFlags.HsvShift) != 0) p.SetVector(IdHsvShift, V3(u.uHsvShift));
            if ((flags & DynamicUniformFlags.AlphaRemap) != 0) p.SetVector(IdAlphaRemap, V(u.uAlphaRemap));
            if ((flags & DynamicUniformFlags.DepthBias) != 0) p.SetFloat(IdDepthBias, u.uDepthBias);
            if ((flags & DynamicUniformFlags.FeatheringRange) != 0) p.SetVector(IdFeatheringRange, V(u.uFeatheringRange));
            if ((flags & DynamicUniformFlags.FeatheringFilter) != 0) p.SetFloat(IdFeatheringFilter, u.uFeatheringFilter);
            if ((flags & DynamicUniformFlags.AlphaRefSoftness) != 0) p.SetVector(IdAlphaReferenceSoftness, V(u.uAlphaReferenceSoftness));
            if ((flags & DynamicUniformFlags.RefractAmount) != 0) p.SetFloat(IdRefractAmount, u.uRefractAmount);
            if ((flags & DynamicUniformFlags.SizeBounds) != 0) p.SetVector(IdSizeBounds, V4(u.uSizeBounds));
            if ((flags & DynamicUniformFlags.CenterOffset) != 0) p.SetVector(IdCenterOffset, V(u.uCenterOffset));
            if ((flags & DynamicUniformFlags.TrailColors) != 0)
            {
                p.SetVector(IdTrailHeadColorScale, V3(u.uTrailHeadColorScale));
                p.SetVector(IdTrailTailColorScale, V3(u.uTrailTailColorScale));
            }
            if ((flags & DynamicUniformFlags.RopeVMapping) != 0) p.SetVector(IdRopeVMapping, V(u.uRopeVMapping));
        }

        StaticBatchEntry GetOrCreateStaticBlock(CameraBatch batch, SpriteCard card, ParticleSystem sampleSystem, int variant)
        {
            if (batch.StaticBlocks.TryGetValue(card, out var entry) && entry.BaseTexture != null)
                return entry;
            var baseTex = VfxLibrary.LayerTexture(card.Layers[0]);
            if (baseTex == null) return null;
            context.EffectAlpha = 1f;
            context.ScreenSpaceView = null;
            var u = sharedUniforms;
            card.Uniforms(sampleSystem, context, u);
            var p = entry?.Block ?? new MaterialPropertyBlock();
            if (!BindLayers(p, card)) return null;
            SetUniforms(p, u);
            if (entry == null) entry = new StaticBatchEntry { Block = p };
            entry.Material = MaterialFor(u, variant, card.IsSimpleFastPath);
            entry.BaseTexture = baseTex;
            entry.Variant = (byte)variant;
            var existingBuf = variant == 1 ? batch.CardBuffer : variant == 2 ? batch.TrailBuffer : batch.RopeBuffer;
            if (existingBuf != null)
            {
                entry.Block.SetBuffer(IdRecords, existingBuf);
                entry.BoundBuffer = existingBuf;
            }
            else entry.BoundBuffer = null;
            if (sheetTexture != null)
            {
                entry.Block.SetTexture(IdSheetCache, sheetTexture);
                entry.BoundSheet = sheetTexture;
            }
            else entry.BoundSheet = null;
            batch.StaticBlocks[card] = entry;
            return entry;
        }

        static bool Upload<T>(ref GraphicsBuffer buffer, FastList<T> records, int stride) where T : struct
        {
            if (records.Count == 0) return false;
            bool reallocated = false;
            if (buffer == null || buffer.count < records.Count || buffer.stride != stride)
            {
                buffer?.Release();
                buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Mathf.NextPowerOfTwo(Mathf.Max(records.Count, 256)), stride);
                reallocated = true;
            }
            buffer.SetData(records.Items, 0, 0, records.Count);
            return reallocated;
        }

        /// <summary>Binds each layer's texture; false when the base texture is missing (nothing to draw).</summary>
        static bool BindLayers(MaterialPropertyBlock p, SpriteCard card)
        {
            var layers = card.Layers;
            for (int l = 0; l < TextureLayer.MaxLayers; l++)
            {
                Texture t = Texture2D.whiteTexture;
                if (l < layers.Length)
                {
                    var found = VfxLibrary.LayerTexture(layers[l]);
                    if (found == null && l == 0) return false;
                    if (found != null) t = found;
                }
                p.SetTexture(LayerTextureIds[l], t);
            }
            return true;
        }

        void SetUniforms(MaterialPropertyBlock p, SpritecardUniforms u)
        {
            static float B(bool b) => b ? 1f : 0f;
            static Vector4 V(Num.Vector2 v) => new Vector4(v.X, v.Y, 0f, 0f);
            static Vector4 V3(Num.Vector3 v) => new Vector4(v.X, v.Y, v.Z, 0f);
            static Vector4 V4(Num.Vector4 v) => new Vector4(v.X, v.Y, v.Z, v.W);
            var v4 = scratchVec4;
            var f = scratchFloat;
            p.SetFloat(IdGammaCorrectVertexColors, B(u.uGammaCorrectVertexColors));
            p.SetFloat(IdDepthBias, u.uDepthBias);
            p.SetFloat(IdSizeClampAndFade, B(u.uSizeClampAndFade));
            p.SetVector(IdSizeBounds, V4(u.uSizeBounds));
            p.SetFloat(IdViewAngleFade, B(u.uViewAngleFade));
            p.SetVector(IdViewAngleFadeDots, V(u.uViewAngleFadeDots));
            p.SetVector(IdCenterOffset, V(u.uCenterOffset));
            p.SetVector(IdRopeVMapping, V(u.uRopeVMapping));
            p.SetFloat(IdClampV, B(u.uClampV));
            for (int l = 0; l < v4.Length; l++) v4[l] = V4(u.uLayerUvScaleOffset[l]);
            p.SetVectorArray(IdLayerUvScaleOffset, v4);
            p.SetFloatArray(IdLayerUvRotation, u.uLayerUvRotation);
            for (int l = 0; l < v4.Length; l++) v4[l] = V4(u.uLayerModesA[l]);
            p.SetVectorArray(IdLayerModesA, v4);
            for (int l = 0; l < v4.Length; l++) v4[l] = V4(u.uLayerModesB[l]);
            p.SetVectorArray(IdLayerModesB, v4);
            for (int l = 0; l < f.Length; l++) f[l] = B(u.uLayerLookup[l]);
            p.SetFloatArray(IdLayerLookup, f);
            p.SetFloat(IdAnyLayerHasSheet, B(u.uAnyLayerHasSheet));
            p.SetFloat(IdAlphaReferenceMode, u.uAlphaReferenceMode);
            p.SetFloat(IdAlphaRefWindowMode, u.uAlphaRefWindowMode);
            p.SetFloat(IdAlphaReference, B(u.uAlphaReference));
            for (int l = 0; l < v4.Length; l++) v4[l] = V(u.uLayerSheet[l]);
            p.SetVectorArray(IdLayerSheet, v4);
            p.SetVector(IdFrameZoom, V(u.uFrameZoom));
            p.SetFloat(IdAnimationRate, u.uAnimationRate);
            p.SetFloat(IdAnimateInFps, B(u.uAnimateInFps));
            p.SetFloat(IdCropFrames, B(u.uCropFrames));
            p.SetVector(IdTrailHeadColorScale, V3(u.uTrailHeadColorScale));
            p.SetVector(IdTrailTailColorScale, V3(u.uTrailTailColorScale));

            p.SetFloat(IdBlendMode, (int)u.BlendMode);
            p.SetFloat(IdOverbrightFactor, u.uOverbrightFactor);
            p.SetFloat(IdAddSelfAmount, u.uAddSelfAmount);
            p.SetFloat(IdDiffuseAmount, u.uDiffuseAmount);
            p.SetFloat(IdSelfIllumAmount, u.uSelfIllumAmount);
            p.SetFloat(IdDesaturation, u.uDesaturation);
            p.SetFloat(IdBlendFrames, B(u.uBlendFrames));
            p.SetFloat(IdMaxLuminanceFrameBlend, B(u.uMaxLuminanceFrameBlend));
            p.SetFloat(IdLightingMode, u.uLightingMode);
            p.SetVector(IdHsvShift, V3(u.uHsvShift));
            p.SetVector(IdAlphaRemap, V(u.uAlphaRemap));
            p.SetVector(IdEdgeSoftness, V(u.uEdgeSoftness));
            p.SetFloat(IdOutline, B(u.uOutline));
            p.SetVector(IdOutlineColor, V4(u.uOutlineColor));
            p.SetVector(IdOutlineRanges, V4(u.uOutlineRanges));
            p.SetFloat(IdFeathering, B(u.uFeathering));
            p.SetVector(IdFeatheringRange, V(u.uFeatheringRange));
            p.SetFloat(IdFeatheringFilter, u.uFeatheringFilter);
            p.SetFloat(IdFogParticles, B(u.uFogParticles));
            p.SetFloat(IdSaturateColor, B(u.uSaturateColor));
            p.SetFloat(IdUnsignedBlendAlpha, B(u.uUnsignedBlendAlpha));
            p.SetFloat(IdClampLayers, B(u.uClampLayers));
            p.SetVector(IdAlphaReferenceOpaque, V(u.uAlphaReferenceOpaque));
            p.SetVector(IdAlphaReferenceSoftness, V(u.uAlphaReferenceSoftness));
            p.SetFloat(IdRefract, B(u.uRefract));
            p.SetFloat(IdRefractAmount, u.uRefractAmount);
            p.SetFloat(IdRefractBlurRadius, u.uRefractBlurRadius);
            p.SetFloat(IdRefractBlurBox, B(u.uRefractBlurBox));
            p.SetFloat(IdRefractSolid, B(u.uRefractSolid));
            p.SetFloat(IdLayerCount, u.uLayerCount);
            for (int l = 0; l < f.Length; l++) f[l] = u.uLayerChannels[l];
            p.SetFloatArray(IdLayerChannels, f);
            for (int l = 0; l < f.Length; l++) f[l] = u.uLayerBlendMode[l];
            p.SetFloatArray(IdLayerBlendMode, f);
            for (int l = 0; l < f.Length; l++) f[l] = u.uLayerEffectMode[l];
            p.SetFloatArray(IdLayerEffectMode, f);
            p.SetFloatArray(IdLayerBlend, u.uLayerBlend);
            p.SetFloatArray(IdLayerDistortion, u.uLayerDistortion);
            p.SetFloatArray(IdLayerZoomScale, u.uLayerZoomScale);
            for (int l = 0; l < f.Length; l++) f[l] = B(u.uLayerRaw[l]);
            p.SetFloatArray(IdLayerRaw, f);
            for (int l = 0; l < f.Length; l++) f[l] = B(u.uLayerClamp[l]);
            p.SetFloatArray(IdLayerClamp, f);
        }

        bool UploadSheetCache()
        {
            var cache = context.Sheets;
            int height = Mathf.Max(1, cache.Height);
            bool reallocated = false;
            if (sheetTexture == null || sheetTexture.height != height)
            {
                // Defer destruction until next LateUpdate so earlier cameras' RenderGraph passes keep reading their recorded sheet.
                if (sheetTexture != null) retiredSheets.Add(sheetTexture);
                sheetTexture = new Texture2D(SheetCache.Columns, height, GraphicsFormat.R16G16B16A16_UNorm, TextureCreationFlags.None)
                {
                    filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "VFX sheet cache",
                };
                Shader.SetGlobalTexture(IdSheetCache, sheetTexture);
                sheetVersion = -1;
                reallocated = true;
            }
            if (sheetVersion == cache.Version || cache.Height == 0) return reallocated;
            sheetTexture.SetPixelData(cache.Texels, 0);
            sheetTexture.Apply(false);
            sheetVersion = cache.Version;
            return reallocated;
        }

        /// <summary>VRF SpritecardStateScope: blend by output mode, depth by the z buffering settings, both faces.</summary>
        Material MaterialFor(SpritecardUniforms u, int variant, bool simple) =>
            MaterialFor(u.BlendMode, u.Opaque, u.DepthTest, u.ReverseDepthTest, variant, simple);

        Material MaterialFor(ParticleBlendMode blendMode, bool opaque, bool depthTest, bool reverseDepthTest, int variant, bool simple)
        {
            UnityEngine.Rendering.BlendMode src, dst;
            var op = UnityEngine.Rendering.BlendOp.Add;
            if (opaque) { src = UnityEngine.Rendering.BlendMode.One; dst = UnityEngine.Rendering.BlendMode.Zero; }
            else if (blendMode == ParticleBlendMode.PARTICLE_OUTPUT_BLEND_MODE_MOD2X) { src = UnityEngine.Rendering.BlendMode.DstColor; dst = UnityEngine.Rendering.BlendMode.SrcColor; }
            else if (blendMode == ParticleBlendMode.PARTICLE_OUTPUT_BLEND_MODE_LIGHTEN) { src = dst = UnityEngine.Rendering.BlendMode.One; op = UnityEngine.Rendering.BlendOp.Max; }
            else { src = UnityEngine.Rendering.BlendMode.One; dst = UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha; }
            var ztest = !depthTest ? UnityEngine.Rendering.CompareFunction.Always
                : reverseDepthTest ? UnityEngine.Rendering.CompareFunction.Greater : UnityEngine.Rendering.CompareFunction.LessEqual;
            int zwrite = opaque ? 1 : 0;
            var key = ((int)src, (int)dst, (int)op, (int)ztest, zwrite, variant, simple);
            if (materials.TryGetValue(key, out var m)) return m;
            m = new Material(spritecardShader) { name = "VFX spritecard" };
            m.SetFloat("_SrcBlend", (float)src);
            m.SetFloat("_DstBlend", (float)dst);
            m.SetFloat("_BlendOp", (float)op);
            m.SetFloat("_ZTest", (float)ztest);
            m.SetFloat("_ZWrite", zwrite);
            if (variant == 1) m.EnableKeyword("INSTANCED_CARD");
            else if (variant == 2) m.EnableKeyword("INSTANCED_TRAIL");
            if (simple) m.EnableKeyword("SIMPLE_CARD");
            return materials[key] = m;
        }
    }
}
