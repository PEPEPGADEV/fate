using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const float HitFlashDuration = 0.12f;
        static readonly int IdRingBaseColor = Shader.PropertyToID("_BaseColor");

        sealed class RingColorComparer : IEqualityComparer<Color32>
        {
            public static readonly RingColorComparer Instance = new RingColorComparer();
            public bool Equals(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;
            public int GetHashCode(Color32 c) => (c.r << 24) | (c.g << 16) | (c.b << 8) | c.a;
        }

        readonly List<HoverOutlineRenderFeature.StatusDrawEntry> statusDrawList =
            new List<HoverOutlineRenderFeature.StatusDrawEntry>(8);
        readonly Dictionary<Color32, Material> ringMaterials =
            new Dictionary<Color32, Material>(RingColorComparer.Instance);
        Mesh selectionRingMesh;
        Material selectionRingMaterial;

        Mesh GetSelectionRingMesh()
        {
            if (selectionRingMesh != null) return selectionRingMesh;
            selectionRingMesh = new Mesh { name = "SelectionRingQuad" };
            selectionRingMesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3(-0.5f, 0f,  0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
            };
            selectionRingMesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f),
            };
            selectionRingMesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            selectionRingMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            selectionRingMesh.RecalculateBounds();
            return selectionRingMesh;
        }

        Material GetSelectionRingMaterial()
        {
            if (selectionRingMaterial != null) return selectionRingMaterial;
            var shader = Resources.Load<Shader>("SelectionRing");
            if (shader == null) shader = Shader.Find("Fbt/SelectionRing");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            selectionRingMaterial = new Material(shader) { name = "SelectionRing" };
            return selectionRingMaterial;
        }

        Material GetRingMaterial(Color32 color)
        {
            if (ringMaterials.TryGetValue(color, out var mat) && mat != null) return mat;
            mat = new Material(GetSelectionRingMaterial())
            {
                name = $"SelectionRing_{color.r:X2}{color.g:X2}{color.b:X2}{color.a:X2}",
            };
            mat.SetColor(IdRingBaseColor, color);
            ringMaterials[color] = mat;
            return mat;
        }

        void DisposeSelectionRing()
        {
            foreach (var mat in ringMaterials.Values)
                if (mat != null) Destroy(mat);
            ringMaterials.Clear();
            if (selectionRingMaterial != null) { Destroy(selectionRingMaterial); selectionRingMaterial = null; }
            if (selectionRingMesh != null) { Destroy(selectionRingMesh); selectionRingMesh = null; }
        }

        static void PlaceSelectionRing(Entry e, Unit unit, Vector3 groundPos, bool parentChanged = false)
        {
            float diameter = unit.Kind == UnitKind.Ward
                || unit.Loadout == Loadouts.StrashilkaMine
                || (unit.Kind == UnitKind.Master && unit.MasterIsLenCat) ? 0.88f
                : unit.Kind == UnitKind.Master ? 1.12f
                : RingDiameter;
            bool sameGround = (groundPos - e.LastRingGroundPos).sqrMagnitude < 1e-6f && diameter == e.LastRingDiameter;
            if (sameGround && !parentChanged) return;

            var rt = e.Ring.transform;
            if (!sameGround)
            {
                float r = diameter * 0.44f;
                float hL = WorldScale.GroundY(groundPos.x - r, groundPos.z);
                float hR = WorldScale.GroundY(groundPos.x + r, groundPos.z);
                float hD = WorldScale.GroundY(groundPos.x, groundPos.z - r);
                float hU = WorldScale.GroundY(groundPos.x, groundPos.z + r);
                float maxSlope = r * 0.8f;
                var normal = new Vector3(
                    Mathf.Clamp(hL - hR, -maxSlope, maxSlope),
                    2f * r,
                    Mathf.Clamp(hD - hU, -maxSlope, maxSlope)).normalized;
                e.LastRingGroundPos = groundPos;
                e.LastRingY = Mathf.Max(groundPos.y, 0.25f * (hL + hR + hD + hU)) + 0.045f;
                e.LastRingRotation = Quaternion.FromToRotation(Vector3.up, normal);
                if (diameter != e.LastRingDiameter)
                {
                    e.LastRingDiameter = diameter;
                    rt.localScale = new Vector3(diameter, 1f, diameter);
                }
            }
            rt.SetPositionAndRotation(new Vector3(groundPos.x, e.LastRingY, groundPos.z), e.LastRingRotation);
        }

        bool HasActiveBoneEffects(Entry e, int entryIndex)
        {
            if (e.LoadoutView is IkkiLoadoutView ik
                && ((ik.BoostDashSword != null && ik.BoostDashSword.IsAlive)
                    || (ik.IkkiFCastHand != null && ik.IkkiFCastHand.IsAlive)
                    || (ik.IkkiBoostLeftHand != null && ik.IkkiBoostLeftHand.IsAlive)
                    || (ik.IkkiBoostRightHand != null && ik.IkkiBoostRightHand.IsAlive)))
                return true;
            for (int i = 0; i < timedEffects.Count; i++)
            {
                var fx = timedEffects[i];
                if (fx.Effect.IsAlive && fx.Attachment != null
                    && (fx.TargetId == entryIndex || fx.Attachment.IsChildOf(e.Transform)))
                    return true;
            }
            return false;
        }

        void BeginStatusFxFrame() => statusDrawList.Clear();

        void CommitStatusFxFrame() => HoverOutlineRenderFeature.SetStatusEntries(statusDrawList);

        static void SyncStatusSeen(Entry e, Unit unit, bool resetActive)
        {
            e.SeenDamagedTick = unit.LastDamagedTick;
            if (resetActive) e.HitFlashRemaining = 0f;
        }

        void CollectUnitStatusFx(Entry e, Unit unit, bool hidden, bool downedMaster, bool worldPaused)
        {
            if (!worldPaused)
                e.HitFlashRemaining = Mathf.Max(0f, e.HitFlashRemaining - Time.unscaledDeltaTime);

            if ((unit.LastDamagedTick < 0 && e.SeenDamagedTick >= 0) || e.SeenDamagedTick - unit.LastDamagedTick > 30)
                e.SeenDamagedTick = unit.LastDamagedTick;

            if (unit.LastDamagedTick > e.SeenDamagedTick)
            {
                e.SeenDamagedTick = unit.LastDamagedTick;
                if (!hidden && !e.MeshHidden) e.HitFlashRemaining = HitFlashDuration;
            }

            UpdateStunFx(e, unit, hidden, downedMaster);

            if (hidden || e.MeshHidden || !unit.IsAlive || downedMaster || e.Renderers == null || e.Renderers.Length == 0)
                return;

            bool hasBase = false;
            Color baseFill = Color.clear;
            Color baseRim = Color.clear;
            float baseRimPower = 2.0f;

            if (unit.IsComboProtected || unit.IsProtected || unit.IsAntiStunned)
            {
                hasBase = true;
                baseFill = new Color(1f, 0.86f, 0.35f, 0.14f);
                baseRim = new Color(1f, 0.88f, 0.38f, 0.78f);
                baseRimPower = 2.4f;
            }
            else if (unit.IsSilenced)
            {
                hasBase = true;
                baseFill = new Color(0.92f, 0.36f, 0.68f, 0f);
                baseRim = new Color(0.92f, 0.36f, 0.68f, 0.65f);
                baseRimPower = 2.2f;
            }
            else if (unit.IsInvisible)
            {
                hasBase = true;
                baseFill = new Color(0.22f, 0.52f, 0.85f, 0.18f);
                baseRim = new Color(0.45f, 0.85f, 1f, 0.82f);
                baseRimPower = 2.0f;
            }

            if (e.HitFlashRemaining > 0f)
            {
                float t = Mathf.Clamp01(e.HitFlashRemaining / HitFlashDuration);
                var flashFill = new Color(1f, 0.97f, 0.90f, 0.65f * t);
                var flashRim = new Color(1f, 1f, 1f, 0.85f * t);
                statusDrawList.Add(new HoverOutlineRenderFeature.StatusDrawEntry
                {
                    Renderers = e.Renderers,
                    Skip = e.Ring,
                    Fill = hasBase ? Color.Lerp(baseFill, new Color(1f, 0.97f, 0.90f, 0.65f), t) : flashFill,
                    Rim = hasBase ? Color.Lerp(baseRim, new Color(1f, 1f, 1f, 0.85f), t) : flashRim,
                    RimPower = hasBase ? Mathf.Lerp(baseRimPower, 2.0f, t) : 2.0f,
                });
                return;
            }

            if (hasBase)
            {
                statusDrawList.Add(new HoverOutlineRenderFeature.StatusDrawEntry
                {
                    Renderers = e.Renderers,
                    Skip = e.Ring,
                    Fill = baseFill,
                    Rim = baseRim,
                    RimPower = baseRimPower,
                });
            }
        }

        static void UpdateStunFx(Entry e, Unit unit, bool hidden, bool downedMaster)
        {
            bool stunned = !hidden && !e.MeshHidden && unit.IsAlive && !downedMaster && unit.IsStunned;
            var overhead = e.Transform.position + Vector3.up * (e.HeadHeight - 0.35f);
            SyncLoopEffect(ref e.StunFx, stunned, AbilityVisual.StunEffect, unit.Id, overhead, Quaternion.identity,
                destroyOnEnd: hidden || e.MeshHidden || !unit.IsAlive || downedMaster);
        }

        void CleanupEntry(Entry e, int id, bool dropTimed)
        {
            e.CurrentUnit = null;
            if (e.Audio != null) e.Audio.Stop();
            e.LoadoutView?.Cleanup(this, e, id, dropTimed);
            e.TGhostRemaining = 0;
            e.TStage = HeavySlashStage.None;
            e.BoostFx?.Destroy(); e.BoostFx = null;
            e.KiritsuguMark?.Destroy(); e.KiritsuguMark = null;
            e.StunFx?.Destroy(); e.StunFx = null;
            e.GuardCharmFx?.Destroy(); e.GuardCharmFx = null;
            e.DanteClockFx?.Destroy(); e.DanteClockFx = null;
            e.StrashilkaBaitFx?.Destroy(); e.StrashilkaBaitFx = null;
            if (e.StrashilkaWaitAudio != null) e.StrashilkaWaitAudio.Stop();
            e.DanteClockActive = false;
            e.DanteTickCount = 0;
            if ((e.StealthDimmed || e.VanishFadeAlpha < 0.999f) && e.Renderers != null && block != null)
            {
                for (int i = 0; i < e.Renderers.Length; i++)
                {
                    var r = e.Renderers[i];
                    if (r == null || r == e.Ring) continue;
                    r.GetPropertyBlock(block);
                    block.SetColor("_BaseColor", Color.white);
                    r.SetPropertyBlock(block);
                }
            }
            e.VanishFadeAlpha = 1f;
            e.StealthDimmed = false;
            e.HitFlashRemaining = 0f;
            e.ActionRemaining = 0f;
            e.ActionBaseRate = 1f;
            e.PlayOutRate = -1f;
            if (dropTimed)
            {
                HideIkkiAfterimagesFor(id);
                for (int i = follows.Count - 1; i >= 0; i--)
                    if (follows[i].at == e.Transform) { follows[i].effect?.Destroy(); follows.RemoveAt(i); }
                for (int i = timedEffects.Count - 1; i >= 0; i--)
                    if (timedEffects[i].TargetId == id || (timedEffects[i].Attachment != null && e.Transform != null && timedEffects[i].Attachment.IsChildOf(e.Transform)))
                    {
                        timedEffects[i].Effect.Destroy();
                        timedEffects.RemoveAt(i);
                    }
            }
        }

        void Bind(ClientPrediction client)
        {
            if (client == boundClient && (client?.OwnUnitId ?? -1) == boundUnitId) return;
            if (client != null && client == boundClient && boundUnitId >= 0) { SwitchControlledHero(client); return; }
            boundClient = client;
            boundUnitId = client?.OwnUnitId ?? -1;
            HoverOutlineRenderFeature.ClearStatusEntries();
            VfxPlayer.ClearBoundEffects();
            smoothing.Clear();
            FollowCamera.ClearShake();
            foreach (var source in lightningPool) if (source != null) source.Stop();
            foreach (var v in ownProjectiles.Values) v.Effect?.Destroy();
            foreach (var v in remoteProjectiles.Values) v.Effect?.Destroy();
            ownProjectiles.Clear();
            remoteProjectiles.Clear();
            foreach (var f in follows) f.effect?.Destroy();
            follows.Clear();
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                e.Resync = true;
                e.WasUsingPredicted = false;
                e.WasPairedWithOwn = false;
                e.PredictedUntilTick = -1;
                CleanupEntry(e, i, dropTimed: false);
            }
            foreach (var fx in timedEffects) fx.Effect.Destroy();
            timedEffects.Clear();
            pendingFFHits.Clear();
            GameHud.ClearScreenFlash();
            HideAllIkkiAfterimages();
        }

        static IUnitLoadoutView CreateLoadoutView(string loadout) => loadout switch
        {
            Loadouts.Ikki => new IkkiLoadoutView(),
            Loadouts.Zenitsu => new ZenitsuLoadoutView(),
            Loadouts.Kiritsugu or Loadouts.Rin or Loadouts.Ilyasviel or Loadouts.Len or Loadouts.HeraclesSummon => new MasterLoadoutView(),
            _ => null,
        };

        Entry Create(int id, string loadout, GameObject modelPrefab)
        {
            var prefab = modelPrefab != null ? modelPrefab : unitModel;
            var go = Instantiate(prefab, transform);
            go.name = $"Unit {id}";
            var bg = go.AddComponent<Bodygroups>();
            var anim = go.GetComponent<Animation>();
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            bg.Init(renderers);
            if (anim != null && anim.clip != null) bg.ApplyAt(anim.clip, 0f);

            var ring = new GameObject("Ring");
            ring.transform.SetParent(go.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.045f, 0f);
            ring.transform.localScale = new Vector3(RingDiameter, 1f, RingDiameter);
            ring.AddComponent<MeshFilter>().sharedMesh = GetSelectionRingMesh();
            var ringRenderer = ring.AddComponent<MeshRenderer>();
            ringRenderer.sharedMaterial = GetSelectionRingMaterial();
            ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ringRenderer.receiveShadows = false;

            var loadoutView = CreateLoadoutView(loadout);
            var entry = new Entry
            {
                Loadout = loadout,
                LoadoutView = loadoutView,
                ModelPrefab = prefab,
                Transform = go.transform,
                Animation = anim,
                Bodygroups = bg,
                Fades = go.GetComponent<ClipFades>(),
                Ring = ringRenderer,
                Renderers = renderers,
                Resync = true,
            };
            float baseY = go.transform.position.y;
            float maxTop = baseY + 1.65f;
            for (int r = 0; r < renderers.Length; r++)
            {
                if (renderers[r] == null || renderers[r] == ringRenderer || !renderers[r].enabled) continue;
                var b = renderers[r].bounds;
                if (b.size.sqrMagnitude > 0.001f && b.size.y <= 5f)
                    maxTop = Mathf.Max(maxTop, b.max.y);
            }
            if (maxTop <= baseY + 1.66f)
            {
                foreach (var bt in go.GetComponentsInChildren<Transform>(true))
                {
                    float by = bt.position.y;
                    if (by > baseY && by - baseY <= 4f) maxTop = Mathf.Max(maxTop, by + 0.15f);
                }
            }
            entry.HeadHeight = Mathf.Clamp(maxTop - baseY + 0.35f, 1.9f, 3.1f);
            if (entry.ModelPrefab != null) _ = VfxLibrary.ModelOf(entry.ModelPrefab).Geometry;
            if (precachedLoadouts.Add("__items")) VfxPlayer.Precache(ItemVisual.Effects);
            if (precachedLoadouts.Add(loadout ?? ""))
            {
                VfxPlayer.Precache(HeroVisual.For(loadout).Effects);
                if (loadout == Loadouts.Ikki) VfxPlayer.PrecacheWc3Texture("textures/ribbonblur1");
                if (loadout == Loadouts.Zenitsu) PrewarmZenitsuCombo();
            }
            if (anim != null) anim.cullingType = AnimationCullingType.AlwaysAnimate;
            var audioGo = new GameObject("Audio");
            audioGo.transform.SetParent(go.transform, false);
            entry.Audio = AddAudioSource(audioGo, spatial: true);
            var lowPass = audioGo.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = 22000f;
            lowPass.lowpassResonanceQ = 1.15f;
            lowPass.enabled = false;
            entry.AudioLowPass = lowPass;

            var ik = loadoutView as IkkiLoadoutView;
            var zk = loadoutView as ZenitsuLoadoutView;
            var mv = loadoutView as MasterLoadoutView;
            foreach (var at in go.GetComponentsInChildren<Transform>(true))
            {
                if (at.name == "attach_hitloc") entry.HitLocation = at;
                if (ik != null)
                {
                    if (at.name == "attach_sword") ik.Sword = at;
                    if (at.name == "attach_sword1") ik.SwordTip = at;
                    if (at.name == "bone_016" || (at.name == "bone_010" && ik.RightHand == null)) ik.RightHand = at;
                    if (at.name == "bone_025" || (at.name == "bone_020" && ik.LeftHand == null)) ik.LeftHand = at;
                }
                else if (zk != null)
                {
                    if (at.name == "attach_breath") zk.Breath = at;
                }
                else if (mv != null)
                {
                    if (at.name == "attach_gun") mv.Gun = at;
                    if (at.name == "attach_hand_hit") mv.HandHit = at;
                }
            }
            return entry;
        }
    }
}
