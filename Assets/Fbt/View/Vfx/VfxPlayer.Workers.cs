using System;
using System.Threading;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class VfxPlayer
    {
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
    }
}
