using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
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

            public int AppendSlice(T[] src, int srcOffset, int n)
            {
                int start = Count;
                EnsureCapacity(start + n);
                Array.Copy(src, srcOffset, Items, start, n);
                Count = start + n;
                return start;
            }
        }

        enum ParallelJob : byte { Step = 1, Fill = 2 }

        [StructLayout(LayoutKind.Explicit, Size = 128)]
        struct PaddedInt
        {
            [FieldOffset(64)] public int Value;
        }

        [StructLayout(LayoutKind.Explicit, Size = 128)]
        struct PaddedBoundsResult
        {
            [FieldOffset(64)] public Num.Vector3 BoundsMin;
            [FieldOffset(76)] public Num.Vector3 BoundsMax;
            [FieldOffset(88)] public byte HasBounds;
        }

        struct StepWorkItem
        {
            public Effect Effect;
            public ParticleSystem Child;
            public float ChildDt;
            public int Weight;
            public int SplitEffectIndex;
        }

        sealed class StepWorkWeightDescComparer : IComparer<StepWorkItem>
        {
            public static readonly StepWorkWeightDescComparer Instance = new StepWorkWeightDescComparer();
            public int Compare(StepWorkItem a, StepWorkItem b) => b.Weight.CompareTo(a.Weight);
        }

        static readonly int MaxWorkerSlots = Mathf.Clamp(Environment.ProcessorCount - 2, 1, 6);

        readonly object workerLock = new object();
        readonly ManualResetEventSlim workersDone = new ManualResetEventSlim(false, 64);
        Thread[] workerThreads;
        int bgWorkerCount;
        int workGeneration;
        int wakeBudget;
        bool stopWorkers;
        ParallelJob currentJob;
        int currentWorkCount, currentWorkBatch, currentMaxRopeSubdivisions;
        PaddedInt nextWorkIndex;
        PaddedInt pendingWorkers;
        ExceptionDispatchInfo workerException;
        readonly List<int> fillOrder = new List<int>();
        StepWorkItem[] stepWorkItems = new StepWorkItem[64];
        PaddedBoundsResult[] stepBoundsResults = new PaddedBoundsResult[64];
        int stepWorkCount;
        readonly List<Effect> splitBoundsEffects = new List<Effect>();
        readonly List<bool> splitBoundsActive = new List<bool>();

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

        void RunParallel(ParallelJob job, int count, int batchSize, int maxWorkers = 0)
        {
            if (count <= 0) return;
            EnsureWorkers();
            int jobsNeeded = (count + batchSize - 1) / batchSize;
            int bgCap = maxWorkers > 0 ? Mathf.Min(bgWorkerCount, maxWorkers - 1) : bgWorkerCount;
            int neededBg = Mathf.Min(bgCap, jobsNeeded - 1);
            if (neededBg <= 0)
            {
                currentJob = job;
                for (int i = 0; i < count; i++) ExecuteWorkItem(i, 0);
                return;
            }
            currentJob = job;
            currentWorkCount = count;
            currentWorkBatch = batchSize;
            nextWorkIndex.Value = 0;
            workerException = null;
            pendingWorkers.Value = neededBg + 1;
            workersDone.Reset();
            lock (workerLock)
            {
                workGeneration++;
                wakeBudget = neededBg;
                for (int i = 0; i < neededBg; i++) Monitor.Pulse(workerLock);
            }
            Exception mainEx = null;
            try
            {
                DrainWorkItems(0);
            }
            catch (Exception ex)
            {
                mainEx = ex;
            }
            finally
            {
                if (Interlocked.Decrement(ref pendingWorkers.Value) != 0)
                    workersDone.Wait();
            }
            if (mainEx != null) ExceptionDispatchInfo.Capture(mainEx).Throw();
            workerException?.Throw();
        }

        void WorkerLoop(object boxedId)
        {
            int workerId = (int)boxedId;
            int seenGen = 0;
            while (true)
            {
                lock (workerLock)
                {
                    while (!stopWorkers && (workGeneration == seenGen || wakeBudget <= 0))
                        Monitor.Wait(workerLock);
                    if (stopWorkers) return;
                    seenGen = workGeneration;
                    wakeBudget--;
                }
                try
                {
                    DrainWorkItems(workerId);
                }
                catch (Exception ex)
                {
                    Interlocked.CompareExchange(ref workerException, ExceptionDispatchInfo.Capture(ex), null);
                }
                finally
                {
                    if (Interlocked.Decrement(ref pendingWorkers.Value) == 0)
                        workersDone.Set();
                }
            }
        }

        void DrainWorkItems(int workerId)
        {
            int count = currentWorkCount;
            int batch = currentWorkBatch;
            var job = currentJob;
            while (true)
            {
                int start = Interlocked.Add(ref nextWorkIndex.Value, batch) - batch;
                if (start >= count) break;
                int end = start + batch;
                if (end > count) end = count;
                if (job == ParallelJob.Step)
                {
                    for (int i = start; i < end; i++) StepParallelAt(i);
                }
                else
                {
                    for (int i = start; i < end; i++) FillNodeAt(fillOrder[i], workerId);
                }
            }
        }

        void ExecuteWorkItem(int index, int workerId)
        {
            if (currentJob == ParallelJob.Step) StepParallelAt(index);
            else FillNodeAt(fillOrder[index], workerId);
        }

        static void CollectFillNodes(int effectIndex, ParticleSystem s, float alpha, List<FillNode> into,
            ref int heavyCount, ref int ropeNodeCount, ref int ropeRendererCount, ref int ropeParticleCount, ref int totalParticles)
        {
            if (s.Disabled) return;
            int pCount = s.Particles.Count;
            if (pCount > 0)
            {
                var renderers = s.Definition.Renderers;
                bool hasCard = false;
                int nodeRopes = 0;
                for (int i = 0; i < renderers.Count; i++)
                {
                    if (renderers[i] is SpriteCard)
                    {
                        hasCard = true;
                        if (renderers[i] is RenderRopes) nodeRopes++;
                    }
                }
                if (hasCard)
                {
                    totalParticles += pCount;
                    bool hasRope = nodeRopes > 0;
                    if (hasRope)
                    {
                        ropeNodeCount++;
                        ropeRendererCount += nodeRopes;
                        ropeParticleCount += pCount * nodeRopes;
                    }
                    bool heavy = (hasRope && pCount >= 96) || pCount >= 400;
                    if (heavy) heavyCount++;
                    into.Add(new FillNode { EffectIndex = effectIndex, System = s, Alpha = alpha, Heavy = heavy });
                }
            }
            var children = s.Children;
            for (int i = 0; i < children.Count; i++)
                CollectFillNodes(effectIndex, children[i], alpha, into,
                    ref heavyCount, ref ropeNodeCount, ref ropeRendererCount, ref ropeParticleCount, ref totalParticles);
        }

        void FillNodeAt(int index, int workerId)
        {
            var node = fillNodes[index];
            var wf = workerFills[workerId];
            if (node.Mdx != null)
            {
                var slot = mdxFillSlots[node.MdxSlot];
                slot.Worker = (byte)workerId;
                slot.Draws.Clear();
                node.Mdx.Fill(in currentView, node.Alpha, ref wf.Wc3Vertices.Items, ref wf.Wc3Vertices.Count, slot.Draws,
                    indexedQuads: true, indexedGeosets: true, skipUnshadedNormals: true);
                return;
            }
            var s = node.System;
            var draws = nodeDraws[index];
            draws.Clear();
            bool screenSpace = s.Definition.IsScreenSpaceEffect;
            wf.Context.Camera = currentView;
            wf.Context.EffectAlpha = node.Alpha;
            wf.Context.ScreenSpaceView = screenSpace ? currentScreenView : (RenderView?)null;
            wf.Context.MaxRopeSubdivisions = screenSpace ? 0 : currentMaxRopeSubdivisions;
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
                        sprites.FillRaw(s, wf.Context, ref wf.Cards.Items, ref wf.Cards.Count);
                        int count = wf.Cards.Count - start;
                        if (count > 0)
                            draws.Add(new FilledDraw { System = s, Card = card, Variant = 1, LocalStart = start, LocalCount = count, VertexCount = count * 6, Worker = wByte, ScreenSpace = screenSpace });
                        break;
                    }
                    case RenderBlobs blobs:
                    {
                        int start = wf.Cards.Count;
                        blobs.FillRaw(s, wf.Context, ref wf.Cards.Items, ref wf.Cards.Count);
                        int count = wf.Cards.Count - start;
                        if (count > 0)
                            draws.Add(new FilledDraw { System = s, Card = card, Variant = 1, LocalStart = start, LocalCount = count, VertexCount = count * 6, Worker = wByte, ScreenSpace = screenSpace });
                        break;
                    }
                    case RenderTrails trails:
                    {
                        int start = wf.Trails.Count;
                        trails.FillRaw(s, wf.Context, ref wf.Trails.Items, ref wf.Trails.Count);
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
                        for (int d = 0; d < draws.Count; d++)
                        {
                            var prev = draws[d];
                            if (prev.Variant == 0 && prev.Card is RenderRopes prevRope
                                && ropes.TryCopyScaledGeometry(prevRope, s, wf.Context, wf.Ropes.Items, prev.LocalStart, prev.LocalCount, ref wf.Ropes.Items, ref wf.Ropes.Count))
                            {
                                int copied = wf.Ropes.Count - start;
                                if (copied > 0)
                                    draws.Add(new FilledDraw { System = s, Card = card, Variant = 0, LocalStart = start, LocalCount = copied, VertexCount = (copied / 2) * 6, Worker = wByte, ScreenSpace = screenSpace });
                                shared = true;
                                break;
                            }
                        }
                        if (shared) break;
                        ropes.FillSamplesRaw(s, wf.Context, ref wf.Ropes.Items, ref wf.Ropes.Count);
                        int count = wf.Ropes.Count - start;
                        if (count > 0)
                            draws.Add(new FilledDraw { System = s, Card = card, Variant = 0, LocalStart = start, LocalCount = count, VertexCount = (count / 2) * 6, Worker = wByte, ScreenSpace = screenSpace });
                        break;
                    }
                }
            }
        }

        void AddStepWork(in StepWorkItem item)
        {
            if (stepWorkCount == stepWorkItems.Length)
            {
                int newCap = stepWorkItems.Length == 0 ? 64 : stepWorkItems.Length * 2;
                Array.Resize(ref stepWorkItems, newCap);
                Array.Resize(ref stepBoundsResults, newCap);
            }
            stepWorkItems[stepWorkCount++] = item;
        }

        void RunParallelSteps(float dt)
        {
            currentStepDt = dt;
            stepWorkCount = 0;
            splitBoundsEffects.Clear();
            splitBoundsActive.Clear();
            int parallelParticles = 0, parallelNodes = 0;
            for (int i = 0; i < parallelStep.Count; i++)
            {
                var pe = parallelStep[i];
                if (pe.Mdx != null)
                {
                    int weight = pe.Mdx.LiveParticleCount + Math.Max(pe.Mdx.Definition.TotalGeosetVertices >> 3, pe.Mdx.Definition.GeosetCount * 8);
                    parallelParticles += weight;
                    parallelNodes++;
                    AddStepWork(new StepWorkItem { Effect = pe, Weight = weight + 1, SplitEffectIndex = -1 });
                    continue;
                }
                var sys = pe.System;
                var def = sys.Definition;
                int pCount = sys.Particles.Count;
                var children = sys.Children;
                for (int c = 0; c < children.Count; c++) pCount += children[c].Particles.Count;
                parallelNodes += def.TreeNodeCount;
                parallelParticles += pCount;
                if (MaxWorkerSlots > 1 && def.CanStepChildrenInParallel && children.Count >= 2)
                {
                    if (sys.BeginParallelChildStep(dt * pe.TimeScale, out float childDt))
                    {
                        int splitIdx = splitBoundsEffects.Count;
                        splitBoundsEffects.Add(pe);
                        int targetSplit = !pe.Hidden && !def.IsScreenSpaceEffect ? splitIdx : -1;
                        for (int c = 0; c < children.Count; c++)
                        {
                            var child = children[c];
                            if (child.Disabled) continue;
                            AddStepWork(new StepWorkItem
                            {
                                Child = child,
                                ChildDt = childDt,
                                Weight = child.Definition.TreeNodeCount * 8 + child.Particles.Count,
                                SplitEffectIndex = targetSplit,
                            });
                        }
                    }
                    else if (!sys.IsFinished)
                    {
                        UpdateBounds(pe);
                    }
                }
                else
                {
                    AddStepWork(new StepWorkItem { Effect = pe, Weight = def.TreeNodeCount * 8 + pCount, SplitEffectIndex = -1 });
                }
            }
            try
            {
                if (splitBoundsEffects.Count > 0)
                {
                    for (int i = 0; i < stepWorkCount; i++)
                        stepBoundsResults[i].HasBounds = 0;
                }
                bool useParallel = MaxWorkerSlots > 1 && stepWorkCount >= 2
                    && (parallelParticles >= 192 || parallelNodes >= 24 || (stepWorkCount >= 8 && parallelParticles >= 96));
                if (useParallel)
                {
                    Array.Sort(stepWorkItems, 0, stepWorkCount, StepWorkWeightDescComparer.Instance);
                    int maxWorkers = Mathf.Clamp(Mathf.Max(parallelParticles / 128, parallelNodes / 16) + 1, 2, MaxWorkerSlots);
                    RunParallel(ParallelJob.Step, stepWorkCount, 1, maxWorkers);
                }
                else
                {
                    for (int i = 0; i < stepWorkCount; i++) StepParallelAt(i);
                }
                if (splitBoundsEffects.Count > 0)
                {
                    for (int i = 0; i < splitBoundsEffects.Count; i++)
                    {
                        var ef = splitBoundsEffects[i];
                        ef.System.EndParallelChildStep();
                        bool active = !ef.System.IsFinished && !ef.Hidden && !ef.System.Definition.IsScreenSpaceEffect;
                        splitBoundsActive.Add(active);
                        if (!active)
                        {
                            if (!ef.System.IsFinished) ef.HasBounds = false;
                            continue;
                        }
                        float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
                        float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
                        bool any = false;
                        ExpandSelfBounds(ef.System, ref minX, ref minY, ref minZ, ref maxX, ref maxY, ref maxZ, ref any);
                        ef.HasBounds = any;
                        if (any)
                        {
                            ef.BoundsMin = new Num.Vector3(minX, minY, minZ);
                            ef.BoundsMax = new Num.Vector3(maxX, maxY, maxZ);
                        }
                    }
                    for (int i = 0; i < stepWorkCount; i++)
                    {
                        ref readonly var item = ref stepWorkItems[i];
                        ref readonly var br = ref stepBoundsResults[i];
                        if (item.Child == null || item.SplitEffectIndex < 0 || br.HasBounds == 0) continue;
                        if (!splitBoundsActive[item.SplitEffectIndex]) continue;
                        var ef = splitBoundsEffects[item.SplitEffectIndex];
                        if (!ef.HasBounds)
                        {
                            ef.BoundsMin = br.BoundsMin;
                            ef.BoundsMax = br.BoundsMax;
                            ef.HasBounds = true;
                        }
                        else
                        {
                            ef.BoundsMin = Num.Vector3.Min(ef.BoundsMin, br.BoundsMin);
                            ef.BoundsMax = Num.Vector3.Max(ef.BoundsMax, br.BoundsMax);
                        }
                    }
                }
            }
            finally
            {
                for (int i = 0; i < splitBoundsEffects.Count; i++)
                    splitBoundsEffects[i].System.EndParallelChildStep();
                if (stepWorkCount > 0) Array.Clear(stepWorkItems, 0, stepWorkCount);
                stepWorkCount = 0;
            }
        }

        void StepParallelAt(int index)
        {
            ref readonly var item = ref stepWorkItems[index];
            if (item.Child != null)
            {
                item.Child.StepAsChild(item.ChildDt);
                if (item.SplitEffectIndex >= 0)
                {
                    float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
                    float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
                    bool any = false;
                    ExpandBounds(item.Child, ref minX, ref minY, ref minZ, ref maxX, ref maxY, ref maxZ, ref any);
                    if (any)
                    {
                        ref var br = ref stepBoundsResults[index];
                        br.BoundsMin = new Num.Vector3(minX, minY, minZ);
                        br.BoundsMax = new Num.Vector3(maxX, maxY, maxZ);
                        br.HasBounds = 1;
                    }
                }
                return;
            }
            var ef = item.Effect;
            if (ef.Mdx != null)
            {
                ef.Mdx.Step(currentStepDt * ef.TimeScale);
                if (!ef.Mdx.IsFinished) UpdateBounds(ef);
                return;
            }
            ef.System.Step(currentStepDt * ef.TimeScale);
            if (!ef.System.IsFinished) UpdateBounds(ef);
        }

        internal static void ClearBoundEffects()
        {
            if (instance == null) return;
            for (int i = 0; i < instance.effects.Count; i++)
                if (instance.effects[i].HasBoundClock) instance.effects[i].Destroyed = true;
        }

        internal static bool HasBoundModelEffect(IParticleModelObject modelObj)
        {
            if (modelObj == null || instance == null) return false;
            var list = instance.effects;
            for (int i = 0; i < list.Count; i++)
            {
                var ef = list[i];
                if (!ef.Destroyed && ef.System != null && UsesModelObject(ef.System, modelObj))
                    return true;
            }
            return false;
        }

        static bool UsesModelObject(ParticleSystem s, IParticleModelObject target)
        {
            if (s.Definition.UsesControlPointModel)
            {
                int maxCp = s.HighestControlPoint;
                for (int c = 0; c <= maxCp; c++)
                    if (ReferenceEquals(s.ControlPoint(c).ModelObject, target)) return true;
            }
            var children = s.Children;
            for (int i = 0; i < children.Count; i++)
                if (UsesModelObject(children[i], target)) return true;
            return false;
        }

        void SnapshotBoundModels(ParticleSystem s)
        {
            if (s.Disabled || !s.Definition.UsesControlPointModel) return;
            bool needBones = s.NeedsBonePoseNow();
            int maxCp = s.HighestControlPoint;
            for (int c = 0; c <= maxCp; c++)
            {
                var cp = s.ControlPoint(c);
                if (cp.Model is UnityParticleModel upm) _ = upm.Geometry;
                if (cp.ModelObject is SceneModelObject smo && smo.BeginFrame(snapshotFrame, needBones))
                    snapshottedModels.Add(smo);
            }
            for (int i = 0; i < s.Children.Count; i++) SnapshotBoundModels(s.Children[i]);
        }

        /// <summary>Model renderers draw through scene objects (VRF model scene nodes), placed once a frame.</summary>
        void DrawModels(Effect effect, Plane[] planes)
        {
            float alpha = 1f;
            bool within = true;
            if (planes != null)
            {
                var def = effect.System.Definition;
                if (!def.IsScreenSpaceEffect && !def.InfiniteBounds && effect.HasBounds)
                {
                    var minU = ToUnity(effect.BoundsMin);
                    var maxU = ToUnity(effect.BoundsMax);
                    var bounds = new Bounds((minU + maxU) * 0.5f, Vector3.Max(maxU - minU, Vector3.zero));
                    if (!GeometryUtility.TestPlanesAABB(planes, bounds)) return;
                }
                alpha = DrawAlpha(effect, modelContext.Camera, out within);
            }
            modelContext.EffectAlpha = alpha;
            modelDrawer.Draw(effect.System, modelContext, within);
        }

        void DrawLights(Effect effect, Plane[] planes)
        {
            float alpha = 1f;
            bool within = true;
            if (planes != null)
            {
                var def = effect.System.Definition;
                if (!def.IsScreenSpaceEffect && !def.InfiniteBounds && effect.HasBounds)
                {
                    var minU = ToUnity(effect.BoundsMin);
                    var maxU = ToUnity(effect.BoundsMax);
                    var bounds = new Bounds((minU + maxU) * 0.5f, Vector3.Max(maxU - minU, Vector3.zero));
                    if (!GeometryUtility.TestPlanesAABB(planes, bounds)) return;
                }
                alpha = DrawAlpha(effect, modelContext.Camera, out within);
            }
            if (!within) return;
            modelContext.EffectAlpha = alpha;
            lightPlayer.Collect(effect.System, modelContext);
        }

        static void Wants(ParticleSystem s, ref bool depth, ref bool color)
        {
            if (s.Disabled) return;
            var renderers = s.Definition.Renderers;
            for (int i = 0; i < renderers.Count; i++)
            {
                if (renderers[i] is SpriteCard card && (card.WantsSceneDepth || card.WantsSceneColor) && card.Draws(s))
                {
                    depth |= card.WantsSceneDepth;
                    color |= card.WantsSceneColor;
                }
                else if (renderers[i] is RenderProjected rp && rp.Draws(s))
                {
                    depth = true;
                }
            }
            var children = s.Children;
            for (int i = 0; i < children.Count; i++) Wants(children[i], ref depth, ref color);
        }

        /// <summary>Whole-tree particle bounds (positions grown by scaled radii and trail length) for distance fade and frustum culling.</summary>
        static void UpdateBounds(Effect effect)
        {
            if (effect.Hidden) { effect.HasBounds = false; return; }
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
            if (effect.System.Definition.IsScreenSpaceEffect) { effect.HasBounds = false; return; }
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
            ExpandSelfBounds(s, ref minX, ref minY, ref minZ, ref maxX, ref maxY, ref maxZ, ref any);
            var children = s.Children;
            for (int i = 0; i < children.Count; i++)
                ExpandBounds(children[i], ref minX, ref minY, ref minZ, ref maxX, ref maxY, ref maxZ, ref any);
        }

        static void ExpandSelfBounds(ParticleSystem s, ref float minX, ref float minY, ref float minZ, ref float maxX, ref float maxY, ref float maxZ, ref bool any)
        {
            var b = s.Particles;
            int count = b.Count;
            if (count <= 0) return;
            any = true;
            float rScale = 1f, maxTrail = 0f;
            bool hasTrail = false;
            var renderers = s.Definition.Renderers;
            for (int rIdx = 0; rIdx < renderers.Count; rIdx++)
            {
                if (renderers[rIdx] is FunctionRenderer fr)
                {
                    float rs = MathF.Abs(fr.RadiusScale.Eval(s));
                    if (rs > rScale) rScale = rs;
                    if (fr is RenderTrails tr)
                    {
                        hasTrail = true;
                        if (tr.MaxLength > maxTrail) maxTrail = tr.MaxLength;
                    }
                }
            }
            var pos = b.TryVectors(Field.Position); var cPos = b.ConstantVectors[(int)Field.Position];
            var radius = b.TryFloats(Field.Radius); float cRadius = b.ConstantFloats[(int)Field.Radius];
            float localMinX = float.MaxValue, localMinY = float.MaxValue, localMinZ = float.MaxValue;
            float localMaxX = float.MinValue, localMaxY = float.MinValue, localMaxZ = float.MinValue;
            if (radius == null && !hasTrail)
            {
                float r = MathF.Abs(cRadius) * rScale;
                if (pos != null)
                {
                    for (int i = 0; i < count; i++)
                    {
                        var p = pos[i];
                        if (p.X < localMinX) localMinX = p.X;
                        if (p.Y < localMinY) localMinY = p.Y;
                        if (p.Z < localMinZ) localMinZ = p.Z;
                        if (p.X > localMaxX) localMaxX = p.X;
                        if (p.Y > localMaxY) localMaxY = p.Y;
                        if (p.Z > localMaxZ) localMaxZ = p.Z;
                    }
                }
                else
                {
                    localMinX = localMaxX = cPos.X;
                    localMinY = localMaxY = cPos.Y;
                    localMinZ = localMaxZ = cPos.Z;
                }
                localMinX -= r; localMinY -= r; localMinZ -= r;
                localMaxX += r; localMaxY += r; localMaxZ += r;
            }
            else
            {
                var prev = hasTrail ? b.TryVectors(Field.PositionPrevious) : null;
                float maxRadius = 0f, maxDeltaSq = 0f;
                for (int i = 0; i < count; i++)
                {
                    var p = pos != null ? pos[i] : cPos;
                    float r = MathF.Abs(radius != null ? radius[i] : cRadius) * rScale;
                    if (r > maxRadius) maxRadius = r;
                    if (prev != null)
                    {
                        var pv = prev[i];
                        float dx = p.X - pv.X, dy = p.Y - pv.Y, dz = p.Z - pv.Z;
                        float dSq = dx * dx + dy * dy + dz * dz;
                        if (dSq > maxDeltaSq) maxDeltaSq = dSq;
                    }
                    float x0 = p.X - r, y0 = p.Y - r, z0 = p.Z - r;
                    float x1 = p.X + r, y1 = p.Y + r, z1 = p.Z + r;
                    if (x0 < localMinX) localMinX = x0; if (y0 < localMinY) localMinY = y0; if (z0 < localMinZ) localMinZ = z0;
                    if (x1 > localMaxX) localMaxX = x1; if (y1 > localMaxY) localMaxY = y1; if (z1 > localMaxZ) localMaxZ = z1;
                }
                if (hasTrail && maxTrail > 0f)
                {
                    float trailPad = MathF.Min(maxTrail, MathF.Max(MathF.Sqrt(maxDeltaSq) * 2f + maxRadius * 4f, 64f));
                    localMinX -= trailPad; localMinY -= trailPad; localMinZ -= trailPad;
                    localMaxX += trailPad; localMaxY += trailPad; localMaxZ += trailPad;
                }
            }
            if (localMinX < minX) minX = localMinX; if (localMinY < minY) minY = localMinY; if (localMinZ < minZ) minZ = localMinZ;
            if (localMaxX > maxX) maxX = localMaxX; if (localMaxY > maxY) maxY = localMaxY; if (localMaxZ > maxZ) maxZ = localMaxZ;
        }
    }
}
