using System;
using System.Collections.Generic;
using System.Threading;
using Fbt.Vfx;
using UnityEngine;
using Num = System.Numerics;
using ParticleSystem = Fbt.Vfx.ParticleSystem;

namespace Fbt.View
{
    public sealed partial class VfxPlayer
    {
        /// <summary>Array-backed growable list supporting zero-alloc Array.Copy slice merges and direct GraphicsBuffer.SetData.</summary>
        sealed class FastList<T>
        {
            public T[] Items = Array.Empty<T>();
            public int Count;

            public void Clear() => Count = 0;

            public void EnsureCapacity(int needed)
            {
                if (Items.Length >= needed) return;
                int cap = Items.Length == 0 ? 64 : Items.Length * 2;
                while (cap < needed) cap *= 2;
                Array.Resize(ref Items, cap);
            }

            public int AppendFrom(List<T> src)
            {
                int n = src.Count;
                int start = Count;
                EnsureCapacity(start + n);
                src.CopyTo(0, Items, start, n);
                Count = start + n;
                return start;
            }

            public int AppendSlice(List<T> src, int srcOffset, int n)
            {
                int start = Count;
                EnsureCapacity(start + n);
                src.CopyTo(srcOffset, Items, start, n);
                Count = start + n;
                return start;
            }

            public int AppendSlice(FastList<T> src, int srcOffset, int n)
            {
                int start = Count;
                EnsureCapacity(start + n);
                Array.Copy(src.Items, srcOffset, Items, start, n);
                Count = start + n;
                return start;
            }
        }

        enum ParallelJob : byte { Step = 1, Fill = 2 }

        static readonly int MaxWorkerSlots = Mathf.Clamp(Environment.ProcessorCount, 1, 12);

        readonly object workerLock = new object();
        readonly ManualResetEventSlim workersDone = new ManualResetEventSlim(false, 64);
        Thread[] workerThreads;
        int bgWorkerCount;
        int workGeneration;
        bool stopWorkers;
        ParallelJob currentJob;
        int currentWorkCount, currentWorkBatch, nextWorkIndex, pendingWorkers;

#if UNITY_EDITOR
        bool reloadHooked;
        void OnBeforeAssemblyReload() => DisposeWorkers();
#endif

        void EnsureWorkers()
        {
            if (workerThreads != null) return;
            bgWorkerCount = Mathf.Max(0, MaxWorkerSlots - 1);
            stopWorkers = false;
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
                reloadHooked = true;
            }
#endif
            workerThreads = new Thread[bgWorkerCount];
            for (int i = 0; i < bgWorkerCount; i++)
            {
                var t = new Thread(WorkerLoop) { IsBackground = true, Name = "Fbt.VfxWorker." + (i + 1) };
                workerThreads[i] = t;
                t.Start(i + 1);
            }
        }

        void DisposeWorkers()
        {
#if UNITY_EDITOR
            if (reloadHooked)
            {
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
                reloadHooked = false;
            }
#endif
            if (workerThreads == null) return;
            lock (workerLock)
            {
                stopWorkers = true;
                Monitor.PulseAll(workerLock);
            }
            for (int i = 0; i < workerThreads.Length; i++)
                workerThreads[i]?.Join(200);
            workerThreads = null;
            bgWorkerCount = 0;
        }

        void RunParallel(ParallelJob job, int count, int batchSize)
        {
            if (count <= 0) return;
            EnsureWorkers();
            if (bgWorkerCount == 0 || count <= batchSize)
            {
                currentJob = job;
                for (int i = 0; i < count; i++) ExecuteWorkItem(i, 0);
                return;
            }
            currentJob = job;
            currentWorkCount = count;
            currentWorkBatch = batchSize;
            nextWorkIndex = 0;
            pendingWorkers = bgWorkerCount + 1;
            workersDone.Reset();
            lock (workerLock)
            {
                workGeneration++;
                Monitor.PulseAll(workerLock);
            }
            DrainWorkItems(0);
            if (Interlocked.Decrement(ref pendingWorkers) != 0)
                workersDone.Wait();
        }

        void WorkerLoop(object boxedId)
        {
            int workerId = (int)boxedId;
            int seenGen = 0;
            while (true)
            {
                lock (workerLock)
                {
                    while (!stopWorkers && workGeneration == seenGen)
                        Monitor.Wait(workerLock);
                    if (stopWorkers) return;
                    seenGen = workGeneration;
                }
                DrainWorkItems(workerId);
                if (Interlocked.Decrement(ref pendingWorkers) == 0)
                    workersDone.Set();
            }
        }

