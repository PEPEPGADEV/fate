using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const int MaxHeiComboPropArcs = 24;
        const float HeiComboPropArcScanRadius = 2250f;
        const float HeiComboPropBoltDuration = 0.34f;
        static readonly Color HeiComboCyanTint = new Color(0.24f, 0.88f, 1.00f, 1.00f);

        static readonly int IdHeiElecGrid = Shader.PropertyToID("_Grid");
        static readonly int IdHeiElecParams = Shader.PropertyToID("_Params");
        static readonly int IdHeiElecOuterColor = Shader.PropertyToID("_OuterColor");
        static readonly int IdHeiElecCoreColor = Shader.PropertyToID("_CoreColor");
        static readonly int IdHeiElecIntensity = Shader.PropertyToID("_Intensity");

        static readonly Color HeiElecArcOuter = new Color(0.10f, 0.78f, 2.75f, 1f);
        static readonly Color HeiElecArcCore = new Color(2.55f, 3.55f, 4.30f, 1f);
        static readonly Color HeiElecCoronaOuter = new Color(0.10f, 0.72f, 2.55f, 1f);
        static readonly Color HeiElecCoronaCore = new Color(2.35f, 3.40f, 4.15f, 1f);
        static readonly Color HeiElecBoltOuter = new Color(0.12f, 0.85f, 3.00f, 1f);
        static readonly Color HeiElecBoltCore = new Color(2.80f, 3.75f, 4.50f, 1f);

        static Mesh heiElectricQuadMesh;
        static Material heiElectricBoltMat;
        static Material heiElectricCoronaMat;
        static Material heiElectricSparkMat;
        static Texture2D heiComboGroundGlowTex;
        static Texture2D heiComboHazardRingTex;

        sealed class ElectricQuadSlot
        {
            public Transform Transform;
            public MeshRenderer Renderer;
            public MaterialPropertyBlock Block;
        }

        sealed class PooledPropBolt
        {
            public GameObject Root;
            public ElectricQuadSlot MainRibbon;
            public ElectricQuadSlot ForkRibbon;
            public ElectricQuadSlot ContactSpark;
            public Vector3 PropWorld;
            public Vector3 FallbackVictimWorld;
            public int VictimId;
            public float Elapsed;
            public float Duration;
            public int Seed;
            public bool Active;
        }

        sealed class HeiAmbientPropElectricRig
        {
            public GameObject Root;
            public ElectricQuadSlot[] Ribbons;
            public ElectricQuadSlot[] Coronas;
            public ElectricQuadSlot SnapSpark;
            public Renderer[] RimRendererCache;
        }

        struct ConductivePropCandidate
        {
            public int PropId;
            public MapPropKind Kind;
            public System.Numerics.Vector2 SimPos;
            public float Radius;
            public float YawRad;
            public float ExtraHeightMeters;
            public float DistSq;
            public float ShockRange;
            public bool EnemyHighlight;
        }

        readonly List<PooledPropBolt> heiComboPropBolts = new List<PooledPropBolt>(8);
        readonly List<HeiAmbientPropElectricRig> heiComboAmbientProps = new List<HeiAmbientPropElectricRig>(MaxHeiComboPropArcs);
        readonly ConductivePropCandidate[] heiComboPropCandidates = new ConductivePropCandidate[MaxHeiComboPropArcs];
        bool heiComboAmbientAnyActive;
        int heiComboPropArcFrame = -1;
        int heiComboBoltSeed;
        float heiComboAmbientTime;

        static void DisposeSharedHeiComboAssets()
        {
            DestroyRuntimeObj(ref heiElectricQuadMesh);
            DestroyRuntimeObj(ref heiElectricBoltMat);
            DestroyRuntimeObj(ref heiElectricCoronaMat);
            DestroyRuntimeObj(ref heiElectricSparkMat);
            DestroyRuntimeObj(ref heiComboGroundGlowTex);
            DestroyRuntimeObj(ref heiComboHazardRingTex);
        }

        static bool EnsureHeiComboElectricAssets()
        {
            if (heiElectricQuadMesh == null)
            {
                heiElectricQuadMesh = new Mesh
                {
                    name = "HeiElectricQuad",
                    hideFlags = HideFlags.DontSave,
                    vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) },
                    uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) },
                    triangles = new[] { 0, 2, 1, 0, 3, 2 },
                };
                heiElectricQuadMesh.RecalculateBounds();
            }

            if (heiComboGroundGlowTex == null) heiComboGroundGlowTex = BuildHeiComboGroundGlowTexture(128);
            if (heiComboHazardRingTex == null) heiComboHazardRingTex = BuildHeiComboHazardRingTexture(256);

            if (heiElectricBoltMat != null && heiElectricCoronaMat != null && heiElectricSparkMat != null)
                return true;

            var shader = Resources.Load<Shader>("HeiElectricArc") ?? Shader.Find("Fbt/HeiElectricArc");
            if (shader == null) return false;

            if (heiElectricBoltMat == null)
                heiElectricBoltMat = CreateHeiElectricMaterial(shader, "HeiElectricBoltMat", "wc3/zap2x4", null,
                    new Vector4(2f, 4f, 0f, 0f), new Vector4(0f, 1f, 0.05f, 1.35f), HeiElecArcOuter, HeiElecArcCore, 3052);
            if (heiElectricCoronaMat == null)
                heiElectricCoronaMat = CreateHeiElectricMaterial(shader, "HeiElectricCoronaMat", "wc3/aztextures/az_lightning4x4", "wc3/lightning4x4",
                    new Vector4(4f, 4f, 0f, 0f), new Vector4(0f, 0f, 0.08f, 1.20f), HeiElecCoronaOuter, HeiElecCoronaCore, 3053);
            if (heiElectricSparkMat == null)
                heiElectricSparkMat = CreateHeiElectricMaterial(shader, "HeiElectricSparkMat", "wc3/elecsparks_bw_2x2", null,
                    new Vector4(2f, 2f, 0f, 0f), new Vector4(1f, 0f, 0.08f, 1.25f), HeiElecArcOuter, HeiElecArcCore, 3054);
            return true;
        }

        static Material CreateHeiElectricMaterial(Shader shader, string matName, string texPath, string fallbackTexPath,
            Vector4 grid, Vector4 paramVec, Color outerCol, Color coreCol, int queue)
        {
            var mat = new Material(shader) { name = matName, hideFlags = HideFlags.DontSave, renderQueue = queue };
            var tex = Resources.Load<Texture2D>(texPath) ?? (fallbackTexPath != null ? Resources.Load<Texture2D>(fallbackTexPath) : null);
            if (tex != null) mat.SetTexture("_MainTex", tex);
            mat.SetVector(IdHeiElecGrid, grid);
            mat.SetVector(IdHeiElecParams, paramVec);
            mat.SetColor(IdHeiElecOuterColor, outerCol);
            mat.SetColor(IdHeiElecCoreColor, coreCol);
            return mat;
        }

        static ElectricQuadSlot CreateElectricQuadSlot(Transform parent, string name, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = heiElectricQuadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            mr.enabled = false;
            return new ElectricQuadSlot { Transform = go.transform, Renderer = mr, Block = new MaterialPropertyBlock() };
        }

        void ClearHeiComboFx()
        {
            for (int i = 0; i < heiComboPropBolts.Count; i++)
                if (heiComboPropBolts[i].Root != null) Destroy(heiComboPropBolts[i].Root);
            heiComboPropBolts.Clear();

            for (int i = 0; i < heiComboAmbientProps.Count; i++)
                if (heiComboAmbientProps[i].Root != null) Destroy(heiComboAmbientProps[i].Root);
            heiComboAmbientProps.Clear();

            heiComboAmbientAnyActive = false;
            heiComboPropArcFrame = -1;
            heiComboAmbientTime = 0f;
            heiElectrifiedIndividualIds.Clear();
        }

        const string HeiComboMusicClip = "Hei/hei_combo_ost";
        const float HeiComboMusicMinDist = 14f;
        const float HeiComboMusicMaxDist = 52f;
        const float HeiComboMusicVolumeScale = 0.85f;

        static void StopHeiComboMusic(Entry e, HeiLoadoutView hv)
        {
            if (e?.ComboMusic != null)
            {
                e.ComboMusic.Stop();
                e.ComboMusic.loop = false;
            }
            if (hv != null)
            {
                hv.ComboMusicPlaying = false;
                hv.ComboMusicAudible = false;
                hv.ComboMusicFade = 0f;
            }
        }

        void UpdateHeiComboMusic(
            Entry e, HeiLoadoutView hv, Simulation drawnWorld, Unit unit, bool hidden, bool ownHeroUnit, Unit viewer)
        {
            if (hv == null || e == null) return;
            bool previewPodium = net != null && net.CanPreview && net.PreviewPodium;
            bool leftMatch = net != null && net.CurrentLobbyPhase != Fbt.Net.LobbyPhase.InMatch;
            bool matchEnded = drawnWorld != null && drawnWorld.Rounds.Enabled && drawnWorld.Rounds.MatchEnded;
            if (!GameSettings.Current.MusicEnabled || previewPodium || leftMatch || matchEnded || unit == null)
            {
                if (hv.ComboMusicPlaying || hv.ComboMusicFade > 0f || (e.ComboMusic != null && e.ComboMusic.isPlaying))
                    StopHeiComboMusic(e, hv);
                return;
            }

            bool comboActive = unit.IsAlive && HeiCombo.Of(unit)?.IsActiveFor(unit) == true;
            if (comboActive)
            {
                if (e.ComboMusic == null && e.Transform != null)
                    e.ComboMusic = AddAudioSource(e.Transform.gameObject, spatial: true, minDist: HeiComboMusicMinDist, maxDist: HeiComboMusicMaxDist);
                if (e.ComboMusic == null) return;
                if (e.ComboMusic.spatialBlend < 0.95f || e.ComboMusic.maxDistance != HeiComboMusicMaxDist)
                    ConfigureAudioSource(e.ComboMusic, spatial: true, minDist: HeiComboMusicMinDist, maxDist: HeiComboMusicMaxDist);

                if (!hv.ComboMusicPlaying)
                {
                    var ostClip = LoadClip(HeiComboMusicClip, defaultIkkiFolder: false);
                    if (ostClip != null)
                    {
                        e.ComboMusic.Stop();
                        e.ComboMusic.clip = ostClip;
                        e.ComboMusic.loop = true;
                        e.ComboMusic.time = 0f;
                        e.ComboMusic.volume = 0f;
                        e.ComboMusic.Play();
                        if (wasWorldPaused) e.ComboMusic.Pause();
                        hv.ComboMusicPlaying = true;
                    }
                }
                if (!hv.ComboMusicPlaying) return;

                bool sameTeam = viewer == null || unit.Team == viewer.Team;
                bool fakeDeadToViewer = !sameTeam && unit.AppearsDeadToEnemies;
                bool visible = !hidden && !e.MeshHidden && !fakeDeadToViewer && unit.IsAlive;
                if (!wasWorldPaused)
                {
                    float targetFade = visible ? 1f : 0f;
                    float rate = visible ? 5.5f : 6.0f;
                    hv.ComboMusicFade = Mathf.MoveTowards(hv.ComboMusicFade, targetFade, rate * frameDt);
                }

                e.ComboMusic.volume = GameSettings.Current.MusicVolume * HeiComboMusicVolumeScale * hv.ComboMusicFade;
                float camDist = Camera.main != null && e.Transform != null
                    ? Vector3.Distance(Camera.main.transform.position, e.Transform.position)
                    : 0f;
                hv.ComboMusicAudible = hv.ComboMusicFade > 0.20f && (ownHeroUnit || camDist < HeiComboMusicMaxDist - 4f);
                return;
            }

            hv.ComboMusicAudible = false;
            if (!hv.ComboMusicPlaying && hv.ComboMusicFade <= 0f) return;
            if (e.ComboMusic == null || (!wasWorldPaused && !e.ComboMusic.isPlaying))
            {
                StopHeiComboMusic(e, hv);
                return;
            }
            if (wasWorldPaused) return;
            hv.ComboMusicFade = Mathf.Max(0f, hv.ComboMusicFade - 2.2f * frameDt);
            if (hv.ComboMusicFade <= 0.005f)
                StopHeiComboMusic(e, hv);
            else
                e.ComboMusic.volume = GameSettings.Current.MusicVolume * HeiComboMusicVolumeScale * hv.ComboMusicFade;
        }

        void HandleHeiComboCue(HeiLoadoutView hv, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (ev.SecondaryId == HeiCombo.CueBlackoutStart)
            {
                bool spotVisible = !hidden || own || IsPointVisible(ev.Position);
                if (spotVisible)
                {
                    Vector3 ground = e?.Transform != null && !hidden ? e.Transform.position : WorldScale.ToWorld(ev.Position);
                    Vector3 chest = ground + Vector3.up * 1.05f;
                    Quaternion randYaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

                    var discharge = SpawnTimed(AbilityVisual.HeiQDischargeRingFx, unit, -1, null, 0.52f,
                        ground + Vector3.up * 0.10f, randYaw, destroyImmediate: true);
                    if (discharge != null) { discharge.SetUniformScale(0.88f); discharge.BindClock(unit.Id, 1.20f); discharge.Mdx?.Step(0.04f); }

                    var slamRing = SpawnTimed(AbilityVisual.HeiWSlamRingFx, unit, -1, null, 0.55f,
                        ground + Vector3.up * 0.16f, randYaw, destroyImmediate: true);
                    if (slamRing != null) { slamRing.SetUniformScale(0.72f); slamRing.SetTint(HeiComboCyanTint); slamRing.BindClock(unit.Id, 1.25f); }

                    var burst = SpawnTimed(AbilityVisual.HeiTBlueBurstFx, unit, -1, null, 0.48f,
                        chest, randYaw, destroyImmediate: true);
                    if (burst != null) { burst.SetUniformScale(0.76f); burst.BindClock(unit.Id, 1.25f); }
                }

                Vector3 listenerPos = Camera.main != null ? Camera.main.transform.position
                    : (Own != null ? Own.position : WorldScale.ToWorld(ev.Position));
                PlayPositionalSound("Vespa/vespa_f_thunder_tail", listenerPos, 1f, -1, 0.72f, minDist: 40f, maxDist: 200f);
                PlayPositionalSound("MetalBat/Sfx/mb_sfx_subbass", listenerPos, 1f, -1, 0.62f, minDist: 40f, maxDist: 200f);
                FollowCamera.Shake(own ? 3.2f : 2.2f, 0.18f);
                return;
            }

            if (ev.SecondaryId >= HeiCombo.CuePropShockBase)
            {
                int victimId = ev.SecondaryId - HeiCombo.CuePropShockBase;
                Entry victimEntry = FindUnitEntryById(victimId);
                bool victimVisible = victimEntry != null && victimEntry.Transform != null
                    && victimEntry.Transform.gameObject.activeSelf && !victimEntry.HiddenByFog && !victimEntry.MeshHidden;
                if (!IsPointVisible(ev.Position) && !victimVisible) return;

                var world = boundClient?.World;
                Vector3 victimGround = victimEntry?.Transform != null ? victimEntry.Transform.position : WorldScale.ToWorld(ev.Position);
                Vector3 victimWorld = victimEntry?.Transform != null
                    ? victimGround + Vector3.up * 1.05f : WorldScale.ToWorld(ev.Position) + Vector3.up * 1.15f;
                Vector3 propWorld = ResolveConductivePropBoltOrigin(world, ev.Position, victimWorld);

                int clockId = victimEntry != null ? victimId : unit.Id;
                SpawnHeiComboPropBolt(propWorld, victimId, victimWorld);

                Quaternion randYaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                var jolt = SpawnTimed(AbilityVisual.HeiQShockJoltFx, unit, -1, null, 0.40f, victimWorld, randYaw, destroyImmediate: true);
                if (jolt != null) { jolt.SetUniformScale(1.18f); jolt.SetHueShift(0.38f); jolt.BindClock(clockId, 1.30f); }

                var dischargeRing = SpawnTimed(AbilityVisual.HeiQDischargeRingFx, unit, -1, null, 0.36f,
                    victimGround + Vector3.up * 0.10f, randYaw, destroyImmediate: true);
                if (dischargeRing != null) { dischargeRing.SetUniformScale(0.56f); dischargeRing.BindClock(clockId, 1.45f); dischargeRing.Mdx?.Step(0.04f); }

                const float propBurstScale = 0.56f;
                var propBurst = SpawnTimed(AbilityVisual.HeiQHitBurstFx, unit, -1, null, 0.30f,
                    propWorld - Vector3.up * (HeiQHitBurstNativeY * propBurstScale), randYaw, destroyImmediate: true);
                if (propBurst != null) { propBurst.SetUniformScale(propBurstScale); propBurst.BindClock(clockId, 1.55f); propBurst.Mdx?.Step(0.06f); }

                bool selfSurge = victimId == ev.UnitId;
                if (selfSurge)
                    PlayHeiPosSfxVariant(hv, unit, victimWorld, HeiSfxChannel.SelfSurge, PickHeiElectricClip, 0.36f);
                else
                    PlayHeiPosSfxVariant(hv, unit, victimWorld, HeiSfxChannel.ElectricShock, PickHeiElectricClip, 0.50f);

                if (boundClient != null && victimId == boundClient.OwnUnitId)
                    FollowCamera.Shake(selfSurge ? 0.65f : 2.2f, selfSurge ? 0.06f : 0.12f);
            }
        }

        Entry FindUnitEntryById(int unitId)
        {
            if (unitId < 0) return null;
            for (int i = 0; i < entries.Count; i++)
            {
                var cand = entries[i];
                if (cand?.CurrentUnit != null && cand.CurrentUnit.Id == unitId)
                    return cand;
            }
            return null;
        }

        Vector3 ResolveConductivePropBoltOrigin(Simulation world, System.Numerics.Vector2 simPos, Vector3 towardWorld)
        {
            Vector3 fallback = WorldScale.ToWorld(simPos) + Vector3.up * 1.15f;
            if (world == null) return fallback;

            int bestId = -1;
            MapPropKind bestKind = MapPropKind.StreetLamp;
            float bestExtraH = 0f;
            float bestDistSq = 280f * 280f;

            var dynProps = world.DynamicProps;
            for (int i = 0; i < dynProps.Count; i++)
            {
                var dp = dynProps[i];
                if (!MapPropDef.IsConductiveKind(dp.Kind)) continue;
                float d2 = System.Numerics.Vector2.DistanceSquared(simPos, dp.Position);
                if (d2 < bestDistSq)
                {
                    bestDistSq = d2;
                    bestId = dp.Id;
                    bestKind = dp.Kind;
                    bestExtraH = dp.CurrentHeight * WorldScale.MetersPerUnit;
                }
            }

            if (world.Nav != null)
            {
                var staticProps = world.Nav.Props;
                for (int i = 0; i < staticProps.Length; i++)
                {
                    var def = staticProps[i];
                    if (!MapPropDef.IsConductiveKind(def.Kind)) continue;
                    float d2 = System.Numerics.Vector2.DistanceSquared(simPos, def.Position);
                    if (d2 < bestDistSq)
                    {
                        bestDistSq = d2;
                        bestId = def.Id;
                        bestKind = def.Kind;
                        bestExtraH = 0f;
                    }
                }
            }

            if (bestId >= 0 && mapPropViews.TryGetPropVisual(bestId, out _, out var bounds, out _, out _))
            {
                Vector3 surface = bounds.ClosestPoint(towardWorld);
                surface.y = Mathf.Clamp(surface.y, bounds.min.y + 0.35f, bounds.max.y - 0.10f);
                return surface;
            }

            float h = bestKind switch
            {
                MapPropKind.StreetLamp => 2.40f,
                MapPropKind.VendingMachine => 1.35f,
                MapPropKind.Car => 1.15f,
                MapPropKind.Manhole => 0.18f,
                _ => 0.85f,
            };
            return WorldScale.ToWorld(simPos) + Vector3.up * (h + bestExtraH);
        }

        static float ResolveActivePropShockRange(Simulation world)
        {
            if (world != null)
            {
                var units = world.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    var hc = HeiCombo.Of(units[i]);
                    if (hc != null && hc.Active) return hc.PropShockRange;
                }
            }
            return 155f;
        }

        void SpawnHeiComboPropBolt(Vector3 propWorld, int victimId, Vector3 fallbackVictimWorld)
        {
            if (!EnsureHeiComboElectricAssets()) return;

            PooledPropBolt bolt = null;
            for (int i = 0; i < heiComboPropBolts.Count; i++)
            {
                if (!heiComboPropBolts[i].Active && heiComboPropBolts[i].Root != null)
                {
                    bolt = heiComboPropBolts[i];
                    break;
                }
            }
            if (bolt == null)
            {
                var root = new GameObject($"HeiComboPropBolt_{heiComboPropBolts.Count}");
                root.transform.SetParent(transform, false);
                bolt = new PooledPropBolt
                {
                    Root = root,
                    MainRibbon = CreateElectricQuadSlot(root.transform, "MainBolt", heiElectricBoltMat),
                    ForkRibbon = CreateElectricQuadSlot(root.transform, "ForkBolt", heiElectricBoltMat),
                    ContactSpark = CreateElectricQuadSlot(root.transform, "ContactSpark", heiElectricSparkMat),
                };
                heiComboPropBolts.Add(bolt);
            }

            bolt.PropWorld = propWorld;
            bolt.VictimId = victimId;
            bolt.FallbackVictimWorld = fallbackVictimWorld;
            bolt.Elapsed = 0f;
            bolt.Duration = HeiComboPropBoltDuration;
            bolt.Seed = ++heiComboBoltSeed * 37;
            bolt.Active = true;
            if (!bolt.Root.activeSelf) bolt.Root.SetActive(true);
            WriteHeiComboPropBolt(bolt, fallbackVictimWorld, 0f, Camera.main);
        }

        static void WriteHeiComboPropBolt(PooledPropBolt bolt, Vector3 targetWorld, float u, Camera cam)
        {
            Vector3 camPos = cam != null ? cam.transform.position : targetWorld + new Vector3(0f, 12f, -10f);
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.Euler(50f, 0f, 0f);
            Vector3 from = bolt.PropWorld;
            Vector3 seg = targetWorld - from;
            float dist = seg.magnitude;
            if (dist < 0.08f)
            {
                bolt.MainRibbon.Renderer.enabled = false;
                bolt.ForkRibbon.Renderer.enabled = false;
                bolt.ContactSpark.Renderer.enabled = false;
                return;
            }

            float env = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.08f)) * Mathf.Pow(1f - u, 1.35f);
            int step = Mathf.FloorToInt(u * 10.5f);
            float flicker = 0.80f + 0.20f * Mathf.Abs(Mathf.Sin((step + bolt.Seed) * 17.3f));
            float mainIntensity = 2.45f * env * flicker;

            int fMain = (bolt.Seed + step * 3) & 7;
            bool flipMain = ((bolt.Seed + step) & 1) != 0;
            PlaceElectricRibbon(bolt.MainRibbon, from, targetWorld, Mathf.Lerp(1.22f, 0.68f, u), camPos, pullTowardCam: 0.16f, lengthPad: 1.24f);
            ApplyElectricBlock(bolt.MainRibbon, 2f, 4f, fMain, flipMain, mainIntensity, HeiElecBoltOuter, HeiElecBoltCore);

            Vector3 dir = seg / dist;
            Vector3 side = Vector3.Cross(dir, Vector3.up);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            else side.Normalize();
            float forkSign = (bolt.Seed & 1) == 0 ? 1f : -1f;
            Vector3 forkStart = Vector3.Lerp(from, targetWorld, 0.18f);
            Vector3 forkEnd = targetWorld + side * (forkSign * 0.48f) + Vector3.up * 0.22f;
            int fFork = (bolt.Seed * 5 + step * 5 + 3) & 7;
            PlaceElectricRibbon(bolt.ForkRibbon, forkStart, forkEnd, Mathf.Lerp(0.84f, 0.42f, u), camPos, pullTowardCam: 0.18f, lengthPad: 1.22f);
            ApplyElectricBlock(bolt.ForkRibbon, 2f, 4f, fFork, !flipMain, mainIntensity * 0.78f, HeiElecBoltOuter, HeiElecBoltCore);

            float sparkFade = Mathf.Clamp01(1f - u * 1.85f);
            if (sparkFade > 0.02f)
            {
                int fSpark = (bolt.Seed + step) & 3;
                float spin = ((bolt.Seed * 53 + step * 97) % 360);
                PlaceElectricCard(bolt.ContactSpark, from, Mathf.Lerp(0.85f, 1.35f, u), camPos, camRot, spin, pullTowardCam: 0.18f);
                ApplyElectricBlock(bolt.ContactSpark, 2f, 2f, fSpark, false, 1.95f * sparkFade, HeiElecBoltOuter, HeiElecBoltCore);
            }
            else
            {
                bolt.ContactSpark.Renderer.enabled = false;
            }
        }

        void StepHeiComboFx(bool worldPaused)
        {
            float dt = worldPaused ? 0f : frameDt * ViewClock.GlobalTimeScale;
            heiComboAmbientTime += dt;
            var cam = Camera.main;

            for (int i = 0; i < heiComboPropBolts.Count; i++)
            {
                var b = heiComboPropBolts[i];
                if (!b.Active) continue;
                b.Elapsed += dt;
                if (b.Elapsed >= b.Duration || b.Root == null)
                {
                    b.Active = false;
                    if (b.Root != null && b.Root.activeSelf) b.Root.SetActive(false);
                    continue;
                }
                var vEntry = FindUnitEntryById(b.VictimId);
                Vector3 targetW = vEntry != null && vEntry.Transform != null && vEntry.Transform.gameObject.activeSelf && !vEntry.HiddenByFog
                    ? vEntry.Transform.position + Vector3.up * 1.05f
                    : b.FallbackVictimWorld;
                b.FallbackVictimWorld = targetW;
                WriteHeiComboPropBolt(b, targetW, Mathf.Clamp01(b.Elapsed / b.Duration), cam);
            }

            var world = boundClient?.World;
            var viewer = boundClient != null && world != null ? world.GetUnit(boundClient.OwnUnitId) : null;
            UpdateHeiComboPropArcs(world, viewer, cam);
        }

        void DisableAllHeiComboPropArcs()
        {
            if (!heiComboAmbientAnyActive) return;
            heiComboAmbientAnyActive = false;
            for (int i = 0; i < heiComboAmbientProps.Count; i++)
            {
                var rig = heiComboAmbientProps[i];
                if (rig?.Root != null && rig.Root.activeSelf)
                    rig.Root.SetActive(false);
            }
        }

        HeiAmbientPropElectricRig GetOrCreateHeiAmbientPropRig(int index)
        {
            while (heiComboAmbientProps.Count <= index)
            {
                var root = new GameObject($"HeiComboPropElec_{heiComboAmbientProps.Count}");
                root.transform.SetParent(transform, false);
                var rig = new HeiAmbientPropElectricRig
                {
                    Root = root,
                    Ribbons = new[]
                    {
                        CreateElectricQuadSlot(root.transform, "ArcRibbon_0", heiElectricBoltMat),
                        CreateElectricQuadSlot(root.transform, "ArcRibbon_1", heiElectricBoltMat),
                        CreateElectricQuadSlot(root.transform, "ArcRibbon_2", heiElectricBoltMat),
                        CreateElectricQuadSlot(root.transform, "ArcRibbon_3", heiElectricBoltMat),
                    },
                    Coronas = new[]
                    {
                        CreateElectricQuadSlot(root.transform, "Corona_0", heiElectricCoronaMat),
                        CreateElectricQuadSlot(root.transform, "Corona_1", heiElectricCoronaMat),
                        CreateElectricQuadSlot(root.transform, "Corona_2", heiElectricCoronaMat),
                    },
                    SnapSpark = CreateElectricQuadSlot(root.transform, "SnapSpark", heiElectricSparkMat),
                    RimRendererCache = new Renderer[1],
                };
                root.SetActive(false);
                heiComboAmbientProps.Add(rig);
            }
            return heiComboAmbientProps[index];
        }

        void UpdateHeiAmbientPropRig(HeiAmbientPropElectricRig rig, in ConductivePropCandidate prop,
            Unit viewer, Vector3 camPos, Quaternion camRot)
        {
            Vector3 groundW = WorldScale.ToWorld(prop.SimPos);
            Vector3 baseW = groundW + Vector3.up * prop.ExtraHeightMeters;
            bool hasRenderer = mapPropViews.TryGetPropVisual(prop.PropId, out var propRenderer, out var bounds, out var baseAnchor, out var topAnchor);
            if (!hasRenderer)
            {
                bounds = FallbackPropBounds(prop.Kind, baseW, prop.Radius * WorldScale.MetersPerUnit);
                baseAnchor = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                topAnchor = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            }

            float smoothVis = FogOfWarView.IsActive ? FogOfWarView.SampleSmoothVisibility(prop.SimPos) : 1f;
            float t = heiComboAmbientTime;
            int idSeed = prop.PropId * 53 + 17;

            // Compute camera-facing horizontal tangent frame so arcs hug visible metal faces instead of clipping inside.
            Vector3 toCamXZ = camPos - bounds.center;
            toCamXZ.y = 0f;
            if (toCamXZ.sqrMagnitude < 1e-4f) toCamXZ = Vector3.back;
            else toCamXZ.Normalize();
            Vector3 camRightXZ = Vector3.Cross(Vector3.up, toCamXZ).normalized;

            float sparkActivity = 0f;

            // 1. Staccato surface-crawling textured lightning ribbons (zap2x4) anchored to real 3D mesh geometry.
            for (int r = 0; r < rig.Ribbons.Length; r++)
            {
                float period = r == 0 ? 0.48f : r == 1 ? 0.61f : r == 2 ? 0.74f : 0.87f;
                float duty = r == 0 ? 0.78f : r == 1 ? 0.72f : r == 2 ? 0.66f : 0.58f;
                float phase = ((idSeed * 0.173f) + r * 0.27f) % 1f;
                if (!EvalElectricBurst(t, period, phase, duty, frameCount: 8, seed: idSeed + r * 29,
                    out float burstInt, out int frameIdx, out int cycleIdx, out bool flipX))
                {
                    rig.Ribbons[r].Renderer.enabled = false;
                    continue;
                }

                ResolvePropRibbonSegment(prop.Kind, baseAnchor, topAnchor, bounds, toCamXZ, camRightXZ, r, cycleIdx + idSeed,
                    out Vector3 segA, out Vector3 segB, out float ribbonW);
                PlaceElectricRibbon(rig.Ribbons[r], segA, segB, ribbonW, camPos, pullTowardCam: 0.15f, lengthPad: 1.22f);
                ApplyElectricBlock(rig.Ribbons[r], 2f, 4f, frameIdx, flipX, burstInt * 1.65f, HeiElecArcOuter, HeiElecArcCore);
                if (burstInt > sparkActivity) sparkActivity = burstInt;
            }

            // 2. Intermittent branching anime static corona cards (az_lightning4x4) crackling at key metal nodes.
            for (int c = 0; c < rig.Coronas.Length; c++)
            {
                float period = c == 0 ? 0.55f : c == 1 ? 0.69f : 0.83f;
                float duty = c == 0 ? 0.74f : c == 1 ? 0.66f : 0.56f;
                float phase = ((idSeed * 0.291f) + 0.14f + c * 0.34f) % 1f;
                if (!EvalElectricBurst(t, period, phase, duty, frameCount: 16, seed: idSeed + 101 + c * 41,
                    out float burstInt, out int frameIdx, out int cycleIdx, out bool flipX))
                {
                    rig.Coronas[c].Renderer.enabled = false;
                    continue;
                }

                ResolvePropCoronaAnchor(prop.Kind, baseAnchor, topAnchor, bounds, toCamXZ, camRightXZ, c, cycleIdx + idSeed,
                    out Vector3 anchorPos, out float cardSize);
                float spinDeg = ((cycleIdx * 97 + idSeed * 13 + c * 71) % 360);
                PlaceElectricCard(rig.Coronas[c], anchorPos, cardSize, camPos, camRot, spinDeg, pullTowardCam: 0.18f);
                ApplyElectricBlock(rig.Coronas[c], 4f, 4f, frameIdx, flipX, burstInt * 1.40f, HeiElecCoronaOuter, HeiElecCoronaCore);
                if (burstInt * 0.85f > sparkActivity) sparkActivity = burstInt * 0.85f;
            }

            // 3. Occasional pinpoint starburst snap (elecsparks_bw_2x2) giving sharp high-voltage discharge pops.
            {
                float phase = (idSeed * 0.413f + 0.11f) % 1f;
                if (EvalElectricBurst(t, period: 0.92f, phase, duty: 0.32f, frameCount: 4, seed: idSeed + 211,
                    out float burstInt, out int frameIdx, out int cycleIdx, out bool flipX))
                {
                    ResolvePropCoronaAnchor(prop.Kind, baseAnchor, topAnchor, bounds, toCamXZ, camRightXZ, cycleIdx % 3, cycleIdx * 7 + idSeed,
                        out Vector3 snapPos, out float baseSize);
                    float spinDeg = ((cycleIdx * 131 + idSeed * 19) % 360);
                    PlaceElectricCard(rig.SnapSpark, snapPos, baseSize * 0.76f, camPos, camRot, spinDeg, pullTowardCam: 0.20f);
                    ApplyElectricBlock(rig.SnapSpark, 2f, 2f, frameIdx, flipX, burstInt * 1.60f, HeiElecArcOuter, HeiElecArcCore);
                    sparkActivity = Mathf.Max(sparkActivity, burstInt);
                }
                else
                {
                    rig.SnapSpark.Renderer.enabled = false;
                }
            }

            // 4. Crisp razor-thin electric-cyan metallic Fresnel rim on the prop's 3D mesh (near-zero fill keeps metal dark).
            if (hasRenderer && propRenderer != null && smoothVis > 0.10f)
            {
                rig.RimRendererCache[0] = propRenderer;
                float rimPulse = 0.70f + 0.30f * Mathf.Sin(t * 8.0f + prop.PropId * 1.37f);
                float glint = Mathf.Clamp01(0.40f * rimPulse + 0.60f * sparkActivity);
                statusDrawList.Add(new HoverOutlineRenderFeature.StatusDrawEntry
                {
                    Renderers = rig.RimRendererCache,
                    Fill = new Color(0.05f, 0.36f, 0.92f, (0.008f + 0.014f * glint) * smoothVis),
                    Rim = new Color(0.28f, 0.92f, 1.00f, (0.46f + 0.42f * glint) * smoothVis),
                    RimPower = 3.55f,
                });
            }

            // 5. Depth-projected asphalt cyan underglow + sleek thin dashed shock-radius perimeter (auto-masked by FoW!).
            if (prop.ShockRange > 1f)
            {
                float surfaceY = hasRenderer ? baseAnchor.y : groundW.y;
                Vector3 decalCenter = prop.Kind == MapPropKind.StreetLamp
                    ? new Vector3(baseAnchor.x, surfaceY, baseAnchor.z)
                    : new Vector3(bounds.center.x, surfaceY, bounds.center.z);
                if (heiComboGroundGlowTex != null)
                {
                    float footDiameter = Mathf.Clamp(Mathf.Max(bounds.size.x, bounds.size.z) * 1.55f, 1.65f, 4.20f);
                    float glowAlpha = (0.28f + 0.16f * sparkActivity) * Mathf.Clamp01(smoothVis * 1.25f);
                    if (glowAlpha > 0.02f)
                    {
                        groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                        {
                            Center = decalCenter,
                            Diameter = footDiameter,
                            Height = 2.60f,
                            YawDeg = 0f,
                            Texture = heiComboGroundGlowTex,
                            Tint = new Color(0.18f, 0.78f, 1.28f, glowAlpha),
                            Additive = true,
                        });
                    }
                }

                if (heiComboHazardRingTex != null)
                {
                    float reachSim = prop.Radius + prop.ShockRange;
                    float proximity = 0f;
                    if (viewer != null)
                    {
                        float d = System.Numerics.Vector2.Distance(viewer.Position, prop.SimPos);
                        proximity = 1f - Mathf.Clamp01((d - reachSim) / 280f);
                    }
                    float baseRingAlpha = prop.EnemyHighlight
                        ? Mathf.Lerp(0.36f, 0.72f, proximity * proximity)
                        : Mathf.Lerp(0.24f, 0.42f, proximity);
                    float ringAlpha = baseRingAlpha * (0.86f + 0.14f * sparkActivity);
                    if (ringAlpha > 0.02f)
                    {
                        float yawDeg = ((prop.PropId * 23f) + t * 9f) % 360f;
                        groundDecalDrawList.Add(new HoverOutlineRenderFeature.GroundDecalEntry
                        {
                            Center = new Vector3(groundW.x, surfaceY, groundW.z),
                            Diameter = SimRadiusToDecalDiameter(reachSim),
                            Height = 3.00f,
                            YawDeg = yawDeg,
                            Texture = heiComboHazardRingTex,
                            Tint = new Color(0.24f, 0.90f, 1.38f, ringAlpha),
                            Additive = true,
                        });
                    }
                }
            }
        }

        static Bounds FallbackPropBounds(MapPropKind kind, Vector3 baseW, float radiusM) => kind switch
        {
            MapPropKind.StreetLamp => new Bounds(baseW + Vector3.up * 2.10f, new Vector3(0.85f, 4.20f, 0.85f)),
            MapPropKind.Car => new Bounds(baseW + Vector3.up * 0.85f, new Vector3(Mathf.Max(1.8f, radiusM * 1.9f), 1.70f, Mathf.Max(2.6f, radiusM * 2.4f))),
            MapPropKind.VendingMachine => new Bounds(baseW + Vector3.up * 1.00f, new Vector3(1.15f, 2.00f, 1.05f)),
            MapPropKind.Manhole => new Bounds(baseW + Vector3.up * 0.06f, new Vector3(1.10f, 0.12f, 1.10f)),
            _ => new Bounds(baseW + Vector3.up * 0.55f, new Vector3(0.85f, 1.10f, 0.85f)),
        };

        static float HashSigned(int seed)
        {
            float s = Mathf.Sin(seed * 12.9898f + 78.233f) * 43758.5453f;
            return (s - Mathf.Floor(s)) * 2f - 1f;
        }

        static void ResolvePropRibbonSegment(MapPropKind kind, Vector3 baseAnchor, Vector3 topAnchor, in Bounds b,
            Vector3 toCamXZ, Vector3 camRightXZ, int slotIndex, int seed, out Vector3 a, out Vector3 bPt, out float width)
        {
            float j0 = HashSigned(seed * 13 + 3);
            float j1 = HashSigned(seed * 19 + 7);
            float j2 = HashSigned(seed * 29 + 11);
            Vector3 ext = b.extents;
            float horizR = Mathf.Max(0.28f, Mathf.Min(ext.x, ext.z));

            switch (kind)
            {
                case MapPropKind.StreetLamp:
                {
                    // baseAnchor is the exact steel pole base from mesh vertices; topAnchor is the exact overhanging lamp head.
                    Vector3 poleTop = new Vector3(baseAnchor.x, b.max.y - 0.14f, baseAnchor.z);
                    Vector3 headPos = new Vector3(topAnchor.x, Mathf.Clamp(topAnchor.y, b.max.y - 0.65f, b.max.y), topAnchor.z);
                    Vector3 armDelta = headPos - poleTop;
                    if (new Vector2(armDelta.x, armDelta.z).sqrMagnitude < 0.09f)
                        headPos = poleTop + camRightXZ * (0.55f * (j0 >= 0f ? 1f : -1f));

                    if (slotIndex == 0)
                    {
                        // Full-height arc dancing right up the physical steel pole shaft.
                        a = Vector3.Lerp(baseAnchor + Vector3.up * 0.35f, poleTop, 0.08f + 0.18f * Mathf.Abs(j0)) + toCamXZ * 0.12f + camRightXZ * (j1 * 0.09f);
                        bPt = Vector3.Lerp(baseAnchor + Vector3.up * 0.35f, poleTop, 0.86f + 0.12f * j2) + toCamXZ * 0.12f - camRightXZ * (j1 * 0.08f);
                        width = 0.64f;
                    }
                    else if (slotIndex == 1)
                    {
                        // Crackling right along the overhanging lamp arm from pole top to fixture head.
                        a = poleTop + Vector3.up * (-0.28f + j0 * 0.16f) + toCamXZ * 0.12f;
                        bPt = headPos + Vector3.up * (j1 * 0.14f) + toCamXZ * 0.12f;
                        width = 0.62f;
                    }
                    else if (slotIndex == 2)
                    {
                        // Upper pole to overhanging lamp arm elbow.
                        a = Vector3.Lerp(baseAnchor, poleTop, 0.56f + 0.16f * j0) + toCamXZ * 0.14f + camRightXZ * (j1 * 0.10f);
                        bPt = Vector3.Lerp(poleTop, headPos, 0.72f + 0.22f * j2) + toCamXZ * 0.14f;
                        width = 0.54f;
                    }
                    else
                    {
                        // Lower shaft crackling toward sidewalk base.
                        a = baseAnchor + Vector3.up * (0.14f + Mathf.Abs(j0) * 0.20f) + camRightXZ * (j1 * 0.18f) + toCamXZ * 0.14f;
                        bPt = Vector3.Lerp(baseAnchor, poleTop, 0.48f + 0.15f * j2) - camRightXZ * (j1 * 0.14f) + toCamXZ * 0.14f;
                        width = 0.50f;
                    }
                    break;
                }

                case MapPropKind.Car:
                {
                    Vector3 c = b.center;
                    float longHalf = Mathf.Max(ext.x, ext.z) * 0.88f;
                    Vector3 longAxis = ext.x >= ext.z ? Vector3.right : Vector3.forward;
                    Vector3 shortAxis = ext.x >= ext.z ? Vector3.forward : Vector3.right;
                    float shortHalf = Mathf.Min(ext.x, ext.z) * 0.92f;
                    float sideSign = Vector3.Dot(shortAxis, toCamXZ) >= 0f ? 1f : -1f;

                    if (slotIndex == 0)
                    {
                        // Crackling diagonally across roof and hood top.
                        a = c + longAxis * (longHalf * (0.62f + 0.30f * j0)) + shortAxis * (shortHalf * 0.55f * j1) + Vector3.up * (ext.y + 0.08f);
                        bPt = c - longAxis * (longHalf * (0.62f + 0.30f * j2)) - shortAxis * (shortHalf * 0.55f * j1) + Vector3.up * (ext.y + 0.06f);
                        width = 0.78f;
                    }
                    else if (slotIndex == 1)
                    {
                        // Skimming the camera-facing side panel/fender.
                        Vector3 flank = shortAxis * (sideSign * (shortHalf + 0.12f));
                        a = c + flank + longAxis * (longHalf * (0.50f + 0.35f * j0)) + Vector3.up * (ext.y * (0.20f + 0.55f * j1));
                        bPt = c + flank - longAxis * (longHalf * (0.50f + 0.35f * j2)) + Vector3.up * (ext.y * (-0.25f + 0.45f * j0));
                        width = 0.70f;
                    }
                    else if (slotIndex == 2)
                    {
                        // Opposite upper rail / fender edge.
                        Vector3 farFlank = shortAxis * (-sideSign * (shortHalf + 0.06f));
                        a = c + farFlank + longAxis * (longHalf * (0.45f + 0.32f * j2)) + Vector3.up * (ext.y * (0.40f + 0.45f * j0));
                        bPt = c + farFlank - longAxis * (longHalf * (0.45f + 0.32f * j1)) + Vector3.up * (ext.y * (0.10f + 0.45f * j2));
                        width = 0.64f;
                    }
                    else
                    {
                        // Jumping across front hood / rear bumper corner.
                        float endSign = j0 >= 0f ? 1f : -1f;
                        a = c + longAxis * (endSign * longHalf * 0.92f) + shortAxis * (shortHalf * 0.82f) + Vector3.up * (ext.y * (0.30f + 0.45f * j1));
                        bPt = c + longAxis * (endSign * longHalf * 0.80f) - shortAxis * (shortHalf * 0.82f) + Vector3.up * (ext.y * (-0.20f + 0.40f * j2));
                        width = 0.64f;
                    }
                    break;
                }

                case MapPropKind.VendingMachine:
                {
                    Vector3 face = b.center + toCamXZ * (horizR + 0.12f);
                    float wSpan = Mathf.Max(0.45f, Mathf.Max(ext.x, ext.z) * 0.88f);
                    if (slotIndex == 0)
                    {
                        a = face + camRightXZ * (-wSpan * 0.88f) + Vector3.up * (ext.y * (0.48f + 0.35f * j0));
                        bPt = face + camRightXZ * (wSpan * 0.88f) + Vector3.up * (ext.y * (-0.48f + 0.35f * j1));
                        width = 0.60f;
                    }
                    else if (slotIndex == 1)
                    {
                        a = b.center + Vector3.up * (ext.y + 0.08f) + camRightXZ * (-wSpan * 0.82f) + toCamXZ * (j0 * 0.25f);
                        bPt = b.center + Vector3.up * (ext.y + 0.08f) + camRightXZ * (wSpan * 0.82f) - toCamXZ * (j1 * 0.25f);
                        width = 0.56f;
                    }
                    else
                    {
                        float side = (slotIndex & 1) == 0 ? 1f : -1f;
                        a = face + camRightXZ * (side * wSpan * 0.78f) + Vector3.up * (ext.y * 0.78f);
                        bPt = face + camRightXZ * (side * wSpan * 0.55f) - Vector3.up * (ext.y * 0.72f);
                        width = 0.52f;
                    }
                    break;
                }

                case MapPropKind.Manhole:
                {
                    float r = Mathf.Clamp(Mathf.Max(ext.x, ext.z), 0.45f, 0.78f);
                    float ang = seed * 0.91f + slotIndex * 1.1f;
                    Vector3 d0 = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Vector3 d1 = new Vector3(-d0.z, 0f, d0.x);
                    Vector3 top = new Vector3(b.center.x, baseAnchor.y + 0.10f, b.center.z);
                    a = top + d0 * (r * 0.92f) + d1 * (j0 * r * 0.35f);
                    bPt = top - d0 * (r * 0.92f) + d1 * (j1 * r * 0.35f) + Vector3.up * (0.14f + Mathf.Abs(j2) * 0.16f);
                    width = 0.46f;
                    break;
                }

                default:
                {
                    Vector3 face = b.center + toCamXZ * (horizR + 0.10f);
                    float hSpan = Mathf.Max(0.32f, ext.y * 0.90f);
                    float wSpan = Mathf.Max(0.32f, horizR * 0.98f);
                    if ((slotIndex & 1) == 0)
                    {
                        a = face + camRightXZ * (-wSpan) + Vector3.up * (hSpan * (0.35f + 0.45f * j0));
                        bPt = face + camRightXZ * wSpan + Vector3.up * (hSpan * (-0.35f + 0.45f * j1));
                        width = 0.48f;
                    }
                    else
                    {
                        a = b.center + Vector3.up * (ext.y + 0.08f) + camRightXZ * (j0 * wSpan * 0.85f);
                        bPt = face - Vector3.up * (hSpan * 0.65f) - camRightXZ * (j1 * wSpan * 0.85f);
                        width = 0.44f;
                    }
                    break;
                }
            }
        }

        static void ResolvePropCoronaAnchor(MapPropKind kind, Vector3 baseAnchor, Vector3 topAnchor, in Bounds b,
            Vector3 toCamXZ, Vector3 camRightXZ, int slotIndex, int seed, out Vector3 pos, out float size)
        {
            float j0 = HashSigned(seed * 17 + 5);
            float j1 = HashSigned(seed * 23 + 9);
            Vector3 ext = b.extents;

            switch (kind)
            {
                case MapPropKind.StreetLamp:
                {
                    Vector3 poleTop = new Vector3(baseAnchor.x, b.max.y - 0.16f, baseAnchor.z);
                    Vector3 headPos = new Vector3(topAnchor.x, Mathf.Clamp(topAnchor.y, b.max.y - 0.65f, b.max.y), topAnchor.z);
                    if (slotIndex == 0)
                    {
                        pos = headPos;
                        size = 1.28f + 0.24f * Mathf.Abs(j0);
                    }
                    else if (slotIndex == 1)
                    {
                        pos = Vector3.Lerp(baseAnchor, poleTop, 0.62f + 0.20f * j0) + toCamXZ * 0.14f;
                        size = 1.05f + 0.20f * Mathf.Abs(j1);
                    }
                    else
                    {
                        pos = baseAnchor + Vector3.up * (0.65f + 0.35f * Mathf.Abs(j1)) + toCamXZ * 0.16f;
                        size = 0.92f + 0.18f * Mathf.Abs(j0);
                    }
                    break;
                }

                case MapPropKind.Car:
                {
                    Vector3 longAxis = ext.x >= ext.z ? Vector3.right : Vector3.forward;
                    Vector3 shortAxis = ext.x >= ext.z ? Vector3.forward : Vector3.right;
                    float longHalf = Mathf.Max(ext.x, ext.z) * 0.72f;
                    float shortHalf = Mathf.Min(ext.x, ext.z) * 0.72f;
                    float sign = slotIndex == 0 ? 0.75f : slotIndex == 1 ? -0.75f : 0.15f * j0;
                    pos = b.center
                        + longAxis * (sign * longHalf)
                        + shortAxis * (j1 * shortHalf)
                        + Vector3.up * (ext.y * (0.65f + 0.35f * Mathf.Abs(j0)));
                    size = 1.48f + 0.30f * Mathf.Abs(j0);
                    break;
                }

                case MapPropKind.VendingMachine:
                    pos = b.center + toCamXZ * (Mathf.Min(ext.x, ext.z) + 0.12f)
                        + camRightXZ * (j0 * Mathf.Max(ext.x, ext.z) * 0.60f)
                        + Vector3.up * (slotIndex == 0 ? ext.y * 0.70f : slotIndex == 1 ? ext.y * 0.10f : -ext.y * 0.35f);
                    size = 1.18f + 0.22f * Mathf.Abs(j1);
                    break;

                case MapPropKind.Manhole:
                    pos = new Vector3(b.center.x, baseAnchor.y + 0.14f, b.center.z) + camRightXZ * (j0 * 0.38f);
                    size = 0.96f + 0.18f * Mathf.Abs(j1);
                    break;

                default:
                    pos = b.center + toCamXZ * (Mathf.Min(ext.x, ext.z) + 0.08f)
                        + camRightXZ * (j0 * 0.30f)
                        + Vector3.up * (ext.y * (0.25f + 0.45f * j1));
                    size = 0.98f + 0.18f * Mathf.Abs(j0);
                    break;
            }
        }

        static bool EvalElectricBurst(float time, float period, float phaseOffset, float duty, int frameCount, int seed,
            out float intensity, out int frameIndex, out int cycleIndex, out bool flipX)
        {
            float raw = time / period + phaseOffset;
            cycleIndex = Mathf.FloorToInt(raw);
            float f = raw - cycleIndex;
            if (f >= duty) { intensity = 0f; frameIndex = 0; flipX = false; return false; }

            float u = f / duty;
            float attack = Mathf.Clamp01(u / 0.12f);
            float decay = Mathf.Pow(1f - u, 0.70f);
            float strobe = 0.76f + 0.24f * Mathf.Abs(Mathf.Sin(u * 24f + seed * 1.7f));
            intensity = attack * decay * strobe;

            int step = Mathf.FloorToInt(u * 3.6f);
            int hash = (cycleIndex * 73 + seed * 31 + step * 17) & 0x7FFFFFFF;
            frameIndex = hash % frameCount;
            flipX = ((hash >> 3) & 1) != 0;
            return intensity > 0.03f;
        }

        static void PlaceElectricRibbon(ElectricQuadSlot slot, Vector3 a, Vector3 b, float width, Vector3 camPos, float pullTowardCam, float lengthPad = 1.18f)
        {
            Vector3 seg = b - a;
            float len = seg.magnitude;
            if (len < 0.05f) { slot.Renderer.enabled = false; return; }

            Vector3 mid = (a + b) * 0.5f;
            Vector3 toCam = camPos - mid;
            float camDist = toCam.magnitude;
            Vector3 viewDir = camDist > 1e-3f ? toCam / camDist : Vector3.up;
            mid += viewDir * Mathf.Min(pullTowardCam, camDist * 0.25f);

            Vector3 right = seg / len;
            Vector3 up = Vector3.Cross(viewDir, right);
            if (up.sqrMagnitude < 1e-4f) up = Vector3.Cross(Vector3.up, right);
            if (up.sqrMagnitude < 1e-4f) up = Vector3.forward;
            else up.Normalize();
            Vector3 fwd = Vector3.Cross(right, up).normalized;

            slot.Transform.SetPositionAndRotation(mid, Quaternion.LookRotation(fwd, up));
            slot.Transform.localScale = new Vector3(len * lengthPad, width, 1f);
            slot.Renderer.enabled = true;
        }

        static void PlaceElectricCard(ElectricQuadSlot slot, Vector3 worldPos, float size, Vector3 camPos, Quaternion camRot, float spinDeg, float pullTowardCam)
        {
            Vector3 toCam = camPos - worldPos;
            float camDist = toCam.magnitude;
            Vector3 pos = camDist > 1e-3f
                ? worldPos + (toCam / camDist) * Mathf.Min(pullTowardCam, camDist * 0.25f)
                : worldPos;
            slot.Transform.SetPositionAndRotation(pos, camRot * Quaternion.Euler(0f, 0f, spinDeg));
            slot.Transform.localScale = new Vector3(size, size, 1f);
            slot.Renderer.enabled = true;
        }

        static void ApplyElectricBlock(ElectricQuadSlot slot, float cols, float rows, int frameIdx, bool flipX, float intensity, Color outerColor, Color coreColor)
        {
            var block = slot.Block;
            block.SetVector(IdHeiElecGrid, new Vector4(cols, rows, frameIdx, flipX ? 1f : 0f));
            block.SetColor(IdHeiElecOuterColor, outerColor);
            block.SetColor(IdHeiElecCoreColor, coreColor);
            block.SetFloat(IdHeiElecIntensity, intensity);
            slot.Renderer.SetPropertyBlock(block);
        }

        static Texture2D BuildHeiComboGroundGlowTexture(int size)
        {
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 0.98f) { px[y * size + x] = Color.clear; continue; }
                float a = Mathf.Pow(Mathf.Clamp01(1f - r / 0.98f), 2.35f);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            return CreateDecalTexture("HeiComboGroundGlow", size, px);
        }

        static Texture2D BuildHeiComboHazardRingTexture(int size)
        {
            const float dashCount = 32f;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 0.996f) { px[y * size + x] = Color.clear; continue; }

                float ang = Mathf.Atan2(v, u);
                float edgeClip = 1f - SmoothRange(0.968f, 0.996f, r);
                float dashMask = SmoothRange(-0.08f, 0.24f, Mathf.Cos(ang * dashCount));
                float rimDist = Mathf.Abs(r - GroundIndicatorRimNorm);
                float rimCore = (1f - SmoothRange(0.005f, 0.013f, rimDist)) * dashMask;
                float rimHalo = Mathf.Exp(-Mathf.Pow(rimDist / 0.024f, 2f)) * (0.08f + 0.28f * dashMask);

                float insideMask = 1f - SmoothRange(GroundIndicatorRimNorm - 0.006f, GroundIndicatorRimNorm + 0.005f, r);
                float innerWash = SmoothRange(0.80f, GroundIndicatorRimNorm, r) * insideMask * 0.075f;

                float alpha = Mathf.Clamp01(Mathf.Max(innerWash, Mathf.Max(rimCore, rimHalo)) * edgeClip);
                float lum = Mathf.Lerp(0.84f, 1.0f, rimCore);
                px[y * size + x] = new Color(lum, lum, lum, alpha);
            }
            return CreateDecalTexture("HeiComboHazardRing", size, px);
        }
    }
}
