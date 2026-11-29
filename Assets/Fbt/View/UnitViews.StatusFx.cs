using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const float HitFlashDuration = 0.12f;

        readonly List<HoverOutlineRenderFeature.StatusDrawEntry> statusDrawList =
            new List<HoverOutlineRenderFeature.StatusDrawEntry>(8);

        void BeginStatusFxFrame() => statusDrawList.Clear();

        void CommitStatusFxFrame() => HoverOutlineRenderFeature.SetStatusEntries(statusDrawList);

        static void SyncStatusSeen(Entry e, Unit unit, bool resetActive)
        {
            e.SeenDamagedTick = unit.LastDamagedTick;
            if (resetActive) e.HitFlashRemaining = 0f;
        }

        void CollectUnitStatusFx(Entry e, Unit unit, bool hidden, bool downedMaster)
        {
            e.HitFlashRemaining = Mathf.Max(0f, e.HitFlashRemaining - Time.unscaledDeltaTime);

            if ((unit.LastDamagedTick < 0 && e.SeenDamagedTick >= 0) || e.SeenDamagedTick - unit.LastDamagedTick > 30)
                e.SeenDamagedTick = unit.LastDamagedTick;

            if (unit.LastDamagedTick > e.SeenDamagedTick)
            {
                e.SeenDamagedTick = unit.LastDamagedTick;
                if (!hidden && !e.MeshHidden) e.HitFlashRemaining = HitFlashDuration;
            }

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
            else if (unit.IsStunned)
            {
                hasBase = true;
                baseFill = new Color(0.75f, 0.88f, 1f, 0.14f);
                baseRim = new Color(0.88f, 0.95f, 1f, 0.72f);
                baseRimPower = 2.2f;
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

        void CleanupEntry(Entry e, int id, bool dropTimed)
        {
            e.CurrentUnit = null;
            if (e.Audio != null) e.Audio.Stop();
            ClearPassive(e);
            ClearIkkiCombatBoost(e);
            e.TCastVortex?.Destroy(); e.TCastVortex = null; e.TGhostRemaining = 0;
            e.IkkiSwordRibbon?.Destroy(); e.IkkiSwordRibbon = null;
            ClearZenitsuEffect(e);
            e.BoostDashSword?.Destroy(); e.BoostDashSword = null;
            e.BoostFx?.Destroy(); e.BoostFx = null;
            e.IkkiComboRings?.Destroy(); e.IkkiComboRings = null;
            e.IkkiComboOverlay?.Destroy(); e.IkkiComboOverlay = null;
            e.SealQPreview?.Destroy(); e.SealQPreview = null;
            e.KiritsuguMark?.Destroy(); e.KiritsuguMark = null;
            e.IlyaCastFx?.Destroy(); e.IlyaCastFx = null;
            e.HeraclesAppearFx?.Destroy(); e.HeraclesAppearFx = null;
            e.HeraclesRoarFx?.Destroy(); e.HeraclesRoarFx = null;
            e.HeraclesChargeFx?.Destroy(); e.HeraclesChargeFx = null;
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
            e.KiritsuguHideRemaining = 0f;
            e.SeenRinAnimCycle = -1;
            e.IkkiComboCasting = false;
            if (e.IkkiComboMusicStarted)
            {
                if (e.ComboMusic != null) e.ComboMusic.Stop();
                e.IkkiComboMusicStarted = false;
            }
            e.ActionRemaining = 0f;
            e.ActionBaseRate = 1f;
            e.PlayOutRate = -1f;
            e.PlayingOut = false;
            if (dropTimed)
            {
                HideIkkiAfterimagesFor(id);
                for (int i = follows.Count - 1; i >= 0; i--)
                    if (follows[i].at == e.Transform) { follows[i].effect?.Destroy(); follows.RemoveAt(i); }
                for (int i = timedEffects.Count - 1; i >= 0; i--)
                    if (timedEffects[i].TargetId == id || (timedEffects[i].Attachment != null && timedEffects[i].Attachment.IsChildOf(e.Transform)))
                    {
                        timedEffects[i].Effect.Destroy();
                        timedEffects.RemoveAt(i);
                    }
            }
        }

        // A new connection starts a new world: drop state from the old one.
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
            // Created by ChatGPT/Codex: one-shots and effects cannot survive a disconnected or rebound world.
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

        // Created by ChatGPT/Codex: instantiate the asset for this loadout once per drawn unit.
        Entry Create(int id, string loadout, GameObject modelPrefab)
        {
            var prefab = modelPrefab != null ? modelPrefab : unitModel;
            var go = Instantiate(prefab, transform);
            go.name = $"Unit {id}";
            var bg = go.AddComponent<Bodygroups>();
            var anim = go.GetComponent<Animation>();
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            bg.Init(renderers);
            if (anim?.clip != null) bg.ApplyAt(anim.clip, 0f);

            // Ground ring: team and state at a glance (own, enemy, stunned, dead).
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Ring";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(go.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            ring.transform.localScale = new Vector3(RingDiameter, 0.005f, RingDiameter);
            var ringRenderer = ring.GetComponent<Renderer>();
            ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Casts from before this client joined are not replayed: Resync marks them seen from the world it is drawn from.
            var entry = new Entry
            {
                Loadout = loadout,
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
                // Ignore Blender 100x-scaled rootBone SMR world bounds (e.g. rin2.fbx, iliya.fbx) and fall back to skeleton height.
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
            if (precachedLoadouts.Add(loadout ?? ""))
            {
                VfxPlayer.Precache(HeroVisual.For(loadout).Effects);
                if (loadout == Loadouts.Ikki) VfxPlayer.PrecacheWc3Texture("textures/ribbonblur1");
                if (loadout == Loadouts.Zenitsu) PrewarmZenitsuCombo();
            }
            // Created by ChatGPT/Codex: hidden dash/flight meshes still need an evaluated skeleton for particle attachments.
            if (anim != null) anim.cullingType = AnimationCullingType.AlwaysAnimate;
            // Created by ChatGPT/Codex: keep 3D cues + bullet-time low-pass isolated from 2D combo music on the root.
            var audioGo = new GameObject("Audio");
            audioGo.transform.SetParent(go.transform, false);
            var audio = audioGo.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.dopplerLevel = 0f;
            audio.rolloffMode = AudioRolloffMode.Linear;
            audio.minDistance = 12f;
            audio.maxDistance = 95f;
            var lowPass = audioGo.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = 22000f;
            lowPass.lowpassResonanceQ = 1.15f;
            lowPass.enabled = false;
            entry.Audio = audio;
            entry.AudioLowPass = lowPass;
            // Created by ChatGPT/Codex: these named attachments are imported from the hero's vmdl.
            foreach (var at in go.GetComponentsInChildren<Transform>(true))
            {
                if (at.name == "attach_sword") entry.Sword = at;
                // Created by ChatGPT/Codex: F-F attaches to the sword tip; T uses attach_sword.
                if (at.name == "attach_sword1") entry.SwordTip = at;
                if (at.name == "attach_hitloc") entry.HitLocation = at;
                // Created by ChatGPT/Codex.
                if (at.name == "attach_breath") entry.Breath = at;
                if (at.name == "attach_gun") entry.Gun = at;
                if (at.name == "attach_hand_hit") entry.HandHit = at;
                if (at.name == "bone_016" || (at.name == "bone_010" && entry.RightHand == null)) entry.RightHand = at;
                if (at.name == "bone_025" || (at.name == "bone_020" && entry.LeftHand == null)) entry.LeftHand = at;
            }
            return entry;
        }
    }
}