        void DrainWorkItems(int workerId)
        {
            int count = currentWorkCount;
            int batch = currentWorkBatch;
            var job = currentJob;
            while (true)
            {
                int start = Interlocked.Add(ref nextWorkIndex, batch) - batch;
                if (start >= count) break;
                int end = start + batch;
                if (end > count) end = count;
                if (job == ParallelJob.Step)
                {
                    for (int i = start; i < end; i++) StepParallelAt(i);
                }
                else
                {
                    for (int i = start; i < end; i++) FillNodeAt(i, workerId);
                }
            }
        }

        void ExecuteWorkItem(int index, int workerId)
        {
            if (currentJob == ParallelJob.Step) StepParallelAt(index);
            else FillNodeAt(index, workerId);
        }

        static void CollectFillNodes(int effectIndex, ParticleSystem s, float alpha, List<FillNode> into, ref int heavyCount, ref int ropeCount, ref int totalParticles)
        {
            if (s.Disabled) return;
            int pCount = s.Particles.Count;
            if (pCount > 0)
            {
                var renderers = s.Definition.Renderers;
                bool hasCard = false, hasRope = false;
                for (int i = 0; i < renderers.Count; i++)
                {
                    if (renderers[i] is SpriteCard)
                    {
                        hasCard = true;
                        if (renderers[i] is RenderRopes) { hasRope = true; break; }
                    }
                }
                if (hasCard)
                {
                    totalParticles += pCount;
                    if (hasRope) ropeCount++;
                    bool heavy = (hasRope && pCount >= 96) || pCount >= 400;
                    if (heavy) heavyCount++;
                    into.Add(new FillNode { EffectIndex = effectIndex, System = s, Alpha = alpha, Heavy = heavy });
                }
            }
            var children = s.Children;
            for (int i = 0; i < children.Count; i++)
                CollectFillNodes(effectIndex, children[i], alpha, into, ref heavyCount, ref ropeCount, ref totalParticles);
        }

        void FillNodeAt(int index, int workerId)
        {
            var node = fillNodes[index];
            var s = node.System;
            var wf = workerFills[workerId];
            var draws = nodeDraws[index];
            draws.Clear();
            bool screenSpace = s.Definition.IsScreenSpaceEffect;
            wf.Context.Camera = currentView;
            wf.Context.EffectAlpha = node.Alpha;
            wf.Context.ScreenSpaceView = screenSpace ? currentScreenView : (RenderView?)null;
            var renderers = s.Definition.Renderers;
            byte wByte = (byte)workerId;
            for (int i = 0; i < renderers.Count; i++)
            {
                if (!(renderers[i] is SpriteCard card) || !card.Draws(s)) continue;
                switch (card)
                {
                    case RenderSprites sprites:
                    {
                        int start = wf.Cards.Count;
                        sprites.FillAppend(s, wf.Context, wf.Cards);
                        int count = wf.Cards.Count - start;
                        if (count > 0)
                            draws.Add(new FilledDraw { System = s, Card = card, Variant = 1, LocalStart = start, LocalCount = count, VertexCount = count * 6, Worker = wByte, ScreenSpace = screenSpace });
                        break;
                    }
                    case RenderTrails trails:
                    {
                        int start = wf.Trails.Count;
                        trails.FillAppend(s, wf.Context, wf.Trails);
                        int count = wf.Trails.Count - start;
                        if (count > 0)
                            draws.Add(new FilledDraw { System = s, Card = card, Variant = 2, LocalStart = start, LocalCount = count, VertexCount = count * 6, Worker = wByte, ScreenSpace = screenSpace });
                        break;
                    }
                    case RenderRopes ropes:
                    {
                        bool shared = false;
                        for (int d = 0; d < draws.Count; d++)
                        {
                            var prev = draws[d];
                            if (prev.Variant == 0 && prev.Card is RenderRopes prevRope && ropes.TryShareGeometry(prevRope, s, wf.Context))
                            {
                                draws.Add(new FilledDraw { System = s, Card = card, Variant = 0, LocalStart = prev.LocalStart, LocalCount = prev.LocalCount, VertexCount = prev.VertexCount, Worker = wByte, ScreenSpace = screenSpace });
                                shared = true;
                                break;
                            }
                        }
                        if (shared) break;
                        int start = wf.Ropes.Count;
                        ropes.FillRaw(s, wf.Context, ref wf.Ropes.Items, ref wf.Ropes.Count);
                        int count = wf.Ropes.Count - start;
                        if (count > 0)
                            draws.Add(new FilledDraw { System = s, Card = card, Variant = 0, LocalStart = start, LocalCount = count, VertexCount = count / 4 * 6, Worker = wByte, ScreenSpace = screenSpace });
                        break;
                    }
                }
            }
        }

