using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    /// <summary>
    /// Strictly local-only Fuyuki district memories, crimson footprint trails, and StreetBlackout safe-lamp
    /// sanctuary beacon + cascading electrical relay clicks for Tohno Shiki's 3rd (Schizophrenic) route.
    /// Zero gameplay impact and zero network traffic; other players see and hear nothing.
    /// </summary>
    internal sealed class TohnoSchizoFuyukiDistricts
    {
        enum FuyukiDistrict : byte
        {
            None = 0,
            School = 1,
            Church = 2,
            River = 3,
            Shopping = 4,
            Park = 5,
            Ryuudou = 6,
            Emiya = 7,
        }

        const int MaxFootprints = 24;
        const int MaxStreetOmens = 6;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        static Texture2D sharedFootprintTex;
        static Texture2D sharedKanjiDeathTex;
        static Texture2D sharedKanji17Tex;
        static Texture2D sharedSlashMarksTex;
        static Texture2D sharedEmptyShadowTex;
        static Mesh sharedQuadMesh;
        static Mesh sharedConeMesh;
        static Material sharedFootprintMat;
        static Material sharedKanjiDeathMat;
        static Material sharedKanji17Mat;
        static Material sharedSlashMarksMat;
        static Material sharedEmptyShadowMat;
        static Material sharedBeaconMat;
        static AudioClip sharedBellClip;
        static AudioClip sharedChimeClip;
        static AudioClip sharedRelayClickClip;
#if UNITY_EDITOR
        static bool reloadHooked;
#endif

        sealed class FootprintSlot
        {
            public GameObject Go;
            public MeshRenderer Renderer;
            public float Age;
            public float Lifetime;
            public float PeakAlpha;
            public bool Active;
        }

        sealed class StreetOmenSlot
        {
            public GameObject Go;
            public MeshRenderer Renderer;
            public Vector3 WorldPos;
            public int Kind; // 0 = 死 kanji, 1 = 十七 kanji, 2 = 17 slashes, 3 = empty human shadow
            public float Age;
            public float Lifetime;
            public float PeakAlpha;
            public bool Dissolving;
            public float DissolveAge;
            public bool Active;
        }

        readonly FootprintSlot[] footprints = new FootprintSlot[MaxFootprints];
        GameObject footprintsRoot;
        int footprintCursor;
        float alleyTrailCooldown = 8f;
        Vector3 lastOwnStepPos;
        bool hasLastOwnStepPos;
        bool ownStepLeft;

        readonly StreetOmenSlot[] streetOmens = new StreetOmenSlot[MaxStreetOmens];
        GameObject streetOmensRoot;
        float streetOmenSpawnTimer = 0.6f;
        int streetOmenCursor;
        MaterialPropertyBlock omenPropBlock;

        // District memory tracking (once per round per district).
        int lastDistrictRound = -1;
        int visitedDistrictMask;
        FuyukiDistrict currentDistrict;
        float districtStayTimer;
        float districtCooldown = 4f;

        // StreetBlackout diegetic working streetlamp (real warm Point Light + subtle volumetric cone, zero floor ring).
        GameObject blackoutRoot;
        MeshRenderer blackoutConeRenderer;
        Light blackoutSafeLight;
        MaterialPropertyBlock beaconPropBlock;
        MaterialPropertyBlock footprintPropBlock;
        bool wasBlackoutActive;
        int blackoutClickStage;
        float blackoutClock;

        GameObject audioGo;
        AudioSource audioSrc;
        int rngStep = 19;

        public void OnPauseChanged(bool isPaused)
        {
            if (audioSrc == null) return;
            if (isPaused && audioSrc.isPlaying) audioSrc.Pause();
            else if (!isPaused) audioSrc.UnPause();
        }

        public void Step(
            Simulation drawnWorld,
            Unit unit,
            TohnoShikiD d,
            Vector3 heroWorldPos,
            Quaternion heroRot,
            bool busyInCombat,
            bool anyVisionActive,
            TohnoSchizoKind activeKind,
            in LocalIllusionState illusionState,
            float udt,
            Func<AudioClip> getWoodCreakClip)
        {
            bool valid = drawnWorld != null && unit != null && unit.IsAlive && d != null
                && d.SchizoRouteActive && d.Evolution == TohnoEvolution.None
                && !d.QteTrial.Active && !d.VoidTrial.IsActive
                && !d.IsSchizophreniaSuppressed(drawnWorld);
            bool inArena = MapWorld.Current != null
                && string.Equals(MapWorld.Current.ShownZone, MapWorld.ArenaZone, StringComparison.Ordinal);

            if (!valid || !inArena || illusionState.MansionFlashbackActive)
            {
                HideBlackoutBeacon();
                StepFootprints(udt, clearAll: !valid || !inArena);
                StepStreetOmens(drawnWorld, heroWorldPos, heroRot, 0, busyInCombat: false, glassesOff: false, udt: 0f, clearAll: true);
                return;
            }

            int stacks = d.NanayaStacks(unit);
            int roundNum = drawnWorld.Rounds.Enabled ? drawnWorld.Rounds.RoundNumber : 0;
            if (roundNum != lastDistrictRound)
            {
                lastDistrictRound = roundNum;
                visitedDistrictMask = 0;
                currentDistrict = FuyukiDistrict.None;
                districtStayTimer = 0f;
            }

            // 1. District Memory whispers (55+, once per round per Fuyuki district, outside combat and active visions).
            if (stacks >= 55 && !busyInCombat && !anyVisionActive && udt > 0f)
                StepDistrictMemory(heroWorldPos, udt, getWoodCreakClip);

            // 2. Crimson Footprints (65+ mystery alley trails; 70+ or Glasses-OFF own fading steps).
            StepFootprints(udt, clearAll: false);
            if (udt > 0f)
                StepFootprintSpawners(drawnWorld, unit, heroWorldPos, heroRot, stacks, busyInCombat, illusionState.GlassesOffActive, udt);

            // 2b. Persistent large 3D street hallucinations (60+): blood-ink kanji (死 / 十七), 17 knife gouges,
            //     and impossible empty human shadows lying across roads/sidewalks (vanish on close approach).
            StepStreetOmens(drawnWorld, heroWorldPos, heroRot, stacks, busyInCombat, illusionState.GlassesOffActive, udt, clearAll: stacks < 58);

            // 3. StreetBlackout safe-lamp sanctuary beacon + cascading electrical relay clicks.
            bool blackout = activeKind == TohnoSchizoKind.StreetBlackout && illusionState.StreetBlackout01 > 0.01f;
            if (blackout)
                StepBlackoutBeacon(illusionState, heroWorldPos, udt);
            else
                HideBlackoutBeacon();
        }

        void StepDistrictMemory(Vector3 heroWorldPos, float udt, Func<AudioClip> getWoodCreakClip)
        {
            if (districtCooldown > 0f)
            {
                districtCooldown -= udt;
                return;
            }

            var dist = ClassifyDistrict(heroWorldPos.x, heroWorldPos.z);
            if (dist == FuyukiDistrict.None || (visitedDistrictMask & (1 << (int)dist)) != 0)
            {
                currentDistrict = dist;
                districtStayTimer = 0f;
                return;
            }

            if (dist != currentDistrict)
            {
                currentDistrict = dist;
                districtStayTimer = 0f;
                return;
            }

            districtStayTimer += udt;
            if (districtStayTimer < 1.35f)
                return;

            visitedDistrictMask |= 1 << (int)dist;
            districtCooldown = 14f;
            districtStayTimer = 0f;

            switch (dist)
            {
                case FuyukiDistrict.School:
                    LocalIllusionOverlay.NotifyVoidWhisper(
                        "«...Школа?.. Я ведь только что сидел за партой... Почему двор пустой?..»",
                        new Color(0.84f, 0.88f, 0.96f, 1f), 4.0f, kanjiCell: 2);
                    PlayClipAt(EnsureSchoolChimeClip(), heroWorldPos + new Vector3(6f, 3f, 6f), 0.28f, 0.92f);
                    break;

                case FuyukiDistrict.Church:
                    LocalIllusionOverlay.NotifyVoidWhisper(
                        "«...Холодно. Слишком много имён на камнях... и этот звон в висках...»",
                        new Color(0.92f, 0.72f, 0.78f, 1f), 4.1f, kanjiCell: 5);
                    PlayClipAt(EnsureChurchBellClip(), heroWorldPos + new Vector3(4f, 5f, -4f), 0.34f, 0.84f);
                    break;

                case FuyukiDistrict.River:
                    LocalIllusionOverlay.NotifyVoidWhisper(
                        "«...Вода течёт не в ту сторону... или у меня опять кружится голова?..»",
                        new Color(0.76f, 0.84f, 0.94f, 1f), 3.9f, kanjiCell: 7);
                    PlayClipAt(UnitViews.LoadClip("TohnoShiki/YY-F2"), heroWorldPos + Vector3.up, 0.24f, 0.76f);
                    break;

                case FuyukiDistrict.Shopping:
                    LocalIllusionOverlay.NotifyVoidWhisper(
                        "«...За витриной кто-то стоит... Нет. Там никого нет...»",
                        new Color(0.94f, 0.74f, 0.76f, 1f), 3.9f, kanjiCell: 1);
                    PlayClipAt(EnsureRelayClickClip(), heroWorldPos + new Vector3(3f, 2f, 2f), 0.30f, 1.05f);
                    break;

                case FuyukiDistrict.Park:
                    LocalIllusionOverlay.NotifyVoidWhisper(
                        "«...Лепестки не падают. Они застыли в воздухе...»",
                        new Color(0.96f, 0.78f, 0.84f, 1f), 3.8f, kanjiCell: 4);
                    break;

                case FuyukiDistrict.Ryuudou:
                    LocalIllusionOverlay.NotifyVoidWhisper(
                        "«...Ступени, старое дерево... Пахнет так же, как в особняке...»",
                        new Color(0.90f, 0.78f, 0.72f, 1f), 3.9f, kanjiCell: 3);
                    if (getWoodCreakClip != null)
                        PlayClipAt(getWoodCreakClip(), heroWorldPos + Vector3.up, 0.32f, 0.82f);
                    break;

                case FuyukiDistrict.Emiya:
                    LocalIllusionOverlay.NotifyVoidWhisper(
                        "«...Чужой дом. Почему мне кажется, что я уже перелезал через эту стену?..»",
                        new Color(0.88f, 0.74f, 0.80f, 1f), 4.0f, kanjiCell: 6);
                    if (getWoodCreakClip != null)
                        PlayClipAt(getWoodCreakClip(), heroWorldPos + Vector3.up, 0.30f, 0.76f);
                    break;
            }
        }

        static FuyukiDistrict ClassifyDistrict(float wx, float wz)
        {
            if (wx >= -81.0f && wx <= -65.0f && wz >= 59.5f && wz <= 72.5f)
                return FuyukiDistrict.Emiya;
            if (wx >= 60.0f && wx <= 84.5f && wz >= -16.0f && wz <= 12.5f)
                return FuyukiDistrict.Church;
            if (wx >= -62.0f && wx <= -34.0f && wz >= -11.5f && wz <= 22.0f)
                return FuyukiDistrict.School;
            if (wx >= -85.0f && wx <= -61.5f && wz >= -16.5f && wz <= 59.0f)
                return FuyukiDistrict.Ryuudou;
            if (wx >= -33.5f && wx <= 8.5f && wz >= 33.8f && wz <= 73.6f)
                return FuyukiDistrict.Park;
            if (wx >= -12.0f && wx <= 19.0f && wz >= -68.0f && wz <= 33.8f)
                return FuyukiDistrict.River;
            if ((wx >= 19.5f && wx <= 60.0f && wz >= -16.0f && wz <= 64.0f)
                || (wx >= -44.5f && wx <= -12.5f && wz >= 14.0f && wz <= 33.5f))
                return FuyukiDistrict.Shopping;
            return FuyukiDistrict.None;
        }

        void StepFootprintSpawners(
            Simulation world,
            Unit unit,
            Vector3 heroWorldPos,
            Quaternion heroRot,
            int stacks,
            bool busyInCombat,
            bool glassesOff,
            float udt)
        {
            // A) Own damp crimson footprints at 70+ stacks or whenever Mystic Eyes (glasses OFF) are open.
            if (stacks >= 70 || glassesOff)
            {
                if (!hasLastOwnStepPos)
                {
                    lastOwnStepPos = heroWorldPos;
                    hasLastOwnStepPos = true;
                }
                else
                {
                    var delta = heroWorldPos - lastOwnStepPos;
                    delta.y = 0f;
                    if (delta.sqrMagnitude >= 0.88f * 0.88f)
                    {
                        var dir = delta.normalized;
                        var right = new Vector3(dir.z, 0f, -dir.x);
                        float side = ownStepLeft ? -0.14f : 0.14f;
                        ownStepLeft = !ownStepLeft;
                        var stepPos = heroWorldPos - dir * 0.22f + right * side;
                        SpawnFootprint(stepPos, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, lifetime: 3.4f, peakAlpha: glassesOff ? 0.64f : 0.52f);
                        lastOwnStepPos = heroWorldPos;
                    }
                }
            }
            else
            {
                hasLastOwnStepPos = false;
            }

            // B) Mystery alley trail (65+, outside combat): 7 bare bloody footsteps walking away around a corner.
            if (stacks >= 65 && !busyInCombat)
            {
                alleyTrailCooldown -= udt;
                if (alleyTrailCooldown <= 0f)
                {
                    float t65 = Mathf.Clamp01((stacks - 65f) / 35f);
                    alleyTrailCooldown = Mathf.Lerp(21f, 13f, t65) + NextHash01() * 5f;
                    TrySpawnAlleyFootprintTrail(world, heroWorldPos, heroRot);
                }
            }
        }

        void TrySpawnAlleyFootprintTrail(Simulation world, Vector3 heroWorld, Quaternion heroRot)
        {
            var nav = world?.Nav;
            var fwd = heroRot * Vector3.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            float baseAng = Mathf.Atan2(fwd.z, fwd.x) + (NextHash01() * 2f - 1f) * 1.15f;
            float startDist = 5.5f + NextHash01() * 4.2f;
            var start = new Vector3(heroWorld.x + Mathf.Cos(baseAng) * startDist, heroWorld.y, heroWorld.z + Mathf.Sin(baseAng) * startDist);
            float walkAng = baseAng + (NextHash01() > 0.5f ? 0.55f : -0.55f);
            var walkDir = new Vector3(Mathf.Cos(walkAng), 0f, Mathf.Sin(walkAng));
            var walkRight = new Vector3(walkDir.z, 0f, -walkDir.x);
            float yawDeg = Mathf.Atan2(walkDir.x, walkDir.z) * Mathf.Rad2Deg;

            for (int step = 0; step < 7; step++)
            {
                var p = start + walkDir * (step * 0.78f) + walkRight * ((step & 1) == 0 ? -0.15f : 0.15f);
                if (nav != null && nav.IsLoaded)
                {
                    float sx = p.x / WorldScale.MetersPerUnit;
                    float sz = p.z / WorldScale.MetersPerUnit;
                    if (!nav.IsWalkablePoint(sx, sz)) break;
                    if (nav.ZoneId(sx, sz) != MapNavGrid.ZoneArena) break;
                }
                float fadeEnd = 1f - step * 0.08f;
                SpawnFootprint(p, yawDeg, lifetime: 8.8f - step * 0.22f, peakAlpha: 0.62f * fadeEnd);
            }
        }

        void SpawnFootprint(Vector3 worldPos, float yawDeg, float lifetime, float peakAlpha)
        {
            EnsureFootprintAssets();
            if (sharedQuadMesh == null || sharedFootprintMat == null) return;
            if (footprintsRoot == null)
                footprintsRoot = new GameObject("TohnoSchizoFootprints") { hideFlags = HideFlags.DontSave };
            if (!footprintsRoot.activeSelf) footprintsRoot.SetActive(true);

            int idx = footprintCursor++ % MaxFootprints;
            var slot = footprints[idx];
            if (slot == null)
            {
                var go = new GameObject($"Footprint_{idx}") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(footprintsRoot.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = sharedQuadMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = sharedFootprintMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                slot = new FootprintSlot { Go = go, Renderer = mr };
                footprints[idx] = slot;
            }

            float groundY = WorldScale.GroundY(worldPos.x, worldPos.z);
            slot.Go.transform.SetPositionAndRotation(
                new Vector3(worldPos.x, groundY + 0.036f, worldPos.z),
                Quaternion.Euler(90f, yawDeg, 0f));
            slot.Go.transform.localScale = new Vector3(0.40f, 0.68f, 1f);
            slot.Age = 0f;
            slot.Lifetime = Mathf.Max(0.4f, lifetime);
            slot.PeakAlpha = Mathf.Clamp01(peakAlpha);
            slot.Active = true;
            if (!slot.Go.activeSelf) slot.Go.SetActive(true);
            ApplyFootprintColor(slot, slot.PeakAlpha * 0.25f);
        }

        void StepFootprints(float udt, bool clearAll)
        {
            for (int i = 0; i < MaxFootprints; i++)
            {
                var slot = footprints[i];
                if (slot == null || !slot.Active) continue;
                if (clearAll)
                {
                    slot.Active = false;
                    if (slot.Go != null && slot.Go.activeSelf) slot.Go.SetActive(false);
                    continue;
                }
                if (udt <= 0f) continue;
                slot.Age += udt;
                if (slot.Age >= slot.Lifetime)
                {
                    slot.Active = false;
                    if (slot.Go != null && slot.Go.activeSelf) slot.Go.SetActive(false);
                    continue;
                }
                float fadeIn = Mathf.Clamp01(slot.Age / 0.24f);
                float fadeOut = Mathf.Clamp01((slot.Lifetime - slot.Age) / 1.45f);
                ApplyFootprintColor(slot, slot.PeakAlpha * fadeIn * fadeOut);
            }
        }

        void ApplyFootprintColor(FootprintSlot slot, float alpha)
        {
            if (slot?.Renderer == null) return;
            footprintPropBlock ??= new MaterialPropertyBlock();
            var col = new Color(0.42f, 0.015f, 0.035f, Mathf.Clamp01(alpha));
            footprintPropBlock.SetColor(BaseColorId, col);
            footprintPropBlock.SetColor(ColorId, col);
            slot.Renderer.SetPropertyBlock(footprintPropBlock);
        }

        void StepStreetOmens(
            Simulation world,
            Vector3 heroWorldPos,
            Quaternion heroRot,
            int stacks,
            bool busyInCombat,
            bool glassesOff,
            float udt,
            bool clearAll)
        {
            int activeCount = 0;
            for (int i = 0; i < MaxStreetOmens; i++)
            {
                var slot = streetOmens[i];
                if (slot == null || !slot.Active) continue;
                if (clearAll)
                {
                    slot.Active = false;
                    if (slot.Go != null && slot.Go.activeSelf) slot.Go.SetActive(false);
                    continue;
                }
                if (udt > 0f)
                    slot.Age += udt;

                float dx = slot.WorldPos.x - heroWorldPos.x;
                float dz = slot.WorldPos.z - heroWorldPos.z;
                float distSq = dx * dx + dz * dz;
                // Dissolve cleanly when Shiki approaches closely ("did I just imagine that?"), or walks far away, or opens Mystic Eyes on shadows.
                bool tooClose = distSq < 4.2f * 4.2f;
                bool tooFar = distSq > 24.5f * 24.5f;
                bool cutByEyes = glassesOff && slot.Kind == 3 && distSq < 15.0f * 15.0f;
                if (!slot.Dissolving && (tooClose || tooFar || cutByEyes || slot.Age >= slot.Lifetime))
                {
                    slot.Dissolving = true;
                    slot.DissolveAge = 0f;
                }

                float alpha;
                if (slot.Dissolving)
                {
                    slot.DissolveAge += udt;
                    float u = Mathf.Clamp01(slot.DissolveAge / (tooClose || cutByEyes ? 0.24f : 1.15f));
                    alpha = slot.PeakAlpha * (1f - u);
                    if (u >= 1f)
                    {
                        slot.Active = false;
                        if (slot.Go != null && slot.Go.activeSelf) slot.Go.SetActive(false);
                        continue;
                    }
                }
                else
                {
                    float fadeIn = Mathf.Clamp01(slot.Age / 0.65f);
                    float breathe = 0.86f + 0.14f * Mathf.Sin(slot.Age * 2.2f + i * 1.9f);
                    alpha = slot.PeakAlpha * fadeIn * breathe * (busyInCombat ? 0.52f : 1f);
                }

                ApplyStreetOmenColor(slot, alpha);
                activeCount++;
            }

            if (clearAll || udt <= 0f) return;

            int desired = stacks >= 84 ? 6 : (stacks >= 72 ? 4 : (stacks >= 58 ? 2 : 0));
            if (activeCount >= desired) return;

            streetOmenSpawnTimer -= udt;
            if (streetOmenSpawnTimer > 0f) return;
            streetOmenSpawnTimer = activeCount == 0 ? 0.35f : 1.65f;

            TrySpawnStreetOmen(world, heroWorldPos, heroRot, stacks, glassesOff);
        }

        void TrySpawnStreetOmen(Simulation world, Vector3 heroWorld, Quaternion heroRot, int stacks, bool glassesOff)
        {
            EnsureFootprintAssets();
            EnsureStreetOmenAssets();
            if (sharedQuadMesh == null || sharedKanjiDeathMat == null) return;

            var nav = world?.Nav;
            var fwd = heroRot * Vector3.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            float baseAng = Mathf.Atan2(fwd.z, fwd.x);

            for (int attempt = 0; attempt < 10; attempt++)
            {
                float ang = baseAng + (NextHash01() * 2f - 1f) * Mathf.PI;
                float dist = 6.2f + NextHash01() * 10.5f;
                float wx = heroWorld.x + Mathf.Cos(ang) * dist;
                float wz = heroWorld.z + Mathf.Sin(ang) * dist;
                if (nav != null && nav.IsLoaded)
                {
                    float sx = wx / WorldScale.MetersPerUnit;
                    float sz = wz / WorldScale.MetersPerUnit;
                    if (!nav.IsWalkablePoint(sx, sz)) continue;
                    if (nav.ZoneId(sx, sz) != MapNavGrid.ZoneArena) continue;
                }
                float wy = WorldScale.GroundY(wx, wz);
                if (Mathf.Abs(wy - heroWorld.y) > 2.0f) continue;

                // Ensure the omen lands on flat walkable street/sidewalk — never overhanging a riverbank drop, curb cliff, or wall!
                const float flatR = 1.25f;
                float hL = WorldScale.GroundY(wx - flatR, wz);
                float hR = WorldScale.GroundY(wx + flatR, wz);
                float hD = WorldScale.GroundY(wx, wz - flatR);
                float hU = WorldScale.GroundY(wx, wz + flatR);
                float maxSlopeDiff = Mathf.Max(
                    Mathf.Max(Mathf.Abs(hL - wy), Mathf.Abs(hR - wy)),
                    Mathf.Max(Mathf.Abs(hD - wy), Mathf.Abs(hU - wy)));
                if (maxSlopeDiff > 0.24f) continue;
                if (nav != null && nav.IsLoaded)
                {
                    float invS = 1f / WorldScale.MetersPerUnit;
                    if (!nav.IsWalkablePoint((wx - flatR) * invS, wz * invS)
                        || !nav.IsWalkablePoint((wx + flatR) * invS, wz * invS)
                        || !nav.IsWalkablePoint(wx * invS, (wz - flatR) * invS)
                        || !nav.IsWalkablePoint(wx * invS, (wz + flatR) * invS))
                        continue;
                }

                bool tooNearExisting = false;
                for (int k = 0; k < MaxStreetOmens; k++)
                {
                    var ex = streetOmens[k];
                    if (ex == null || !ex.Active) continue;
                    float exDx = ex.WorldPos.x - wx;
                    float exDz = ex.WorldPos.z - wz;
                    if (exDx * exDx + exDz * exDz < 4.5f * 4.5f) { tooNearExisting = true; break; }
                }
                if (tooNearExisting) continue;

                int kind = (streetOmenCursor + attempt) % 4;
                if (glassesOff && kind == 3) kind = 2;
                SpawnStreetOmenAt(new Vector3(wx, wy, wz), kind, stacks);
                return;
            }
        }

        void SpawnStreetOmenAt(Vector3 worldPos, int kind, int stacks)
        {
            if (streetOmensRoot == null)
                streetOmensRoot = new GameObject("TohnoSchizoStreetOmens") { hideFlags = HideFlags.DontSave };
            if (!streetOmensRoot.activeSelf) streetOmensRoot.SetActive(true);

            int idx = -1;
            for (int i = 0; i < MaxStreetOmens; i++)
            {
                if (streetOmens[i] == null || !streetOmens[i].Active) { idx = i; break; }
            }
            if (idx < 0) idx = streetOmenCursor % MaxStreetOmens;
            streetOmenCursor++;

            var slot = streetOmens[idx];
            if (slot == null)
            {
                var go = new GameObject($"StreetOmen_{idx}") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(streetOmensRoot.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = sharedQuadMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                slot = new StreetOmenSlot { Go = go, Renderer = mr };
                streetOmens[idx] = slot;
            }

            Material mat = kind switch
            {
                0 => sharedKanjiDeathMat,
                1 => sharedKanji17Mat,
                2 => sharedSlashMarksMat,
                _ => sharedEmptyShadowMat,
            };
            if (mat == null) return;
            slot.Renderer.sharedMaterial = mat;
            slot.WorldPos = worldPos;
            slot.Kind = kind;
            slot.Age = 0f;
            slot.Dissolving = false;
            slot.DissolveAge = 0f;
            slot.Lifetime = 12.0f + NextHash01() * 8.0f;
            float madScale = Mathf.Clamp01((stacks - 55f) / 40f);
            slot.PeakAlpha = kind == 3
                ? Mathf.Lerp(0.50f, 0.72f, madScale)
                : Mathf.Lerp(0.46f, 0.68f, madScale);
            slot.Active = true;

            float yaw = kind == 3
                ? (NextHash01() * 360f)
                : ((NextHash01() - 0.5f) * 44f);
            Vector3 scale = kind switch
            {
                0 => new Vector3(1.90f, 1.90f, 1f),
                1 => new Vector3(2.00f, 1.70f, 1f),
                2 => new Vector3(2.35f, 2.05f, 1f),
                _ => new Vector3(1.85f, 3.05f, 1f),
            };
            // Slope-conform quad to the actual pavement normal so stains hug the asphalt seamlessly.
            const float nR = 0.85f;
            float nL = WorldScale.GroundY(worldPos.x - nR, worldPos.z);
            float nR_ = WorldScale.GroundY(worldPos.x + nR, worldPos.z);
            float nD = WorldScale.GroundY(worldPos.x, worldPos.z - nR);
            float nU = WorldScale.GroundY(worldPos.x, worldPos.z + nR);
            float maxSl = nR * 0.5f;
            var groundNormal = new Vector3(
                Mathf.Clamp(nL - nR_, -maxSl, maxSl),
                2f * nR,
                Mathf.Clamp(nD - nU, -maxSl, maxSl)).normalized;
            float surfY = Mathf.Max(worldPos.y, 0.25f * (nL + nR_ + nD + nU)) + 0.042f;
            var slopeRot = Quaternion.FromToRotation(Vector3.up, groundNormal) * Quaternion.Euler(90f, yaw, 0f);
            slot.Go.transform.SetPositionAndRotation(new Vector3(worldPos.x, surfY, worldPos.z), slopeRot);
            slot.Go.transform.localScale = scale;
            if (!slot.Go.activeSelf) slot.Go.SetActive(true);
            ApplyStreetOmenColor(slot, slot.PeakAlpha * 0.15f);
        }

        void ApplyStreetOmenColor(StreetOmenSlot slot, float alpha)
        {
            if (slot?.Renderer == null) return;
            omenPropBlock ??= new MaterialPropertyBlock();
            // Deep nocturnal dried-blood palette baked with dark coagulated tones in the texture —
            // reads as real wet/dried blood stained into midnight asphalt, never a glowing neon sticker.
            Color col = slot.Kind switch
            {
                0 => new Color(0.68f, 0.58f, 0.58f, Mathf.Clamp01(alpha)),
                1 => new Color(0.66f, 0.56f, 0.56f, Mathf.Clamp01(alpha)),
                2 => new Color(0.66f, 0.58f, 0.58f, Mathf.Clamp01(alpha)),
                _ => new Color(0.03f, 0.020f, 0.040f, Mathf.Clamp01(alpha)),
            };
            omenPropBlock.SetColor(BaseColorId, col);
            omenPropBlock.SetColor(ColorId, col);
            slot.Renderer.SetPropertyBlock(omenPropBlock);
        }

        void StepBlackoutBeacon(in LocalIllusionState state, Vector3 heroWorldPos, float udt)
        {
            if (!wasBlackoutActive)
            {
                wasBlackoutActive = true;
                blackoutClickStage = 0;
                blackoutClock = 0f;
            }
            blackoutClock += udt;

            // Three staggered relay-click snaps as surrounding streetlights go dead one by one.
            if (blackoutClickStage == 0 && blackoutClock >= 0.04f)
            {
                blackoutClickStage = 1;
                PlayClipAt(EnsureRelayClickClip(), heroWorldPos + new Vector3(8f, 3.5f, 4f), 0.44f, 0.96f);
            }
            else if (blackoutClickStage == 1 && blackoutClock >= 0.24f)
            {
                blackoutClickStage = 2;
                PlayClipAt(EnsureRelayClickClip(), heroWorldPos + new Vector3(-6f, 3.5f, 5f), 0.48f, 0.88f);
            }
            else if (blackoutClickStage == 2 && blackoutClock >= 0.48f)
            {
                blackoutClickStage = 3;
                PlayClipAt(EnsureRelayClickClip(), heroWorldPos + new Vector3(2f, 3.5f, -5f), 0.54f, 0.80f);
            }

            EnsureBlackoutBeacon();
            if (blackoutRoot == null) return;
            if (!blackoutRoot.activeSelf) blackoutRoot.SetActive(true);

            var lampWorld = WorldScale.ToWorld(state.StreetBlackoutLampPos);
            float groundY = WorldScale.GroundY(lampWorld.x, lampWorld.z);
            float radiusMeters = Mathf.Max(1.6f, state.StreetBlackoutSafeRadius * WorldScale.MetersPerUnit);
            float bo = Mathf.Clamp01(state.StreetBlackout01);
            float holdProg = Mathf.Clamp01(state.HintProgress01);
            float pulse = 0.86f + 0.14f * Mathf.Sin(blackoutClock * 4.2f);

            blackoutRoot.transform.position = new Vector3(lampWorld.x, groundY, lampWorld.z);
            if (blackoutConeRenderer != null)
            {
                blackoutConeRenderer.transform.localPosition = new Vector3(0f, 0.04f, 0f);
                blackoutConeRenderer.transform.localScale = new Vector3(radiusMeters * 1.05f, 4.6f, radiusMeters * 1.05f);
                beaconPropBlock ??= new MaterialPropertyBlock();
                var coneCol = Color.Lerp(
                    new Color(1.00f, 0.84f, 0.44f, 0.11f * bo * pulse),
                    new Color(0.76f, 0.96f, 1.00f, 0.16f * bo),
                    holdProg);
                beaconPropBlock.SetColor(BaseColorId, coneCol);
                beaconPropBlock.SetColor(ColorId, coneCol);
                blackoutConeRenderer.SetPropertyBlock(beaconPropBlock);
            }
            if (blackoutSafeLight != null)
            {
                blackoutSafeLight.transform.localPosition = new Vector3(0f, 2.85f, 0f);
                blackoutSafeLight.intensity = (7.5f + 2.5f * holdProg) * bo * pulse;
                blackoutSafeLight.range = Mathf.Max(10.5f, radiusMeters * 3.2f);
                blackoutSafeLight.color = Color.Lerp(new Color(1.00f, 0.80f, 0.40f, 1f), new Color(0.76f, 0.96f, 1.00f, 1f), holdProg);
            }
        }

        void HideBlackoutBeacon()
        {
            wasBlackoutActive = false;
            blackoutClickStage = 0;
            blackoutClock = 0f;
            if (blackoutRoot != null && blackoutRoot.activeSelf)
                blackoutRoot.SetActive(false);
        }

        void EnsureBlackoutBeacon()
        {
            if (blackoutRoot != null) return;
            EnsureBeaconAssets();
            if (sharedConeMesh == null || sharedBeaconMat == null) return;

            blackoutRoot = new GameObject("TohnoSchizoBlackoutBeacon") { hideFlags = HideFlags.DontSave };

            var coneGo = new GameObject("SafeLampCone") { hideFlags = HideFlags.DontSave };
            coneGo.transform.SetParent(blackoutRoot.transform, false);
            coneGo.AddComponent<MeshFilter>().sharedMesh = sharedConeMesh;
            blackoutConeRenderer = coneGo.AddComponent<MeshRenderer>();
            blackoutConeRenderer.sharedMaterial = sharedBeaconMat;
            blackoutConeRenderer.shadowCastingMode = ShadowCastingMode.Off;
            blackoutConeRenderer.receiveShadows = false;

            var lightGo = new GameObject("SafeLampLight") { hideFlags = HideFlags.DontSave };
            lightGo.transform.SetParent(blackoutRoot.transform, false);
            blackoutSafeLight = lightGo.AddComponent<Light>();
            blackoutSafeLight.type = LightType.Point;
            blackoutSafeLight.range = 10.5f;
            blackoutSafeLight.intensity = 7.5f;
            blackoutSafeLight.color = new Color(1.00f, 0.80f, 0.40f, 1f);
            blackoutSafeLight.shadows = LightShadows.None;
        }

        static void HookReloadCleanup()
        {
#if UNITY_EDITOR
            if (!reloadHooked)
            {
                reloadHooked = true;
                UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
            }
#endif
        }

        internal static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref sharedFootprintTex);
            ViewRuntimeUtils.DestroySafe(ref sharedKanjiDeathTex);
            ViewRuntimeUtils.DestroySafe(ref sharedKanji17Tex);
            ViewRuntimeUtils.DestroySafe(ref sharedSlashMarksTex);
            ViewRuntimeUtils.DestroySafe(ref sharedEmptyShadowTex);
            ViewRuntimeUtils.DestroySafe(ref sharedQuadMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedConeMesh);
            ViewRuntimeUtils.DestroySafe(ref sharedFootprintMat);
            ViewRuntimeUtils.DestroySafe(ref sharedKanjiDeathMat);
            ViewRuntimeUtils.DestroySafe(ref sharedKanji17Mat);
            ViewRuntimeUtils.DestroySafe(ref sharedSlashMarksMat);
            ViewRuntimeUtils.DestroySafe(ref sharedEmptyShadowMat);
            ViewRuntimeUtils.DestroySafe(ref sharedBeaconMat);
            ViewRuntimeUtils.DestroySafe(ref sharedBellClip);
            ViewRuntimeUtils.DestroySafe(ref sharedChimeClip);
            ViewRuntimeUtils.DestroySafe(ref sharedRelayClickClip);
        }

        static void EnsureStreetOmenAssets()
        {
            HookReloadCleanup();
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return;

            if (sharedKanjiDeathTex == null)
                sharedKanjiDeathTex = BuildCalligraphyTexture("TohnoSchizoKanjiDeath", kind: 0);
            if (sharedKanji17Tex == null)
                sharedKanji17Tex = BuildCalligraphyTexture("TohnoSchizoKanji17", kind: 1);
            if (sharedSlashMarksTex == null)
                sharedSlashMarksTex = BuildCalligraphyTexture("TohnoSchizoSlashMarks", kind: 2);
            if (sharedEmptyShadowTex == null)
                sharedEmptyShadowTex = BuildCalligraphyTexture("TohnoSchizoEmptyShadow", kind: 3);

            if (sharedKanjiDeathMat == null)
            {
                sharedKanjiDeathMat = new Material(shader) { name = "TohnoSchizoKanjiDeathMat", hideFlags = HideFlags.DontSave };
                sharedKanjiDeathMat.mainTexture = sharedKanjiDeathTex;
                sharedKanjiDeathMat.renderQueue = (int)RenderQueue.Transparent + 7;
            }
            if (sharedKanji17Mat == null)
            {
                sharedKanji17Mat = new Material(shader) { name = "TohnoSchizoKanji17Mat", hideFlags = HideFlags.DontSave };
                sharedKanji17Mat.mainTexture = sharedKanji17Tex;
                sharedKanji17Mat.renderQueue = (int)RenderQueue.Transparent + 7;
            }
            if (sharedSlashMarksMat == null)
            {
                sharedSlashMarksMat = new Material(shader) { name = "TohnoSchizoSlashMarksMat", hideFlags = HideFlags.DontSave };
                sharedSlashMarksMat.mainTexture = sharedSlashMarksTex;
                sharedSlashMarksMat.renderQueue = (int)RenderQueue.Transparent + 7;
            }
            if (sharedEmptyShadowMat == null)
            {
                sharedEmptyShadowMat = new Material(shader) { name = "TohnoSchizoEmptyShadowMat", hideFlags = HideFlags.DontSave };
                sharedEmptyShadowMat.mainTexture = sharedEmptyShadowTex;
                sharedEmptyShadowMat.renderQueue = (int)RenderQueue.Transparent + 6;
            }
        }

        static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-6f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b, out float t)
        {
            var ab = b - a;
            float lenSq = Vector2.Dot(ab, ab);
            t = lenSq > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        static float Hash2D(float x, float y)
        {
            float n = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f;
            return n - Mathf.Floor(n);
        }

        static float ValueNoise2D(float x, float y)
        {
            float ix = Mathf.Floor(x), iy = Mathf.Floor(y);
            float fx = x - ix, fy = y - iy;
            float ux = fx * fx * (3f - 2f * fx);
            float uy = fy * fy * (3f - 2f * fy);
            float a = Hash2D(ix, iy);
            float b = Hash2D(ix + 1f, iy);
            float c = Hash2D(ix, iy + 1f);
            float d = Hash2D(ix + 1f, iy + 1f);
            return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
        }

        static float Fbm2D(float x, float y) =>
            ValueNoise2D(x, y) * 0.55f + ValueNoise2D(x * 2.07f + 13.1f, y * 2.03f + 7.4f) * 0.30f + ValueNoise2D(x * 4.3f + 3.7f, y * 4.1f + 19.2f) * 0.15f;

        static float BrushStroke(Vector2 p, Vector2 a, Vector2 b, float widthStart, float widthEnd, float edgeSoft)
        {
            float d = SegDist(p, a, b, out float t);
            float w = Mathf.Lerp(widthStart, widthEnd, t);
            float grit = 0.80f + 0.28f * ValueNoise2D(p.x * 26f, p.y * 26f);
            return 1f - SmoothStep01(w * grit, w * grit + edgeSoft, d);
        }

        /// <summary>
        /// Curved quadratic-Bezier sumi-e / dried-blood calligraphy stroke with organic entry/exit pressure taper,
        /// hand-tremor wobble, and dry-brush bristle grain so strokes never look like geometric MS-Paint sticks.
        /// </summary>
        static float QuadCalligraphy(Vector2 p, Vector2 a, Vector2 ctrl, Vector2 b, float wStart, float wMid, float wEnd, float bristleSeed)
        {
            const int segs = 12;
            float minNorm = 10f;
            float bestT = 0f;
            Vector2 prev = a;
            for (int i = 1; i <= segs; i++)
            {
                float t1 = i / (float)segs;
                float u1 = 1f - t1;
                Vector2 cur = u1 * u1 * a + 2f * u1 * t1 * ctrl + t1 * t1 * b;
                float d = SegDist(p, prev, cur, out float st);
                float t = ((i - 1) + st) / segs;
                float w = t < 0.5f
                    ? Mathf.Lerp(wStart, wMid, t * 2f)
                    : Mathf.Lerp(wMid, wEnd, (t - 0.5f) * 2f);
                // Organic pressure flare near start & natural brush-tip taper at tail
                w *= 0.88f + 0.18f * Mathf.Sin(t * 7.5f + bristleSeed);
                float norm = d / Mathf.Max(0.002f, w);
                if (norm < minNorm) { minNorm = norm; bestT = t; }
                prev = cur;
            }
            // Dry-brush longitudinal bristle streaks & asphalt-tooth erosion near edges and tail
            float dry = Fbm2D(p.x * 34f + bristleSeed, p.y * 34f - bristleSeed * 0.7f);
            float edgeWarp = (dry - 0.5f) * (0.48f + 0.55f * bestT);
            float fill = 1f - SmoothStep01(0.68f + edgeWarp, 1.24f + edgeWarp, minNorm);
            // Break faint dry-brush tail into fine hairlines
            float tailDry = bestT > 0.72f ? Mathf.Lerp(1f, 0.55f + 0.65f * dry, (bestT - 0.72f) / 0.28f) : 1f;
            return Mathf.Clamp01(fill * tailDry);
        }

        static Texture2D BuildCalligraphyTexture(string name, int kind)
        {
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            var px = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size; // 0 = bottom, 1 = top
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size;
                    // Subtle organic asphalt surface warp so strokes sit inside cracked stone grain
                    float warpX = (Fbm2D(nx * 14f + kind * 5.3f, ny * 14f) - 0.5f) * 0.016f;
                    float warpY = (Fbm2D(nx * 14f + 19.7f, ny * 14f + kind * 4.1f) - 0.5f) * 0.016f;
                    var p = new Vector2(nx + warpX, ny + warpY);
                    float asphaltGrain = Fbm2D(nx * 28f + 4.2f, ny * 28f + 8.6f);
                    float finePores = ValueNoise2D(nx * 74f, ny * 74f);
                    float ink = 0f;
                    float stainHalo = 0f;

                    if (kind == 0)
                    {
                        // Authentic frantic brush-calligraphy 死 (Death): rich variable brush weight, curved hooks, dry tapered tails.
                        ink = Mathf.Max(ink, QuadCalligraphy(p, new Vector2(0.15f, 0.80f), new Vector2(0.50f, 0.85f), new Vector2(0.85f, 0.83f), 0.034f, 0.024f, 0.038f, 1.1f));
                        // Left radical 歹
                        ink = Mathf.Max(ink, QuadCalligraphy(p, new Vector2(0.39f, 0.82f), new Vector2(0.28f, 0.62f), new Vector2(0.14f, 0.42f), 0.031f, 0.021f, 0.005f, 2.4f));
                        ink = Mathf.Max(ink, QuadCalligraphy(p, new Vector2(0.29f, 0.65f), new Vector2(0.39f, 0.68f), new Vector2(0.47f, 0.66f), 0.021f, 0.017f, 0.026f, 3.7f));
                        ink = Mathf.Max(ink, QuadCalligraphy(p, new Vector2(0.46f, 0.66f), new Vector2(0.38f, 0.40f), new Vector2(0.18f, 0.14f), 0.029f, 0.020f, 0.004f, 4.9f));
                        ink = Mathf.Max(ink, QuadCalligraphy(p, new Vector2(0.24f, 0.53f), new Vector2(0.32f, 0.47f), new Vector2(0.38f, 0.39f), 0.016f, 0.023f, 0.010f, 6.2f));
                        // Right radical 匕
                        ink = Mathf.Max(ink, QuadCalligraphy(p, new Vector2(0.82f, 0.64f), new Vector2(0.71f, 0.56f), new Vector2(0.56f, 0.48f), 0.028f, 0.020f, 0.008f, 7.5f));
                        ink = Mathf.Max(ink, QuadCalligraphy(p, new Vector2(0.57f, 0.77f), new Vector2(0.54f, 0.46f), new Vector2(0.58f, 0.22f), 0.032f, 0.023f, 0.028f, 8.8f));
                        ink = Mathf.Max(ink, QuadCalligraphy(p, new Vector2(0.57f, 0.22f), new Vector2(0.72f, 0.19f), new Vector2(0.84f, 0.24f), 0.027f, 0.024f, 0.029f, 10.1f));
                        ink = Mathf.Max(ink, QuadCalligraphy(p, new Vector2(0.84f, 0.24f), new Vector2(0.86f, 0.31f), new Vector2(0.87f, 0.39f), 0.028f, 0.016f, 0.004f, 11.4f));
                        float poolD = Vector2.Distance(new Vector2((nx - 0.50f) * 1.05f, (ny - 0.50f) * 1.10f), Vector2.zero);
                        stainHalo = (1f - SmoothStep01(0.18f, 0.46f, poolD)) * (0.25f + 0.55f * asphaltGrain) * 0.36f;
                        float splat = 1f - SmoothStep01(0.008f, 0.020f, Vector2.Distance(p, new Vector2(0.17f, 0.23f)));
                        splat = Mathf.Max(splat, 1f - SmoothStep01(0.006f, 0.015f, Vector2.Distance(p, new Vector2(0.86f, 0.74f))));
                        splat = Mathf.Max(splat, 1f - SmoothStep01(0.007f, 0.016f, Vector2.Distance(p, new Vector2(0.46f, 0.13f))));
                        splat = Mathf.Max(splat, 1f - SmoothStep01(0.005f, 0.012f, Vector2.Distance(p, new Vector2(0.75f, 0.12f))));
                        ink = Mathf.Max(ink, splat * 0.68f);
                    }
                    else if (kind == 1)
                    {
                        // Frantic calligraphic 十七 ("17" — Nanaya's 17 pieces): curved brush strokes, dry tails, subtle seep.
                        ink = Mathf.Max(ink, QuadCalligraphy(p, new Vector2(0.10f, 0.52f), new Vector2(0.28f, 0.57f), new Vector2(0.46f, 0.56f), 0.031f, 0.021f, 0.029f, 1.5f));
                        ink = Mathf.Max(ink, QuadCalligraphy(p, new Vector2(0.28f, 0.84f), new Vector2(0.27f, 0.50f), new Vector2(0.26f, 0.15f), 0.034f, 0.023f, 0.004f, 3.2f));
                        ink = Mathf.Max(ink, QuadCalligraphy(p, new Vector2(0.50f, 0.53f), new Vector2(0.70f, 0.61f), new Vector2(0.89f, 0.65f), 0.026f, 0.021f, 0.029f, 5.1f));
                        ink = Mathf.Max(ink, QuadCalligraphy(p, new Vector2(0.66f, 0.80f), new Vector2(0.63f, 0.48f), new Vector2(0.66f, 0.24f), 0.030f, 0.022f, 0.026f, 6.8f));
                        ink = Mathf.Max(ink, QuadCalligraphy(p, new Vector2(0.66f, 0.24f), new Vector2(0.78f, 0.21f), new Vector2(0.88f, 0.25f), 0.026f, 0.023f, 0.027f, 8.4f));
                        ink = Mathf.Max(ink, QuadCalligraphy(p, new Vector2(0.88f, 0.25f), new Vector2(0.90f, 0.33f), new Vector2(0.91f, 0.41f), 0.026f, 0.015f, 0.004f, 9.7f));
                        float poolD = Vector2.Distance(new Vector2((nx - 0.50f) * 0.92f, (ny - 0.50f) * 1.18f), Vector2.zero);
                        stainHalo = (1f - SmoothStep01(0.16f, 0.46f, poolD)) * (0.22f + 0.55f * asphaltGrain) * 0.32f;
                    }
                    else if (kind == 2)
                    {
                        // Organic dried-blood crime-scene smear & 3 razor-thin sweeping curved knife arcs (NO "#" hashtag grid!).
                        // Irregular dried blood pool off-center with coagulated ragged edge
                        float poolD = Vector2.Distance(new Vector2((nx - 0.44f) * 1.15f, (ny - 0.48f) * 1.35f), Vector2.zero);
                        float ragged = (asphaltGrain - 0.5f) * 0.18f + (finePores - 0.5f) * 0.05f;
                        stainHalo = (1f - SmoothStep01(0.10f + ragged, 0.34f + ragged, poolD)) * 0.72f;
                        // Secondary smeared drag trail
                        float smear = QuadCalligraphy(p, new Vector2(0.42f, 0.46f), new Vector2(0.62f, 0.54f), new Vector2(0.84f, 0.66f), 0.075f, 0.048f, 0.012f, 4.4f);
                        stainHalo = Mathf.Max(stainHalo, smear * 0.48f);
                        // Three sweeping curved razor-sharp blade incisions slicing across the dried blood
                        ink = Mathf.Max(ink, QuadCalligraphy(p, new Vector2(0.08f, 0.24f), new Vector2(0.46f, 0.52f), new Vector2(0.90f, 0.74f), 0.003f, 0.013f, 0.002f, 1.3f));
                        ink = Mathf.Max(ink, QuadCalligraphy(p, new Vector2(0.14f, 0.16f), new Vector2(0.52f, 0.39f), new Vector2(0.86f, 0.58f), 0.002f, 0.009f, 0.002f, 5.7f));
                        ink = Mathf.Max(ink, QuadCalligraphy(p, new Vector2(0.28f, 0.80f), new Vector2(0.48f, 0.50f), new Vector2(0.66f, 0.18f), 0.002f, 0.010f, 0.002f, 9.2f));
                        // Fine directional blood-spray droplets along the blade exit
                        float d1 = 1f - SmoothStep01(0.006f, 0.015f, Vector2.Distance(p, new Vector2(0.76f, 0.76f)));
                        float d2 = 1f - SmoothStep01(0.005f, 0.013f, Vector2.Distance(p, new Vector2(0.82f, 0.69f)));
                        float d3 = 1f - SmoothStep01(0.008f, 0.018f, Vector2.Distance(p, new Vector2(0.22f, 0.36f)));
                        float d4 = 1f - SmoothStep01(0.005f, 0.011f, Vector2.Distance(p, new Vector2(0.64f, 0.28f)));
                        ink = Mathf.Max(ink, Mathf.Max(Mathf.Max(d1, d2), Mathf.Max(d3, d4)) * 0.75f);
                    }
                    else
                    {
                        // Unmistakable elongated streetlight shadow of a standing human figure holding a knife.
                        // Radii compensate for the 1.65x Y-stretch of the shadow quad so the head stays round & human (never an arrowhead!).
                        float head = 1f - SmoothStep01(0.068f, 0.096f, Vector2.Distance(new Vector2((nx - 0.49f) * 0.92f, (ny - 0.875f) * 1.58f), Vector2.zero));
                        float neck = BrushStroke(p, new Vector2(0.49f, 0.815f), new Vector2(0.49f, 0.765f), 0.028f, 0.036f, 0.020f);
                        // Rounded shoulder yoke + tapered torso (distinct armpit gaps keep it 100% humanoid)
                        float yoke = 1f - SmoothStep01(0.115f, 0.165f, Vector2.Distance(new Vector2((nx - 0.49f) * 0.95f, (ny - 0.725f) * 3.10f), Vector2.zero));
                        float torso = BrushStroke(p, new Vector2(0.49f, 0.715f), new Vector2(0.49f, 0.445f), 0.108f, 0.082f, 0.030f);
                        float legL = BrushStroke(p, new Vector2(0.435f, 0.455f), new Vector2(0.405f, 0.06f), 0.044f, 0.034f, 0.028f);
                        float legR = BrushStroke(p, new Vector2(0.545f, 0.455f), new Vector2(0.585f, 0.06f), 0.044f, 0.034f, 0.028f);
                        // Left arm hanging loosely away from ribs; right arm slightly raised with downward blade
                        float armL = BrushStroke(p, new Vector2(0.345f, 0.715f), new Vector2(0.285f, 0.44f), 0.030f, 0.024f, 0.024f);
                        float armR = BrushStroke(p, new Vector2(0.635f, 0.715f), new Vector2(0.745f, 0.55f), 0.030f, 0.024f, 0.024f);
                        float blade = BrushStroke(p, new Vector2(0.745f, 0.55f), new Vector2(0.895f, 0.46f), 0.012f, 0.002f, 0.012f);
                        ink = Mathf.Clamp01(Mathf.Max(
                            Mathf.Max(Mathf.Max(head, neck), Mathf.Max(yoke, torso)),
                            Mathf.Max(Mathf.Max(legL, legR), Mathf.Max(Mathf.Max(armL, armR), blade))));
                        ink *= Mathf.Lerp(0.92f, 0.56f, ny) * (0.86f + 0.14f * asphaltGrain);
                    }

                    if (kind == 3)
                    {
                        byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(ink) * 255f);
                        px[y * size + x] = new Color32(255, 255, 255, a);
                        continue;
                    }

                    // Asphalt tooth breakup: paving texture shows naturally through dried/wet dark blood!
                    float tooth = 0.62f + 0.46f * asphaltGrain * (0.75f + 0.25f * finePores);
                    float strokeAlpha = Mathf.Clamp01(ink * tooth);
                    float totalAlpha = Mathf.Clamp01(Mathf.Max(strokeAlpha, stainHalo * tooth));
                    // Natural edge vignette so texture borders never hard-clip
                    float edgeMask = SmoothStep01(0.01f, 0.07f, Mathf.Min(Mathf.Min(nx, 1f - nx), Mathf.Min(ny, 1f - ny)));
                    totalAlpha *= edgeMask;

                    // Authentic dried-venous-blood palette:
                    // deep coagulated maroon-black inside pooled strokes + rich dark blood-crimson mid-body + damp crimson edge sheen.
                    float coag = SmoothStep01(0.48f, 0.94f, strokeAlpha);
                    float edgeWet = strokeAlpha * (1f - coag);
                    float rf = Mathf.Lerp(126f, 74f, coag) + edgeWet * 118f;
                    float gf = Mathf.Lerp(10f, 4f, coag) + edgeWet * 12f;
                    float bf = Mathf.Lerp(16f, 8f, coag) + edgeWet * 18f;
                    if (kind == 2 && strokeAlpha > 0.35f)
                    {
                        // Razor-thin freshly cut crimson seam inside the 3 knife gouges
                        rf = Mathf.Lerp(rf, 168f, strokeAlpha * 0.65f);
                        gf = Mathf.Lerp(gf, 14f, strokeAlpha * 0.65f);
                        bf = Mathf.Lerp(bf, 22f, strokeAlpha * 0.65f);
                    }
                    px[y * size + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(rf), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(gf), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(bf), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(totalAlpha * 255f), 0, 255));
                }
            }

            tex.SetPixels32(px);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        static void EnsureFootprintAssets()
        {
            HookReloadCleanup();
            if (sharedFootprintTex == null)
            {
                const int w = 32, h = 48;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
                {
                    name = "TohnoSchizoFootprintTex",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.DontSave,
                };
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                {
                    float ny = (y + 0.5f) / h; // 0 = heel, 1 = toes
                    for (int x = 0; x < w; x++)
                    {
                        float nx = (x + 0.5f) / w * 2f - 1f;
                        // Bare sole silhouette: oval heel + narrowed arch + wider forefoot + 4 subtle toe blobs.
                        float heel = 1f - Mathf.Clamp01(Vector2.Distance(new Vector2(nx * 1.45f, (ny - 0.22f) * 3.2f), Vector2.zero));
                        float ball = 1f - Mathf.Clamp01(Vector2.Distance(new Vector2((nx - 0.04f) * 1.15f, (ny - 0.62f) * 2.8f), Vector2.zero));
                        float arch = 1f - Mathf.Clamp01(Vector2.Distance(new Vector2((nx + 0.14f) * 1.65f, (ny - 0.42f) * 3.0f), Vector2.zero));
                        float toes = 0f;
                        for (int t = 0; t < 4; t++)
                        {
                            float tx = -0.34f + t * 0.24f;
                            float ty = 0.85f - Mathf.Abs(t - 1.2f) * 0.03f;
                            float tr = t == 0 ? 0.14f : 0.10f;
                            float td = Vector2.Distance(new Vector2(nx, ny), new Vector2(tx, ty)) / tr;
                            toes = Mathf.Max(toes, 1f - Mathf.Clamp01(td));
                        }
                        float sole = Mathf.Clamp01(Mathf.Max(Mathf.Max(heel, ball), Mathf.Max(arch * 0.72f, toes)));
                        float a = SmoothStep01(0.18f, 0.62f, sole);
                        byte ab = (byte)Mathf.RoundToInt(a * 255f);
                        px[y * w + x] = new Color32(255, 255, 255, ab);
                    }
                }
                tex.SetPixels32(px);
                tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
                sharedFootprintTex = tex;
            }

            if (sharedQuadMesh == null)
            {
                var m = new Mesh { name = "TohnoSchizoFootprintQuad", hideFlags = HideFlags.DontSave };
                m.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3(0.5f, -0.5f, 0f),
                    new Vector3(0.5f, 0.5f, 0f),
                    new Vector3(-0.5f, 0.5f, 0f),
                };
                m.uv = new[]
                {
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(1f, 1f),
                    new Vector2(0f, 1f),
                };
                m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                m.RecalculateNormals();
                sharedQuadMesh = m;
            }

            if (sharedFootprintMat == null)
            {
                // Sprites/Default guarantees clean SrcAlpha OneMinusSrcAlpha blending with _Color & _MainTex (no URP opaque keyword fallback).
                var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (shader != null)
                {
                    var mat = new Material(shader) { name = "TohnoSchizoFootprintMat", hideFlags = HideFlags.DontSave };
                    mat.mainTexture = sharedFootprintTex;
                    mat.renderQueue = (int)RenderQueue.Transparent + 5;
                    sharedFootprintMat = mat;
                }
            }
        }

        static void EnsureBeaconAssets()
        {
            if (sharedConeMesh == null)
            {
                const int segs = 24;
                var verts = new Vector3[segs * 2];
                var colors = new Color[segs * 2];
                var tris = new int[segs * 6];
                for (int i = 0; i < segs; i++)
                {
                    float a = (i / (float)segs) * Mathf.PI * 2f;
                    float c = Mathf.Cos(a), s = Mathf.Sin(a);
                    verts[i * 2] = new Vector3(c * 0.96f, 0f, s * 0.96f);
                    verts[i * 2 + 1] = new Vector3(c * 0.12f, 1f, s * 0.12f);
                    colors[i * 2] = new Color(1f, 1f, 1f, 0.04f);
                    colors[i * 2 + 1] = new Color(1f, 1f, 1f, 0.85f);
                    int n = (i + 1) % segs;
                    int t = i * 6;
                    tris[t] = i * 2; tris[t + 1] = n * 2 + 1; tris[t + 2] = n * 2;
                    tris[t + 3] = i * 2; tris[t + 4] = i * 2 + 1; tris[t + 5] = n * 2 + 1;
                }
                var m = new Mesh { name = "TohnoSchizoLampCone", hideFlags = HideFlags.DontSave };
                m.vertices = verts;
                m.colors = colors;
                m.triangles = tris;
                m.RecalculateNormals();
                sharedConeMesh = m;
            }

            if (sharedBeaconMat == null)
            {
                var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (shader != null)
                {
                    var mat = new Material(shader) { name = "TohnoSchizoLampBeaconMat", hideFlags = HideFlags.DontSave };
                    mat.renderQueue = (int)RenderQueue.Transparent + 12;
                    sharedBeaconMat = mat;
                }
            }
        }

        static AudioClip EnsureChurchBellClip()
        {
            if (sharedBellClip != null) return sharedBellClip;
            const int sr = 22050;
            const int n = (int)(sr * 1.9f);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 2.1f) * Mathf.Clamp01(t / 0.012f);
                float sig = Mathf.Sin(t * 2f * Mathf.PI * 196f) * 0.55f
                    + Mathf.Sin(t * 2f * Mathf.PI * 392f) * 0.28f * Mathf.Exp(-t * 1.2f)
                    + Mathf.Sin(t * 2f * Mathf.PI * 524f) * 0.14f * Mathf.Exp(-t * 2.6f);
                data[i] = Mathf.Clamp(sig * env * 0.65f, -1f, 1f);
            }
            var clip = AudioClip.Create("TohnoSchizoChurchBell", n, 1, sr, false);
            clip.hideFlags = HideFlags.DontSave;
            clip.SetData(data, 0);
            sharedBellClip = clip;
            return clip;
        }

        static AudioClip EnsureSchoolChimeClip()
        {
            if (sharedChimeClip != null) return sharedChimeClip;
            const int sr = 22050;
            const int n = (int)(sr * 1.4f);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float f = t < 0.65f ? 523.25f : 440f;
                float lt = t < 0.65f ? t : (t - 0.65f);
                float env = Mathf.Exp(-lt * 4.2f) * Mathf.Clamp01(lt / 0.01f);
                float sig = Mathf.Sin(lt * 2f * Mathf.PI * f) * 0.62f + Mathf.Sin(lt * 2f * Mathf.PI * f * 2f) * 0.22f;
                data[i] = Mathf.Clamp(sig * env * 0.52f, -1f, 1f);
            }
            var clip = AudioClip.Create("TohnoSchizoSchoolChime", n, 1, sr, false);
            clip.hideFlags = HideFlags.DontSave;
            clip.SetData(data, 0);
            sharedChimeClip = clip;
            return clip;
        }

        static AudioClip EnsureRelayClickClip()
        {
            if (sharedRelayClickClip != null) return sharedRelayClickClip;
            const int sr = 22050;
            const int n = (int)(sr * 0.11f);
            var data = new float[n];
            uint s = 0x51A7F3C1u;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                s = s * 1664525u + 1013904223u;
                float noise = ((s & 0xFFFFu) / 32768f) - 1f;
                float click = Mathf.Exp(-t * 58f) * (noise * 0.65f + Mathf.Sin(t * 2f * Mathf.PI * 1450f) * 0.35f);
                float thud = Mathf.Exp(-t * 28f) * Mathf.Sin(t * 2f * Mathf.PI * 165f) * 0.55f;
                data[i] = Mathf.Clamp((click + thud) * 0.85f, -1f, 1f);
            }
            var clip = AudioClip.Create("TohnoSchizoRelayClick", n, 1, sr, false);
            clip.hideFlags = HideFlags.DontSave;
            clip.SetData(data, 0);
            sharedRelayClickClip = clip;
            return clip;
        }

        void PlayClipAt(AudioClip clip, Vector3 worldPos, float volume, float pitch)
        {
            if (clip == null) return;
            if (audioSrc == null)
            {
                audioGo = new GameObject("TohnoSchizoDistrictAudio") { hideFlags = HideFlags.DontSave };
                audioSrc = audioGo.AddComponent<AudioSource>();
                audioSrc.spatialBlend = 0.85f;
                audioSrc.rolloffMode = AudioRolloffMode.Linear;
                audioSrc.minDistance = 4f;
                audioSrc.maxDistance = 28f;
                audioSrc.playOnAwake = false;
                audioSrc.priority = 76;
            }
            audioGo.transform.position = worldPos;
            audioSrc.pitch = Mathf.Clamp(pitch, 0.5f, 1.6f);
            audioSrc.PlayOneShot(clip, Mathf.Clamp01(volume) * GameSettings.Current.MasterVolume * GameSettings.Current.SfxVolume);
        }

        float NextHash01()
        {
            unchecked
            {
                uint x = (uint)(++rngStep) * 747796405u + 2891336453u;
                x = ((x >> ((int)((x >> 28) + 4))) ^ x) * 277803737u;
                x = (x >> 22) ^ x;
                return (x & 0xFFFFu) / 65535f;
            }
        }

        public void Reset(bool destroyImmediate)
        {
            HideBlackoutBeacon();
            if (audioSrc != null) audioSrc.Stop();
            StepFootprints(0f, clearAll: true);
            StepStreetOmens(null, Vector3.zero, Quaternion.identity, 0, busyInCombat: false, glassesOff: false, udt: 0f, clearAll: true);
            lastDistrictRound = -1;
            visitedDistrictMask = 0;
            currentDistrict = FuyukiDistrict.None;
            districtStayTimer = 0f;
            districtCooldown = 4f;
            alleyTrailCooldown = 8f;
            streetOmenSpawnTimer = 0.6f;
            hasLastOwnStepPos = false;
            if (destroyImmediate)
            {
                for (int i = 0; i < MaxFootprints; i++)
                {
                    if (footprints[i]?.Go != null)
                        ViewRuntimeUtils.DestroySafe(ref footprints[i].Go);
                    footprints[i] = null;
                }
                for (int i = 0; i < MaxStreetOmens; i++)
                {
                    if (streetOmens[i]?.Go != null)
                        ViewRuntimeUtils.DestroySafe(ref streetOmens[i].Go);
                    streetOmens[i] = null;
                }
                ViewRuntimeUtils.DestroySafe(ref footprintsRoot);
                ViewRuntimeUtils.DestroySafe(ref streetOmensRoot);
                ViewRuntimeUtils.DestroySafe(ref blackoutRoot);
                blackoutConeRenderer = null;
                blackoutSafeLight = null;
                ViewRuntimeUtils.DestroySafe(ref audioGo);
                audioSrc = null;
            }
        }
    }
}
