using System.Collections.Generic;
using System.Diagnostics;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        enum PrecacheTaskKind : byte
        {
            SharedAssets = 0,
            VfxEffect = 1,
            LoadoutRuntimeAssets = 2,
            AudioFolderLoad = 3,
            PrefabGeometryAndMaterials = 4,
            AfterimagePoolSlot = 5,
            BrunoDetachedArm = 6,
            BillyFpRigStage = 7,
            BrunoGangMember = 8,
            LenSnowArenaStage = 9,
        }

        static bool IsHeavyPrecacheTask(PrecacheTaskKind kind) =>
            kind == PrecacheTaskKind.AudioFolderLoad
            || kind == PrecacheTaskKind.BrunoGangMember
            || kind == PrecacheTaskKind.LenSnowArenaStage
            || kind == PrecacheTaskKind.BrunoDetachedArm
            || kind == PrecacheTaskKind.BillyFpRigStage;

        struct PrecacheTask
        {
            public PrecacheTaskKind Kind;
            public string Key;
            public int Count;
            public GameObject Prefab;
        }

        const string SharedPrecacheKey = "__items";
        const int AudioClipsPerFrameLobby = 12;
        const int AudioClipsPerFrameCombat = 4;
        const int HeavyBurstPrecacheThreshold = 12;

        static readonly HashSet<string> prewarmedAudioFolders = new HashSet<string>(System.StringComparer.Ordinal);
        static readonly List<AudioClip> prewarmedAudioClips = new List<AudioClip>(256);
        static readonly Queue<AudioClip> pendingAudioDecode = new Queue<AudioClip>(256);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPrecacheStatics()
        {
            prewarmedAudioFolders.Clear();
            prewarmedAudioClips.Clear();
            pendingAudioDecode.Clear();
        }

        static int AfterimagePrewarmCountForLoadout(string loadout) => loadout switch
        {
            Loadouts.Hassan => 6,
            Loadouts.Ikki or Loadouts.Vespa or Loadouts.LiShuwen or Loadouts.Hei or Loadouts.Valencina or Loadouts.TohnoShiki or Loadouts.Okada => 4,
            Loadouts.LeiHeng => 3,
            Loadouts.MetalBat => 2,
            _ => 0,
        };

        static string AudioFolderForLoadout(string loadout) => loadout switch
        {
            Loadouts.Ikki => "Ikki",
            Loadouts.Zenitsu => "Zenitsu",
            Loadouts.Vespa => "Vespa",
            Loadouts.LiShuwen => "LiShuwen",
            Loadouts.LeiHeng => "LeiHeng",
            Loadouts.Valencina => "Valencina",
            Loadouts.MetalBat => "MetalBat",
            Loadouts.Hei => "Hei",
            Loadouts.Billy => "Billy",
            Loadouts.Ricardo => "Ricardo",
            Loadouts.Bruno or Loadouts.BrunoStand => "Bruno",
            Loadouts.Rohan or Loadouts.RohanStand => "Rohan",
            Loadouts.Kira or Loadouts.KiraStand or Loadouts.SheerHeartAttack => "Kira",
            Loadouts.Okada => "Okada",
            Loadouts.Hassan => "Hassan",
            Loadouts.TohnoShiki => "TohnoShiki",
            Loadouts.Kiritsugu or Loadouts.Rin or Loadouts.Ilyasviel or Loadouts.Len or Loadouts.Shiro or Loadouts.DarkSakura or Loadouts.HeraclesSummon => "Masters",
            _ => null,
        };

        static readonly double PrecacheTicksToMs = 1000.0 / Stopwatch.Frequency;
        static readonly (string Path, int Count)[] ZenitsuComboPrecacheEffects =
        {
            ("particles/main/heroes/zenitsu/zenitsu_g/zenitsu_lighting_strike.vpcf", 14),
            ("particles/main/heroes/zenitsu/zenitsu_f/zenitsu_strike.vpcf", 4),
            ("particles/main/heroes/zenitsu/zenitsu_f/impact_circle_version/zenitsu_strike_impact.vpcf", 4),
            ("particles/main/heroes/zenitsu/zenitsu_g/zen_blinkv2.vpcf", 4),
            ("particles/main/heroes/zenitsu/zenitsu_d/zenitsu_burst_futurework.vpcf", 4),
        };

        readonly Queue<PrecacheTask> precacheQueue = new Queue<PrecacheTask>(128);
        readonly HashSet<string> runtimeAssetsPrewarmed = new HashSet<string>(System.StringComparer.Ordinal);
        ClientPrediction activeMatchAudioClient;
        Material tohnoQteFloorWarmupMat;
        Material tohnoQteMoonWarmupMat;
        int pendingVfxTasks;
        bool vfxFlushPending;
        bool precacheHeavyBurstPending;

        /// <summary>
        /// Drives time-sliced CPU precaching and GPU shader/PSO warmup across Main Menu, Lobby, Draft,
        /// Buy Phase, and live combat so Round 1 never stalls on first spawn or first ability cast.
        /// </summary>
        void StepPrecache(Simulation world)
        {
            if (!VfxPlayer.IsReady || StartupIntroVideo.SuppressBackgroundWork)
                return;

            EnqueueSharedPrecache();

            if (net != null)
            {
                var slots = net.LobbySlots;
                if (slots != null)
                {
                    for (int i = 0; i < slots.Count; i++)
                    {
                        var slot = slots[i];
                        if (!string.IsNullOrEmpty(slot.HeroLoadout))
                            EnqueueLoadoutPrecache(slot.HeroLoadout);
                        if (!string.IsNullOrEmpty(slot.MasterLoadout))
                            EnqueueLoadoutPrecache(slot.MasterLoadout);
                    }
                }
            }
            if (world != null)
            {
                for (int i = 0; i < world.Units.Count; i++)
                {
                    string unitLoadout = world.Units[i].Loadout;
                    if (!string.IsNullOrEmpty(unitLoadout))
                        EnqueueLoadoutPrecache(unitLoadout);
                }
            }

            bool inBuyOrLobby = world == null
                || (net != null && net.CurrentLobbyPhase != LobbyPhase.InMatch)
                || (world.Rounds.Enabled && world.Rounds.InBuyPhase)
                || world.IsSimulationPaused;

            VfxPlayer.GpuWarmupBudgetPerFrame = inBuyOrLobby ? 6 : 2;

            if (precacheQueue.Count == 0 && pendingAudioDecode.Count == 0 && !vfxFlushPending)
                return;

            double budgetMs = world == null ? 3.5 : (inBuyOrLobby ? 4.5 : 1.2);
            long startStamp = Stopwatch.GetTimestamp();
            int executed = 0;
            int afterimagesWarmed = 0;
            int afterimageBudget = inBuyOrLobby ? 2 : 1;

            while (precacheQueue.Count > 0)
            {
                if (!inBuyOrLobby && executed > 0 && IsHeavyPrecacheTask(precacheQueue.Peek().Kind))
                    break;

                var task = precacheQueue.Dequeue();
                bool stopAfterTask = false;
                switch (task.Kind)
                {
                    case PrecacheTaskKind.SharedAssets:
                        EnsureSharedPrecacheAssets();
                        break;
                    case PrecacheTaskKind.VfxEffect:
                        if (pendingVfxTasks > 0) pendingVfxTasks--;
                        if (VfxPlayer.PrecacheOneIncremental(task.Key, task.Count))
                        {
                            vfxFlushPending = true;
                            if (task.Count >= HeavyBurstPrecacheThreshold) precacheHeavyBurstPending = true;
                        }
                        break;
                    case PrecacheTaskKind.LoadoutRuntimeAssets:
                        EnsureLoadoutRuntimeAssets(task.Key);
                        break;
                    case PrecacheTaskKind.AudioFolderLoad:
                        EnqueueAudioFolderClips(task.Key);
                        stopAfterTask = true;
                        break;
                    case PrecacheTaskKind.PrefabGeometryAndMaterials:
                        WarmPrefabGeometryAndMaterials(task.Prefab);
                        break;
                    case PrecacheTaskKind.AfterimagePoolSlot:
                        if (PrewarmAfterimageSlots(task.Prefab, task.Count, maxPerStep: 1) > 0)
                            afterimagesWarmed++;
                        break;
                    case PrecacheTaskKind.BrunoDetachedArm:
                        BrunoZipperArmVfx.PrewarmAssets(task.Prefab);
                        stopAfterTask = true;
                        break;
                    case PrecacheTaskKind.BillyFpRigStage:
                        PrewarmBillyFpRigStage(task.Count);
                        stopAfterTask = true;
                        break;
                    case PrecacheTaskKind.BrunoGangMember:
                        if (PrewarmBrunoGangMember(task.Count))
                            stopAfterTask = true;
                        break;
                    case PrecacheTaskKind.LenSnowArenaStage:
                        LenSnowArenaView.PrewarmAssetsStage(task.Count);
                        stopAfterTask = true;
                        break;
                }

                executed++;
                if (stopAfterTask)
                    break;
                if (afterimagesWarmed >= afterimageBudget && precacheQueue.Count > 0
                    && precacheQueue.Peek().Kind == PrecacheTaskKind.AfterimagePoolSlot)
                    break;
                double elapsedMs = (Stopwatch.GetTimestamp() - startStamp) * PrecacheTicksToMs;
                if (elapsedMs >= budgetMs)
                    break;
            }

            if (vfxFlushPending && (pendingVfxTasks == 0 || !inBuyOrLobby || precacheHeavyBurstPending))
            {
                VfxPlayer.FlushPrecacheBatch(precacheHeavyBurstPending);
                vfxFlushPending = false;
                precacheHeavyBurstPending = false;
            }

            int clipBudget = inBuyOrLobby ? AudioClipsPerFrameLobby : AudioClipsPerFrameCombat;
            int decoded = 0;
            while (pendingAudioDecode.Count > 0 && decoded < clipBudget)
            {
                var clip = pendingAudioDecode.Dequeue();
                if (clip != null && clip.loadType != AudioClipLoadType.Streaming
                    && clip.loadState == AudioDataLoadState.Unloaded)
                {
                    clip.LoadAudioData();
                    decoded++;
                }
                if (executed > 0 && (Stopwatch.GetTimestamp() - startStamp) * PrecacheTicksToMs >= budgetMs + 1.0)
                    break;
            }
        }

        void SyncMatchAudioLifecycle(ClientPrediction client)
        {
            bool inMatch = client != null && net != null && net.CurrentLobbyPhase == LobbyPhase.InMatch;
            if (!inMatch)
            {
                if (activeMatchAudioClient != null)
                {
                    activeMatchAudioClient = null;
                    ReleasePrewarmedAudio();
                }
                return;
            }
            if (activeMatchAudioClient != null && activeMatchAudioClient != client)
                ReleasePrewarmedAudio();
            activeMatchAudioClient = client;
        }

        void ReleasePrewarmedAudio()
        {
            for (int i = 0; i < prewarmedAudioClips.Count; i++)
            {
                var clip = prewarmedAudioClips[i];
                if (clip != null && clip.loadState == AudioDataLoadState.Loaded)
                    clip.UnloadAudioData();
            }
            prewarmedAudioClips.Clear();
            prewarmedAudioFolders.Clear();
            pendingAudioDecode.Clear();
            precachedLoadouts.Clear();
            precacheQueue.Clear();
            pendingVfxTasks = 0;
            vfxFlushPending = false;
            precacheHeavyBurstPending = false;
        }

        void DisposePrecacheWarmupMaterials()
        {
            ViewRuntimeUtils.DestroySafe(ref tohnoQteFloorWarmupMat);
            ViewRuntimeUtils.DestroySafe(ref tohnoQteMoonWarmupMat);
        }

        void EnsureTohnoPrecacheWarmupMaterials()
        {
            if (tohnoQteFloorWarmupMat == null)
            {
                var floorShader = Resources.Load<Shader>("QteMindscapeFloor")
                    ?? ViewRuntimeUtils.ResolveShader(null, "Fbt/QteMindscapeFloor");
                if (floorShader != null)
                    tohnoQteFloorWarmupMat = new Material(floorShader) { name = "TohnoQteFloorWarmupMat", hideFlags = HideFlags.HideAndDontSave };
            }
            if (tohnoQteMoonWarmupMat == null)
            {
                var moonShader = Resources.Load<Shader>("QteMindscapeMoon")
                    ?? ViewRuntimeUtils.ResolveShader(null, "Fbt/QteMindscapeMoon");
                if (moonShader != null)
                    tohnoQteMoonWarmupMat = new Material(moonShader) { name = "TohnoQteMoonWarmupMat", hideFlags = HideFlags.HideAndDontSave };
            }
        }

        void ResetPrecacheState()
        {
            precacheQueue.Clear();
            runtimeAssetsPrewarmed.Clear();
            precachedLoadouts.Clear();
            activeMatchAudioClient = null;
            pendingVfxTasks = 0;
            vfxFlushPending = false;
            precacheHeavyBurstPending = false;
            DisposePrecacheWarmupMaterials();
            DisposeHeiShadowPiecePool();
        }

        void EnqueueSharedPrecache()
        {
            if (!precachedLoadouts.Add(SharedPrecacheKey)) return;

            precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.SharedAssets });
            EnqueueVfxList(ItemVisual.Effects, 2);
            EnqueueVfxTask("war3mapimported/bloodex2.mdx", 2);
            EnqueueVfxTask(DuelIntroTheaterView.HorseModelEffect, 1);
            EnqueueVfxTask(DuelIntroTheaterView.HorseThumbsUpEmoteEffect, 1);
            EnqueueVfxTask(DuelIntroTheaterView.HorseThumbsDownEmoteEffect, 1);
            precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.AudioFolderLoad, Key = "Items" });
            precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.AudioFolderLoad, Key = "Vfx" });
            precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.AudioFolderLoad, Key = "KiritsuguShop" });
        }

        void EnqueueLoadoutPrecache(string loadout)
        {
            string key = loadout ?? "";
            if (!precachedLoadouts.Add(key)) return;

            EnqueueSharedPrecache();

            precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.LoadoutRuntimeAssets, Key = key });

            var prefab = ResolvePrecachePrefab(key);
            if (prefab != null)
            {
                precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.PrefabGeometryAndMaterials, Prefab = prefab });
                int afterimageSlots = AfterimagePrewarmCountForLoadout(key);
                for (int s = 1; s <= afterimageSlots; s++)
                {
                    precacheQueue.Enqueue(new PrecacheTask
                    {
                        Kind = PrecacheTaskKind.AfterimagePoolSlot,
                        Prefab = prefab,
                        Count = s,
                    });
                }
            }

            if (key == Loadouts.Bruno)
            {
                var standPrefab = ResolvePrecachePrefab(Loadouts.BrunoStand);
                if (standPrefab != null)
                {
                    precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.PrefabGeometryAndMaterials, Prefab = standPrefab });
                    precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.BrunoDetachedArm, Prefab = standPrefab });
                }
                for (int member = 0; member < BrunoGangMemberCount; member++)
                {
                    precacheQueue.Enqueue(new PrecacheTask
                    {
                        Kind = PrecacheTaskKind.BrunoGangMember,
                        Count = member,
                    });
                }
            }
            else if (key == Loadouts.BrunoStand && prefab != null)
            {
                precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.BrunoDetachedArm, Prefab = prefab });
            }
            else if (key == Loadouts.Rohan)
            {
                var standPrefab = ResolvePrecachePrefab(Loadouts.RohanStand);
                if (standPrefab != null)
                    precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.PrefabGeometryAndMaterials, Prefab = standPrefab });
            }
            else if (key == Loadouts.Kira)
            {
                var kosakuPrefab = ResolveKiraKosakuModel();
                if (kosakuPrefab != null && kosakuPrefab != prefab)
                    precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.PrefabGeometryAndMaterials, Prefab = kosakuPrefab });
                var standPrefab = ResolvePrecachePrefab(Loadouts.KiraStand);
                if (standPrefab != null)
                    precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.PrefabGeometryAndMaterials, Prefab = standPrefab });
                var shaPrefab = ResolvePrecachePrefab(Loadouts.SheerHeartAttack);
                if (shaPrefab != null && shaPrefab != standPrefab)
                    precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.PrefabGeometryAndMaterials, Prefab = shaPrefab });
            }
            else if (key == Loadouts.TohnoShiki)
            {
                var qiyePrefab = ResolveTohnoShikiModel(1);
                if (qiyePrefab != null && qiyePrefab != prefab)
                    precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.PrefabGeometryAndMaterials, Prefab = qiyePrefab });
                var sajuPrefab = ResolveTohnoShikiModel(2);
                if (sajuPrefab != null && sajuPrefab != prefab && sajuPrefab != qiyePrefab)
                    precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.PrefabGeometryAndMaterials, Prefab = sajuPrefab });
            }
            else if (key == Loadouts.Hassan)
            {
                int hassanSlots = AfterimagePrewarmCountForLoadout(key);
                var s02Prefab = ResolveHassanModel(1);
                if (s02Prefab != null && s02Prefab != prefab)
                {
                    precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.PrefabGeometryAndMaterials, Prefab = s02Prefab });
                    for (int s = 1; s <= hassanSlots; s++)
                        precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.AfterimagePoolSlot, Prefab = s02Prefab, Count = s });
                }
                var s03Prefab = ResolveHassanModel(2);
                if (s03Prefab != null && s03Prefab != prefab && s03Prefab != s02Prefab)
                {
                    precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.PrefabGeometryAndMaterials, Prefab = s03Prefab });
                    for (int s = 1; s <= hassanSlots; s++)
                        precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.AfterimagePoolSlot, Prefab = s03Prefab, Count = s });
                }
            }
            else if (key == Loadouts.Billy)
            {
                for (int stage = 0; stage < BillyFpPrewarmStageCount; stage++)
                {
                    precacheQueue.Enqueue(new PrecacheTask
                    {
                        Kind = PrecacheTaskKind.BillyFpRigStage,
                        Count = stage,
                    });
                }
            }
            else if (key == Loadouts.Ilyasviel && berserkerCarModel != null)
            {
                precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.PrefabGeometryAndMaterials, Prefab = berserkerCarModel });
            }
            else if (key == Loadouts.Len)
            {
                if (lenCatModel != null)
                    precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.PrefabGeometryAndMaterials, Prefab = lenCatModel });
                for (int stage = 0; stage < LenSnowArenaView.PrewarmStageCount; stage++)
                {
                    precacheQueue.Enqueue(new PrecacheTask
                    {
                        Kind = PrecacheTaskKind.LenSnowArenaStage,
                        Count = stage,
                    });
                }
            }

            var visual = HeroVisual.For(key);
            if (visual != null && visual.Effects != null)
                EnqueueVfxList(visual.Effects, 2);

            if (key == Loadouts.Zenitsu)
            {
                for (int i = 0; i < ZenitsuComboPrecacheEffects.Length; i++)
                {
                    var item = ZenitsuComboPrecacheEffects[i];
                    EnqueueVfxTask(item.Path, item.Count);
                    if (item.Count >= HeavyBurstPrecacheThreshold) precacheHeavyBurstPending = true;
                }
            }

            string audioFolder = AudioFolderForLoadout(key);
            if (audioFolder != null)
                precacheQueue.Enqueue(new PrecacheTask { Kind = PrecacheTaskKind.AudioFolderLoad, Key = audioFolder });
        }

        void EnqueueVfxTask(string path, int count)
        {
            if (string.IsNullOrEmpty(path)) return;
            pendingVfxTasks++;
            precacheQueue.Enqueue(new PrecacheTask
            {
                Kind = PrecacheTaskKind.VfxEffect,
                Key = path,
                Count = count,
            });
        }

        void EnqueueVfxList(string[] effects, int count)
        {
            if (effects == null) return;
            for (int i = 0; i < effects.Length; i++)
                EnqueueVfxTask(effects[i], count);
        }

        GameObject ResolvePrecachePrefab(string loadout)
        {
            if (string.IsNullOrEmpty(loadout)) return null;
            return loadout switch
            {
                Loadouts.Ikki => unitModel,
                Loadouts.Zenitsu or Loadouts.Vespa or Loadouts.LiShuwen or Loadouts.LeiHeng
                    or Loadouts.MetalBat or Loadouts.Hei or Loadouts.Billy or Loadouts.Ricardo
                    or Loadouts.Bruno or Loadouts.BrunoStand or Loadouts.Rohan or Loadouts.RohanStand
                    or Loadouts.Kira or Loadouts.KiraStand or Loadouts.SheerHeartAttack
                    or Loadouts.Okada
                    or Loadouts.RyougiShiki
                    or Loadouts.Hassan
                    or Loadouts.TohnoShiki => ResolveHeroPrefab(loadout),
                Loadouts.Valencina => valencinaModel,
                Loadouts.Kiritsugu => kiritsuguModel,
                Loadouts.Rin => rinModel,
                Loadouts.Ilyasviel => ilyasvielModel,
                Loadouts.HeraclesSummon => berserkerCarModel,
                Loadouts.Len => lenModel,
                Loadouts.Shiro => shiroModel,
                Loadouts.DarkSakura => darkSakuraModel,
                Loadouts.AngraGrail => angraGrailModel,
                _ => null,
            };
        }

        void EnsureSharedPrecacheAssets()
        {
            if (!runtimeAssetsPrewarmed.Add(SharedPrecacheKey)) return;

            EnsureSharedGroundDecalAssets();
            EnsureTeterivBeerAssets();
            VfxPlayer.EnqueueMaterialWarmup(beerBubbleMat);
            VfxPlayer.EnqueueMaterialWarmup(beerPlusMat);
            VfxPlayer.EnqueueMaterialWarmup(beerFoamMat);

            MeshBisector.PrewarmAssets();
            VfxPlayer.EnqueueMaterialWarmup(GetSelectionRingMaterial());
            VfxPlayer.EnqueueMaterialWarmup(GetContactShadowMaterial());
            _ = Resources.Load<Shader>("VoidMirrorGlass");

            // Preload shared VfxModelTable ("vfx/models") and Squash prefab so first ward/mine/squash spawn never hits disk.
            _ = FindTableModel("models/props_gameplay/default_ward.vmdl");
            WarmPrefabGeometryAndMaterials(ResolveSquashPrefab());
        }

        void EnsureLoadoutRuntimeAssets(string loadout)
        {
            string key = loadout ?? "";
            if (!runtimeAssetsPrewarmed.Add(key)) return;

            EnsureSharedPrecacheAssets();

            if (key == Loadouts.Ikki || key == Loadouts.Vespa || key == Loadouts.LeiHeng
                || key == Loadouts.LiShuwen || key == Loadouts.MetalBat || key == Loadouts.Billy)
                VfxPlayer.PrecacheWc3Texture("textures/ribbonblur1");

            switch (key)
            {
                case Loadouts.Zenitsu:
                    PrewarmZenitsuComboAudioAndVoices();
                    break;

                case Loadouts.Vespa:
                    EnsureShinAssets();
                    EnsureRendSpaceAssets();
                    EnsureMangAssets();
                    EnqueueMaterials(
                        shinBodyMat, shinGroundMat, shinStreamMat, shinOuterWispMat, shinInnerWispMat, shinSparkMat,
                        rendGoldMat, rendHotMat, rendVoidMat,
                        mangCoreMat, mangHaloMat, mangBloomMat, mangMoteMat);
                    break;

                case Loadouts.LiShuwen:
                    EnsureSharedLiShuwenGlassesAssets(ResolvePrecachePrefab(Loadouts.LiShuwen));
                    EnsureLiShuwenGComboFxAssets();
                    EnqueueMaterials(
                        liGGoldCoreMat, liGGoldHaloMat, liGCrimsonCoreMat, liGCrimsonHaloMat,
                        liGBlastCoreMat, liGBlastRimMat, liGBackWakeMat);
                    break;

                case Loadouts.LeiHeng:
                    PrewarmLeiHengAudio();
                    EnsureSharedLeiHengVfxAssets();
                    EnsureLeiHengFxMaterials();
                    EnsureLeiHengPreyMaterials();
                    EnsureLeiHengSwordTrailAssets();
                    EnsureLeiHengThrusterAssets();
                    EnqueueMaterials(
                        lhSlashAddMat, lhSlashDarkMat, lhFireAddMat, lhSmokeAlphaMat,
                        lhCraterDarkMat, lhCraterGlowMat, lhRingAddMat, lhRingAlphaMat, lhSpriteAddMat, lhSpriteAlphaMat,
                        lhCigarSmokePsMat, lhBladeFlamePsMat, lhOverdriveTrailMat,
                        lhPreySmokePsMat, lhPreyGlowBackMat, lhPreyGlowAddMat, lhPreyTeethMat, lhPreyTeethGlintMat,
                        lhSwordTrailBackMat, lhSwordTrailAddMat,
                        lhThrusterBackMat, lhThrusterAddMat, lhThrusterSparkPsMat);
                    break;

                case Loadouts.MetalBat:
                    PrewarmMetalBatAudio();
                    EnsureMetalBatDemonAuraAssets();
                    EnqueueMaterials(
                        mbDemonBodyMat, mbDemonBatMat, mbDemonGroundMat,
                        mbDemonDarkFlameMat, mbDemonScarletFlameMat, mbDemonSparkMat,
                        mbDemonTendrilMat, mbDemonEyeMat);
                    break;

                case Loadouts.Hei:
                    EnsureHeiShadowAssets();
                    EnsureHeiShadowRangeRingTextures();
                    EnsureHeiShadowHostMarkAssets();
                    EnsureHeiComboElectricAssets();
                    EnqueueMaterials(
                        heiShadowBodyMat, heiShadowGroundMat, heiShadowSlashMat, heiShadowWispMat,
                        heiShadowHostMarkMat, heiShadowHostHaloMat,
                        heiElectricBoltMat, heiElectricCoronaMat, heiElectricSparkMat);
                    break;

                case Loadouts.Billy:
                    _ = Resources.Load<Shader>("NoirAim");
                    EnsureBillyBulletAssets();
                    EnsureBillyBulletTrailAssets();
                    EnsureBilly3pSlashMaterial();
                    EnqueueMaterials(
                        billyBulletMat, billySmokeMat, billyTracerMat,
                        billyRingAlphaMat, billyRingAddMat, billySparkMat, billy3pSlashMat);
                    break;

                case Loadouts.Ricardo:
                    PrewarmRicardoAudio();
                    break;

                case Loadouts.Bruno:
                case Loadouts.BrunoStand:
                    BrunoZipperVfx.EnsureSharedAssets();
                    BrunoBodyZipperVfx.PrewarmAssets();
                    BrunoZipperArmVfx.PrewarmAssets();
                    BrunoKatakanaVfx.PrewarmAssets();
                    GetBrunoBarrierMesh();
                    VfxPlayer.EnqueueMaterialWarmup(GetBrunoBarrierMaterial());
                    break;

                case Loadouts.Rohan:
                case Loadouts.RohanStand:
                    _ = Resources.Load<Shader>("MangaDraw");
                    _ = Resources.Load<Texture2D>("Vfx/RohanJojoSymbols");
                    _ = Resources.Load<Texture2D>("Hud/rohan_daga_kotowaru_cutin");
                    _ = Resources.Load<Material>("Vfx/RohanPage2Ref");
                    _ = Resources.Load<Material>("Vfx/RohanAuraRef");
                    _ = Resources.Load<Material>("Vfx/RohanTrailRef");
                    _ = Resources.Load<Material>("Vfx/RohanParticleRef");
                    EnqueueMaterials(
                        RohanSharedVfxAssets.GetMangaPageMaterial(),
                        RohanSharedVfxAssets.GetSketchAuraMaterial(),
                        RohanSharedVfxAssets.GetJojoSymbolMaterial(),
                        Resources.Load<Material>("Vfx/RohanMangaPageRef"),
                        Resources.Load<Material>("Vfx/RohanSketchAuraRef"),
                        Resources.Load<Material>("Vfx/RohanInkWallRef"),
                        Resources.Load<Material>("Vfx/RohanEraserPathRef"));
                    break;

                case Loadouts.TohnoShiki:
                    HoverOutlineRenderFeature.PrewarmMysticEyesLut();
                    _ = Resources.Load<Shader>("MysticEyes");
                    _ = Resources.Load<Shader>("MansionHeartbeatEcho");
                    _ = Resources.Load<Shader>("MansionCinemaFire");
                    _ = Resources.Load<Shader>("TrueTohnoTVfx");
                    _ = Resources.Load<Shader>("TohnoVoidNextbot");
                    _ = Resources.Load<Shader>("HeroMotionSmear");
                    _ = Resources.Load<Shader>("BuildingDeathRiftCap");
                    _ = Resources.Load<Shader>("BuildingDeathRiftFx");
                    PureNanayaAwakeningView.PrewarmMasks();
                    EnsureTohnoPrecacheWarmupMaterials();
                    EnqueueMaterials(tohnoQteFloorWarmupMat, tohnoQteMoonWarmupMat);
                    break;

                case Loadouts.Len:
                    LenSnowTransitionFx.PrewarmAssets();
                    break;

                case Loadouts.Valencina:
                    _ = Resources.Load<BladePathSet>("Vfx/Valencina/blade_paths");
                    SkillFxLayer.PrewarmMaterials("Valencina/valencina_sprites");
                    SkillFxLayer.Texture("Valencina/Fx_T_Shape_Slash_05_hw_Blur");
                    SkillFxLayer.Texture("Valencina/fx_t_noise_08");
                    SkillFxLayer.Texture("Valencina/fx_t_noise_21_hw");
                    SkillFxLayer.Texture("Valencina/FX_T_Noise_Sheephorn_Pattern1");
                    SkillFxLayer.Texture("Valencina/FX_T_Noise_Sheephorn_Pattern2_NonOutter");
                    SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_16");
                    SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_01_hw");
                    SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Slash_09_hw");
                    SkillFxLayer.Texture("LeiHeng/fx_t_noise_15_hw");
                    SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_LineFlash_01");
                    SkillFxLayer.Texture("LeiHeng/Fx_T_Shape_Ground_Wind_01");
                    LoadClip("Valencina/valencina_theme", defaultIkkiFolder: false);
                    break;

                case Loadouts.Shiro:
                    EnsureShiroWeaponAssets();
                    EnqueueMaterials(shiroPipeMat, shiroSwordMat, shiroHomingSwordMat, shiroTraceFxMat, shiroDarkFxMat);
                    break;

                case Loadouts.DarkSakura:
                    WarmPrefabGeometryAndMaterials(blackShadowModel);
                    WarmPrefabGeometryAndMaterials(shadowGiantModel);
                    WarmPrefabGeometryAndMaterials(angraGrailModel);
                    LoadClip("Masters/sakura_f_voice", defaultIkkiFolder: false);
                    LoadClip("Masters/sakura_f_summon", defaultIkkiFolder: false);
                    LoadClip("Masters/sakura_f_slam", defaultIkkiFolder: false);
                    LoadClip("Masters/sakura_r_capture", defaultIkkiFolder: false);
                    LoadClip("Masters/sakura_r_voice", defaultIkkiFolder: false);
                    LoadClip("Masters/sakura_r_summon", defaultIkkiFolder: false);
                    LoadClip("Masters/sakura_r_death", defaultIkkiFolder: false);
                    LoadClip("Masters/sakura_devour_pull", defaultIkkiFolder: false);
                    LoadClip("Masters/sakura_devour_gulp", defaultIkkiFolder: false);
                    LoadClip("Masters/sakura_stage_shadow", defaultIkkiFolder: false);
                    LoadClip("Masters/sakura_stage3_awaken", defaultIkkiFolder: false);
                    LoadClip("Masters/sakura_stage4_voice", defaultIkkiFolder: false);
                    LoadClip("Masters/sakura_stage5_voice", defaultIkkiFolder: false);
                    LoadClip("Events/AngraMainyu/angra_orb_sfx", defaultIkkiFolder: false);
                    LoadClip("Events/AngraMainyu/angra_orb_hit", defaultIkkiFolder: false);
                    LoadClip("Events/AngraMainyu/angra_roar_sfx", defaultIkkiFolder: false);
                    LoadClip("Events/AngraMainyu/angra_blast_sfx", defaultIkkiFolder: false);
                    LoadClip("Events/AngraMainyu/sakura_agony_1", defaultIkkiFolder: false);
                    LoadClip("Events/AngraMainyu/sakura_agony_2", defaultIkkiFolder: false);
                    LoadClip("Events/AngraMainyu/sakura_agony_break", defaultIkkiFolder: false);
                    LoadClip("Events/AngraMainyu/angra_abyss_drone", defaultIkkiFolder: false);
                    VfxPlayer.Precache("war3mapimported/hero_shadowfiend_n4s_x_boom.mdx", 2);
                    VfxPlayer.Precache("war3mapimported/hero_shadowfiend_n4s_r_missile_1.mdx", 4);
                    AngraIntroTheaterView.PrewarmAssets();
                    AngraFuyukiDevourView.Prewarm();
                    break;

                case Loadouts.Kira:
                case Loadouts.KiraStand:
                case Loadouts.SheerHeartAttack:
                    KiraWorldVfx.PrewarmAssets();
                    KiraBtdCinematicView.PrewarmAssets();
                    break;

                case Loadouts.Okada:
                    OkadaVfxEngine.PrewarmAssets();
                    break;

                case Loadouts.RyougiShiki:
                    RyougiShikiVfxEngine.PrewarmAssets();
                    RyougiBoundaryArenaView.PrewarmShaders();
                    break;

                case Loadouts.Hassan:
                    HassanWorldVfx.PrewarmAssets();
                    HassanTransplantFx.PrewarmAssets();
                    var hassanS01 = ResolveHassanModel(0);
                    HassanDirkFx.PrewarmAssets(hassanS01);
                    HassanCloakFx.PrewarmAssets(hassanS01);
                    HassanZabaniyaFx.PrewarmAssets(hassanS01);
                    FuyukiWinterTheme.PrewarmArenaMaterialSwapCache(MapWorld.Current);
                    break;
            }
        }

        static void EnqueueMaterials(params Material[] mats)
        {
            for (int i = 0; i < mats.Length; i++)
                VfxPlayer.EnqueueMaterialWarmup(mats[i]);
        }

        void WarmPrefabGeometryAndMaterials(GameObject prefab)
        {
            if (prefab == null) return;
            _ = VfxLibrary.ModelOf(prefab).Geometry;
            var renderers = prefab.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (mats == null) continue;
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null) continue;
                    VfxPlayer.EnqueueMaterialWarmup(mat);
                    VfxPlayer.EnqueueMaterialWarmup(GetOrCreateHeroTranslucentMaterial(mat));
                }
            }
        }

        void EnqueueAudioFolderClips(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !prewarmedAudioFolders.Add(folder)) return;
            var clips = Resources.LoadAll<AudioClip>("Audio/" + folder);
            if (clips == null) return;
            for (int i = 0; i < clips.Length; i++)
            {
                var clip = clips[i];
                if (clip == null || clip.loadType == AudioClipLoadType.Streaming) continue;
                prewarmedAudioClips.Add(clip);
                if (clip.loadState == AudioDataLoadState.Unloaded)
                    pendingAudioDecode.Enqueue(clip);
            }
        }
    }
}