        void StepParallelAt(int index)
        {
            var ef = parallelStep[index];
            if (ef.Mdx != null)
            {
                ef.Mdx.Step(currentStepDt * ef.TimeScale);
                if (!ef.Mdx.IsFinished) UpdateBounds(ef);
                return;
            }
            ef.System.Step(currentStepDt * ef.TimeScale);
            if (!ef.System.IsFinished) UpdateBounds(ef);
        }

        void SnapshotBoundModels(ParticleSystem s)
        {
            int maxCp = s.HighestControlPoint;
            for (int c = 0; c <= maxCp; c++)
            {
                var cp = s.ControlPoint(c);
                if (cp.Model is UnityParticleModel upm) _ = upm.Geometry;
                if (cp.ModelObject is SceneModelObject smo)
                {
                    smo.BeginFrame(snapshotFrame);
                    snapshottedModels.Add(smo);
                }
            }
            for (int i = 0; i < s.Children.Count; i++) SnapshotBoundModels(s.Children[i]);
        }

        /// <summary>Model renderers draw through scene objects (VRF model scene nodes), placed once a frame.</summary>
        void DrawModels(Effect effect, Camera cam)
        {
            float alpha = 1f;
            bool within = true;
            if (cam != null)
            {
                modelContext.Camera = CameraView(cam);
                alpha = DrawAlpha(effect, modelContext.Camera, out within);
            }
            modelContext.EffectAlpha = alpha;
            modelDrawer.Draw(effect.System, modelContext, within);
        }

        static void Wants(ParticleSystem s, ref bool depth, ref bool color)
        {
            if (s.Disabled) return;
            var renderers = s.Definition.Renderers;
            for (int i = 0; i < renderers.Count; i++)
                if (renderers[i] is SpriteCard card && (card.WantsSceneDepth || card.WantsSceneColor) && card.Draws(s))
                {
                    depth |= card.WantsSceneDepth;
                    color |= card.WantsSceneColor;
                }
            var children = s.Children;
            for (int i = 0; i < children.Count; i++) Wants(children[i], ref depth, ref color);
        }

        /// <summary>Whole-tree particle bounds (positions grown by scaled radii and trail length) for distance fade and frustum culling.</summary>
        static void UpdateBounds(Effect effect)
        {
            if (effect.Mdx != null)
            {
                effect.HasBounds = effect.Mdx.HasBounds;
                if (effect.HasBounds)
                {
                    effect.BoundsMin = effect.Mdx.BoundsMin;
                    effect.BoundsMax = effect.Mdx.BoundsMax;
                }
                return;
            }
            float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
            bool any = false;
            ExpandBounds(effect.System, ref minX, ref minY, ref minZ, ref maxX, ref maxY, ref maxZ, ref any);
            if (!any) { effect.HasBounds = false; return; }
            effect.BoundsMin = new Num.Vector3(minX, minY, minZ);
            effect.BoundsMax = new Num.Vector3(maxX, maxY, maxZ);
            effect.HasBounds = true;
        }

        static void ExpandBounds(ParticleSystem s, ref float minX, ref float minY, ref float minZ, ref float maxX, ref float maxY, ref float maxZ, ref bool any)
        {
            if (s.Disabled) return;
            var b = s.Particles;
            int count = b.Count;
            if (count > 0)
            {
                any = true;
                float rScale = 1f, trailPad = 0f;
                var renderers = s.Definition.Renderers;
                for (int rIdx = 0; rIdx < renderers.Count; rIdx++)
                {
                    if (renderers[rIdx] is FunctionRenderer fr)
                    {
                        float rs = System.MathF.Abs(fr.RadiusScale.Eval(s));
                        if (rs > rScale) rScale = rs;
                        if (fr is RenderTrails tr && tr.MaxLength > trailPad) trailPad = tr.MaxLength;
                    }
                }
                var pos = b.TryVectors(Field.Position); var cPos = b.ConstantVectors[(int)Field.Position];
                var radius = b.TryFloats(Field.Radius); float cRadius = b.ConstantFloats[(int)Field.Radius];
                for (int i = 0; i < count; i++)
                {
                    var p = pos != null ? pos[i] : cPos;
                    float r = System.MathF.Abs(radius != null ? radius[i] : cRadius) * rScale + trailPad;
                    float x0 = p.X - r, y0 = p.Y - r, z0 = p.Z - r;
                    float x1 = p.X + r, y1 = p.Y + r, z1 = p.Z + r;
                    if (x0 < minX) minX = x0; if (y0 < minY) minY = y0; if (z0 < minZ) minZ = z0;
                    if (x1 > maxX) maxX = x1; if (y1 > maxY) maxY = y1; if (z1 > maxZ) maxZ = z1;
                }
            }
            var children = s.Children;
            for (int i = 0; i < children.Count; i++)
                ExpandBounds(children[i], ref minX, ref minY, ref minZ, ref maxX, ref maxY, ref maxZ, ref any);
        }
    }
}
