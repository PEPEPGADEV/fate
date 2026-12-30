using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        internal partial interface IUnitLoadoutView
        {
            bool TryGetComboProtectedStyle(Unit unit, out Color fill, out Color rim, out float rimPower) { fill = rim = default; rimPower = 0f; return false; }
            bool TryGetActiveStatusStyle(Unit unit, out Color fill, out Color rim, out float rimPower) { fill = rim = default; rimPower = 0f; return false; }
            bool TryGetHeroAuraStyle(Unit unit, out Color fill, out Color rim, out float rimPower) { fill = rim = default; rimPower = 0f; return false; }
            bool TryGetDissolveVisual(Unit unit, out float alphaScale, out Color tint) { alphaScale = 1f; tint = Color.white; return false; }
        }

        const float HitFlashDuration = 0.12f;

        internal void TriggerHitFlash(int unitId, float duration = HitFlashDuration)
        {
            if ((uint)unitId < (uint)entries.Count && entries[unitId] is Entry ve && !ve.HiddenByFog && !ve.MeshHidden)
                ve.HitFlashRemaining = Mathf.Max(ve.HitFlashRemaining, duration);
        }
        const float StealthAlpha = 0.38f;
        static readonly Color StealthTint = Color.white;
        static readonly int IdRingBaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int IdColorProp = Shader.PropertyToID("_Color");
        static readonly int IdEmissionColorProp = Shader.PropertyToID("_EmissionColor");
        static readonly int HeroStealthId = Shader.PropertyToID("_Stealth");
        static readonly int HeroChameleonId = Shader.PropertyToID("_Chameleon");
        static readonly int HeroCorruptionId = Shader.PropertyToID("_Corruption");
        static readonly int HeroChromaticSeverId = Shader.PropertyToID("_ChromaticSever");

        readonly List<HoverOutlineRenderFeature.StatusDrawEntry> statusDrawList =
            new List<HoverOutlineRenderFeature.StatusDrawEntry>(8);
        readonly List<HoverOutlineRenderFeature.TranslucentDepthEntry> translucentDrawList =
            new List<HoverOutlineRenderFeature.TranslucentDepthEntry>(8);
        readonly Dictionary<Material, Material> heroTranslucentMaterials = new Dictionary<Material, Material>();
        Shader heroTranslucentShader;
        Mesh selectionRingMesh;
        Material selectionRingMaterial;
        Material contactShadowMaterial;

        Mesh GetSelectionRingMesh()
        {
            if (selectionRingMesh != null) return selectionRingMesh;
            selectionRingMesh = new Mesh
            {
                name = "SelectionRingQuad",
                vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) },
                uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) },
                normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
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
            VfxPlayer.EnqueueMaterialWarmup(selectionRingMaterial);
            return selectionRingMaterial;
        }

        Material GetContactShadowMaterial()
        {
            if (contactShadowMaterial != null) return contactShadowMaterial;
            var shader = Resources.Load<Shader>("HeroContactShadow");
            if (shader == null) shader = Shader.Find("Fbt/HeroContactShadow");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            contactShadowMaterial = new Material(shader) { name = "HeroContactShadow" };
            VfxPlayer.EnqueueMaterialWarmup(contactShadowMaterial);
            return contactShadowMaterial;
        }

        void UpdateContactShadow(Entry e, Unit unit)
        {
            if (e.ContactShadow == null) return;
            float heightMeters = e.Transform != null ? Mathf.Max(0f, e.Transform.position.y - e.LastRingY) : 0f;
            float heightFade = Mathf.Exp(-heightMeters * 0.55f);
            float baseDia = unit.Kind == UnitKind.Master
                ? (unit.MasterIsLenCat ? 0.72f : 0.92f)
                : unit.Loadout == Loadouts.Squash ? 0.90f
                : unit.Loadout == Loadouts.BigPepsiCanVehicle
                    ? (BigPepsiCanVehicleModifier.Of(unit)?.IsSmall == true ? 1.35f : 2.40f)
                : unit.Kind == UnitKind.Summon ? 0.85f
                : 1.06f;
            float dia = baseDia * Mathf.Lerp(0.72f, 1.0f, heightFade);
            var st = e.ContactShadow.transform;
            st.SetPositionAndRotation(new Vector3(e.LastRingGroundPos.x, e.LastRingY - 0.020f, e.LastRingGroundPos.z), e.LastRingRotation);
            st.localScale = new Vector3(dia, 1f, dia);

            float targetAlpha = 0.44f * heightFade * Mathf.Clamp01(e.RenderedAlpha);
            if (Mathf.Abs(e.ShownContactShadowAlpha - targetAlpha) > 0.015f)
            {
                e.ShownContactShadowAlpha = targetAlpha;
                block ??= new MaterialPropertyBlock();
                block.Clear();
                block.SetColor(IdRingBaseColor, new Color(0.025f, 0.03f, 0.055f, targetAlpha));
                e.ContactShadow.SetPropertyBlock(block);
            }
        }

        internal static float EvaluateOrderFlash(float elapsed, float duration, out float scaleBoost)
        {
            if (elapsed < 0f || duration <= 0f || elapsed >= duration)
            {
                scaleBoost = 1f;
                return 0f;
            }
            float p = elapsed / duration;
            float settle = 1f - (1f - p) * (1f - p);
            scaleBoost = Mathf.Lerp(1.24f, 1.0f, settle);
            if (p < 0.30f) return Mathf.Lerp(1f, 0.85f, p / 0.30f);
            if (p < 0.46f) return Mathf.Lerp(0.85f, 0.08f, (p - 0.30f) / 0.16f);
            if (p < 0.56f) return Mathf.Lerp(0.08f, 0.92f, (p - 0.46f) / 0.10f);
            return Mathf.Lerp(0.92f, 0f, (p - 0.56f) / 0.44f);
        }

        void ApplyRingColor(Entry e, Color ringColor)
        {
            Color32 c32 = ringColor;
            if (e.HasRingColor && e.ShownRingColor.r == c32.r && e.ShownRingColor.g == c32.g
                && e.ShownRingColor.b == c32.b && e.ShownRingColor.a == c32.a) return;
            e.ShownRingColor = c32;
            e.HasRingColor = true;
            block ??= new MaterialPropertyBlock();
            block.Clear();
            block.SetColor(IdRingBaseColor, ringColor);
            e.Ring.SetPropertyBlock(block);
        }

        void DisposeSelectionRing()
        {
            if (selectionRingMaterial != null) { Destroy(selectionRingMaterial); selectionRingMaterial = null; }
            if (contactShadowMaterial != null) { Destroy(contactShadowMaterial); contactShadowMaterial = null; }
            if (selectionRingMesh != null) { Destroy(selectionRingMesh); selectionRingMesh = null; }
        }

        static void PlaceSelectionRing(Entry e, Unit unit, Vector3 groundPos, bool parentChanged = false, float scaleMultiplier = 1f)
        {
            float diameter = (unit.Kind == UnitKind.Ward
                || unit.Loadout == Loadouts.StrashilkaMine
                || (unit.Kind == UnitKind.Master && unit.MasterIsLenCat) ? 0.88f
                : unit.Loadout == Loadouts.Squash ? 1.05f
                : unit.Loadout == Loadouts.BigPepsiCanVehicle
                    ? (BigPepsiCanVehicleModifier.Of(unit)?.IsSmall == true ? 1.45f : 2.65f)
                : unit.Kind == UnitKind.Master ? 1.12f
                : RingDiameter) * scaleMultiplier;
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
                    || (ik.IkkiBoostRightHand != null && ik.IkkiBoostRightHand.IsAlive)
                    || (ik.IkkiSwordRibbon != null && ik.IkkiSwordRibbon.Emitting)))
                return true;
            if (e.LoadoutView is VespaLoadoutView vv
                && vv.HwandoBladeRibbon != null && vv.HwandoBladeRibbon.Emitting)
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

        void BeginStatusFxFrame()
        {
            BeginCinematicChromeFrame();
            statusDrawList.Clear();
            translucentDrawList.Clear();
            BeginGroundDecalsFrame();
        }

        void CommitStatusFxFrame()
        {
            FilterCinematicStatusOutlines();
            foreach (var e in entries)
            {
                if (e.Double == null || !e.Double.Visible) continue;
                if (e.UsingTranslucentMaterials)
                    translucentDrawList.Add(new HoverOutlineRenderFeature.TranslucentDepthEntry
                    {
                        Renderers = e.Double.Renderers,
                        Chameleon = e.RenderedChameleon,
                    });
                for (int i = statusDrawList.Count - 1; i >= 0; i--)
                {
                    var overlay = statusDrawList[i];
                    if (overlay.Renderers != e.Renderers) continue;
                    overlay.Renderers = e.Double.Renderers;
                    statusDrawList.Add(overlay);
                }
            }
            HoverOutlineRenderFeature.SetStatusEntries(statusDrawList);
            HoverOutlineRenderFeature.SetTranslucentEntries(translucentDrawList);
            CommitGroundDecalsFrame();
        }

        Material GetOrCreateHeroTranslucentMaterial(Material source)
        {
            if (source == null) return null;
            if (heroTranslucentMaterials.TryGetValue(source, out var hit) && hit != null) return hit;
            if (heroTranslucentShader == null)
                heroTranslucentShader = Resources.Load<Shader>("HeroTranslucent") ?? Shader.Find("Fbt/HeroTranslucent");
            if (heroTranslucentShader == null) return null;

            var m = new Material(heroTranslucentShader) { name = "Hero translucent " + source.name };
            if (source.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
            else if (source.HasProperty("_MainTex")) m.SetTexture("_BaseMap", source.GetTexture("_MainTex"));
            if (source.HasProperty("_BaseColor")) m.SetColor("_BaseColor", source.GetColor("_BaseColor"));
            if (source.HasProperty("_Cull")) m.SetFloat("_Cull", source.GetFloat("_Cull"));
            if (source.HasProperty("_Metallic")) m.SetFloat("_Metallic", source.GetFloat("_Metallic"));
            if (source.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", source.GetFloat("_Smoothness"));
            if (source.HasProperty("_SurfaceProfile")) m.SetFloat("_SurfaceProfile", source.GetFloat("_SurfaceProfile"));
            if (source.HasProperty("_RimScale")) m.SetFloat("_RimScale", source.GetFloat("_RimScale"));
            if (source.HasProperty("_ShadowWarmth")) m.SetFloat("_ShadowWarmth", source.GetFloat("_ShadowWarmth"));
            if (source.IsKeywordEnabled("_HERO_MASKMAP") && source.HasProperty("_MaskMap"))
            {
                var maskTex = source.GetTexture("_MaskMap");
                if (maskTex != null)
                {
                    m.SetTexture("_MaskMap", maskTex);
                    m.EnableKeyword("_HERO_MASKMAP");
                }
            }
            bool alphaClip = source.IsKeywordEnabled("_ALPHATEST_ON")
                || (source.HasProperty("_AlphaClip") && source.GetFloat("_AlphaClip") > 0.5f);
            if (alphaClip)
            {
                m.EnableKeyword("_ALPHATEST_ON");
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", source.HasProperty("_Cutoff") ? source.GetFloat("_Cutoff") : 0.5f);
            }
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            VfxPlayer.EnqueueMaterialWarmup(m);
            return heroTranslucentMaterials[source] = m;
        }

        void DisposeHeroTranslucentMaterials()
        {
            foreach (var m in heroTranslucentMaterials.Values)
            {
                if (m == null) continue;
                if (Application.isPlaying) Destroy(m);
                else DestroyImmediate(m);
            }
            heroTranslucentMaterials.Clear();
        }

        static void SyncStatusSeen(Entry e, Unit unit, bool resetActive)
        {
            e.SeenDamagedTick = unit.LastDamagedTick;
            e.SeenBleedStacks = VespaBleedModifier.Of(unit)?.Stacks ?? 0;
            if (resetActive)
            {
                e.HitFlashRemaining = 0f;
                e.KnockbackTrailTimer = -1f;
                e.BleedBurstRemaining = 0f;
                e.BleedApplyCooldown = 0f;
            }
        }

        void CollectUnitStatusFx(Entry e, Unit unit, Unit ownUnit, bool hidden, bool downedMaster, bool worldPaused)
        {
            if (!worldPaused)
            {
                e.HitFlashRemaining = Mathf.Max(0f, e.HitFlashRemaining - Time.unscaledDeltaTime);
                e.BleedApplyCooldown = Mathf.Max(0f, e.BleedApplyCooldown - frameDt * unit.TimeScale);
            }

            if ((unit.LastDamagedTick < 0 && e.SeenDamagedTick >= 0) || e.SeenDamagedTick - unit.LastDamagedTick > 30)
                e.SeenDamagedTick = unit.LastDamagedTick;

            if (unit.LastDamagedTick > e.SeenDamagedTick)
            {
                e.SeenDamagedTick = unit.LastDamagedTick;
                if (!hidden && !e.MeshHidden) e.HitFlashRemaining = HitFlashDuration;
            }

            bool hideCamoStatus = hidden || (e.RenderedChameleon && !e.RenderedStealth);
            UpdateStunFx(e, unit, hideCamoStatus, downedMaster);
            UpdateBleedFx(e, unit, hideCamoStatus, downedMaster, worldPaused);

            if (hidden || e.MeshHidden || !unit.IsAlive || downedMaster || e.Renderers == null || e.Renderers.Length == 0)
                return;

            if (e.UsingTranslucentMaterials)
                translucentDrawList.Add(new HoverOutlineRenderFeature.TranslucentDepthEntry { Renderers = e.Renderers, Skip = e.Ring, Chameleon = e.RenderedChameleon });

            if (hideCamoStatus) return;

            bool hasBase = false;
            Color baseFill = Color.clear;
            Color baseRim = Color.clear;
            float baseRimPower = 2.0f;

            if (unit.IsComboProtected && e.LoadoutView != null
                && e.LoadoutView.TryGetComboProtectedStyle(unit, out baseFill, out baseRim, out baseRimPower))
            {
                hasBase = true;
            }
            else if (unit.IsComboProtected || unit.IsProtected)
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
            else if (e.LoadoutView != null
                && e.LoadoutView.TryGetActiveStatusStyle(unit, out baseFill, out baseRim, out baseRimPower))
            {
                hasBase = true;
            }
            else if (unit.Loadout == Loadouts.Squash)
            {
                HudChrome.ResolveTeamRelation(unit, ownUnit, out bool squashAlly, out bool squashTeamColor);
                bool localOwned = ownUnit != null && boundClient?.World != null
                    && (unit.Id == ownUnit.Id || boundClient.World.GetHero(unit)?.Id == ownUnit.Id);
                bool isEnemySquash = squashTeamColor ? unit.Team != 0 : !squashAlly;
                hasBase = true;
                if (isEnemySquash)
                {
                    baseFill = new Color(0.95f, 0.14f, 0.10f, 0.16f);
                    baseRim = new Color(1.00f, 0.24f, 0.16f, 0.92f);
                    baseRimPower = 1.9f;
                }
                else if (localOwned || ownUnit == null)
                {
                    baseFill = new Color(0.22f, 0.88f, 0.28f, 0.06f);
                    baseRim = new Color(0.42f, 1.00f, 0.46f, 0.72f);
                    baseRimPower = 2.2f;
                }
                else
                {
                    baseFill = new Color(0.20f, 0.64f, 0.98f, 0.08f);
                    baseRim = new Color(0.42f, 0.82f, 1.00f, 0.78f);
                    baseRimPower = 2.1f;
                }
            }
            else if (e.LoadoutView != null
                && e.LoadoutView.TryGetHeroAuraStyle(unit, out baseFill, out baseRim, out baseRimPower))
            {
                hasBase = true;
            }

            if (ownUnit != null && ownUnit.Id != unit.Id)
            {
                bool disguised = TryGetLocalHostileDisguise(ownUnit, unit, out float flickerStrength);
                if (flickerStrength > 0.01f)
                {
                    float redFlicker = EvaluateHostileAllyRedFlicker(IllusionFlickerClock, unit.Id, flickerStrength);
                    if (redFlicker > 0.02f)
                    {
                        hasBase = true;
                        baseFill = new Color(0.52f, 0.006f, 0.014f, 0.68f * redFlicker);
                        baseRim = new Color(1.00f, 0.035f, 0.055f, 0.98f * redFlicker);
                        baseRimPower = Mathf.Lerp(2.35f, 2.05f, redFlicker);
                    }
                }
                else if (disguised)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.5f);
                    hasBase = true;
                    baseFill = new Color(0.72f, 0.05f, 0.12f, 0.14f + 0.10f * pulse);
                    baseRim = new Color(1.00f, 0.16f, 0.24f, 0.88f);
                    baseRimPower = 1.85f;
                }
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

        /// <summary>
        /// Drives real alpha transparency on a unit by swapping to cached <c>Fbt/HeroTranslucent</c>
        /// materials (URP/Lit-matched diffuse lighting + whole-unit depth pre-pass in
        /// <see cref="HoverOutlineRenderFeature"/>) only while <paramref name="alpha"/> &lt; 1, and
        /// restoring the original opaque URP Lit materials and shadow casting at full opacity.
        /// </summary>
        internal void ApplyUnitAlpha(Entry e, float alpha, Color tint, bool stealth = false, bool chameleon = false, float corruption = 0f, Vector4 chromaticSever = default)
        {
            alpha = Mathf.Clamp01(alpha);
            corruption = Mathf.Clamp01(corruption);
            if (Mathf.Approximately(alpha, e.RenderedAlpha) && tint == e.RenderedTint
                && stealth == e.RenderedStealth && chameleon == e.RenderedChameleon
                && Mathf.Approximately(corruption, e.RenderedCorruption)
                && (chromaticSever - e.RenderedChromaticSever).sqrMagnitude < 1e-5f) return;
            e.RenderedAlpha = alpha;
            e.RenderedTint = tint;
            e.RenderedStealth = stealth;
            e.RenderedChameleon = chameleon;
            e.RenderedCorruption = corruption;
            e.RenderedChromaticSever = chromaticSever;

            var renderers = e.Renderers;
            if (renderers == null || renderers.Length == 0) return;

            bool wantTranslucent = alpha < 0.999f;
            if (wantTranslucent)
            {
                if (heroTranslucentShader == null)
                    heroTranslucentShader = Resources.Load<Shader>("HeroTranslucent") ?? Shader.Find("Fbt/HeroTranslucent");
                if (heroTranslucentShader != null)
                {
                    if (!e.UsingTranslucentMaterials)
                    {
                        bool rebuildCache = e.DefaultMaterials == null || e.DefaultMaterials.Length != renderers.Length
                            || e.TranslucentMaterials == null || e.TranslucentMaterials.Length != renderers.Length;
                        if (rebuildCache)
                        {
                            e.DefaultMaterials = new Material[renderers.Length][];
                            e.TranslucentMaterials = new Material[renderers.Length][];
                        }
                        if (e.DefaultShadowModes == null || e.DefaultShadowModes.Length != renderers.Length)
                            e.DefaultShadowModes = new UnityEngine.Rendering.ShadowCastingMode[renderers.Length];

                        for (int i = 0; i < renderers.Length; i++)
                        {
                            var r = renderers[i];
                            if (r == null || r == e.Ring) continue;
                            var trans = e.TranslucentMaterials[i];
                            if (trans == null || e.DefaultMaterials[i] == null)
                            {
                                var orig = r.sharedMaterials;
                                e.DefaultMaterials[i] = orig;
                                e.DefaultShadowModes[i] = r.shadowCastingMode;
                                trans = new Material[orig.Length];
                                for (int m = 0; m < orig.Length; m++)
                                    trans[m] = GetOrCreateHeroTranslucentMaterial(orig[m]);
                                e.TranslucentMaterials[i] = trans;
                            }
                            else
                            {
                                for (int m = 0; m < trans.Length; m++)
                                    if (trans[m] == null && e.DefaultMaterials[i][m] != null)
                                        trans[m] = GetOrCreateHeroTranslucentMaterial(e.DefaultMaterials[i][m]);
                                e.DefaultShadowModes[i] = r.shadowCastingMode;
                            }
                            r.sharedMaterials = trans;
                        }
                        e.UsingTranslucentMaterials = true;
                    }

                    block ??= new MaterialPropertyBlock();
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        var r = renderers[i];
                        if (r == null || r == e.Ring) continue;
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        block.Clear();
                        block.SetColor(AfterimageTintId, tint);
                        block.SetFloat(AfterimageAlphaId, alpha);
                        block.SetFloat(HeroStealthId, stealth ? 1f : 0f);
                        block.SetFloat(HeroChameleonId, chameleon ? 1f : 0f);
                        block.SetFloat(HeroCorruptionId, corruption);
                        block.SetVector(HeroChromaticSeverId, chromaticSever);
                        r.SetPropertyBlock(block);
                    }
                    return;
                }

                // Fallback when shader is unavailable: darken opaque _BaseColor.
                block ??= new MaterialPropertyBlock();
                var fallbackTint = Color.Lerp(new Color(0.15f, 0.2f, 0.28f, 1f), tint, alpha);
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null || r == e.Ring) continue;
                    r.GetPropertyBlock(block);
                    block.SetColor(IdRingBaseColor, fallbackTint);
                    r.SetPropertyBlock(block);
                }
                return;
            }

            if (e.UsingTranslucentMaterials)
            {
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null || r == e.Ring) continue;
                    if (e.DefaultMaterials != null && i < e.DefaultMaterials.Length && e.DefaultMaterials[i] != null)
                        r.sharedMaterials = e.DefaultMaterials[i];
                    if (e.DefaultShadowModes != null && i < e.DefaultShadowModes.Length)
                        r.shadowCastingMode = e.DefaultShadowModes[i];
                }
                e.UsingTranslucentMaterials = false;
            }

            bool isWhite = tint == Color.white;
            bool hasCorruption = corruption > 0.001f;
            bool hasChromaticSever = chromaticSever.x > 0.001f || chromaticSever.w > 0.001f;
            bool isSilhouetteDark = !isWhite && tint.r < 0.25f && tint.g < 0.25f && tint.b < 0.25f;
            if (!isWhite || hasCorruption || hasChromaticSever) block ??= new MaterialPropertyBlock();
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r == e.Ring) continue;
                if (isWhite && !hasCorruption && !hasChromaticSever)
                {
                    r.SetPropertyBlock(null);
                }
                else
                {
                    r.GetPropertyBlock(block);
                    if (!isWhite)
                    {
                        block.SetColor(IdRingBaseColor, tint);
                        block.SetColor(IdColorProp, tint);
                        if (isSilhouetteDark)
                            block.SetColor(IdEmissionColorProp, Color.black);
                    }
                    else
                    {
                        block.Clear();
                    }
                    block.SetFloat(HeroCorruptionId, corruption);
                    block.SetVector(HeroChromaticSeverId, chromaticSever);
                    r.SetPropertyBlock(block);
                }
            }
        }

        void UpdateBleedFx(Entry e, Unit unit, bool hidden, bool downedMaster, bool worldPaused)
        {
            var bleed = VespaBleedModifier.Of(unit);
            int stacks = bleed?.Stacks ?? 0;
            bool visible = !hidden && !e.MeshHidden && unit.IsAlive && !downedMaster && e.Transform != null;
            bool bleeding = visible && stacks > 0;
            var pos = e.Transform != null ? HitPos(e, 0.9f) : WorldScale.ToWorld(unit.Position) + Vector3.up * 0.9f;
            var rot = e.Transform != null ? e.Transform.rotation : Quaternion.identity;

            SyncLoopEffect(ref e.BleedLoopFx, bleeding, AbilityVisual.VespaBleedMdx, unit.Id,
                pos, rot, destroyOnEnd: !visible, onSpawn: fx => fx.Scale = 1.05f);

            if (stacks > e.SeenBleedStacks && bleeding && e.BleedApplyCooldown <= 0f)
            {
                e.BleedApplyCooldown = 0.45f;
                TriggerBleedBurstFx(e, unit, hidden: false, playSound: false);
            }
            e.SeenBleedStacks = stacks;

            if (e.BleedBurstFx != null)
            {
                if (!worldPaused) e.BleedBurstRemaining -= frameDt * unit.TimeScale;
                if (!visible || !e.BleedBurstFx.IsAlive)
                {
                    e.BleedBurstFx.Destroy();
                    e.BleedBurstFx = null;
                    e.BleedBurstRemaining = 0f;
                }
                else if (e.BleedBurstRemaining <= 0f)
                {
                    e.BleedBurstFx.Stop();
                    e.BleedBurstFx = null;
                    e.BleedBurstRemaining = 0f;
                }
                else
                {
                    e.BleedBurstFx.SetControlPoint(0, pos, rot);
                }
            }
        }

        void TriggerBleedBurstFx(Entry e, Unit unit, bool hidden, bool playSound)
        {
            if (hidden || e == null || e.MeshHidden || !unit.IsAlive || e.Transform == null) return;
            var pos = HitPos(e, 0.9f);
            var rot = e.Transform.rotation;
            if (e.BleedBurstFx != null)
            {
                if (e.BleedBurstFx.IsAlive) e.BleedBurstFx.Stop();
                e.BleedBurstFx = null;
            }
            var fx = VfxPlayer.Play(AbilityVisual.VespaBleedMdx, pos, rot);
            if (fx != null)
            {
                fx.BindClock(unit.Id);
                fx.Scale = 1.25f;
                e.BleedBurstFx = fx;
                e.BleedBurstRemaining = 0.55f;
            }
            if (playSound) PlaySound(e, "Vespa/vespa_pierce_1_1");
        }

        void CleanupEntry(Entry e, int id, bool dropTimed, bool preserveLoadoutView = false)
        {
            CharacterDouble.Release(ref e.Double);
            e.CurrentUnit = null;
            if (e.Audio != null) e.Audio.Stop();
            if (e.ComboMusic != null) e.ComboMusic.Stop();
            if (!preserveLoadoutView) e.LoadoutView?.Cleanup(this, e, id, dropTimed);
            e.TGhostRemaining = 0;
            e.TStage = HeavySlashStage.None;
            e.BoostFx?.Destroy(); e.BoostFx = null;
            e.KiritsuguMark?.Destroy(); e.KiritsuguMark = null;
            e.LenSleepMark?.Destroy(); e.LenSleepMark = null;
            e.ShiroAvalonFx?.Destroy(); e.ShiroAvalonFx = null;
            e.StunFx?.Destroy(); e.StunFx = null;
            e.BleedLoopFx?.Destroy(); e.BleedLoopFx = null;
            e.BleedBurstFx?.Destroy(); e.BleedBurstFx = null;
            e.BleedBurstRemaining = 0f;
            e.BleedApplyCooldown = 0f;
            e.SeenBleedStacks = 0;
            e.GuardCharmFx?.Destroy(); e.GuardCharmFx = null;
            e.DanteClockFx?.Destroy(); e.DanteClockFx = null;
            e.StrashilkaBaitFx?.Destroy(); e.StrashilkaBaitFx = null;
            e.HitogamiRatFx?.Destroy(); e.HitogamiRatFx = null;
            e.HitogamiPoisonFx?.Destroy(); e.HitogamiPoisonFx = null;
            e.HitogamiInfestFx?.Destroy(); e.HitogamiInfestFx = null;
            e.HitogamiRatSeq = -1;
            if (e.VoiceAudio != null) e.VoiceAudio.Stop();
            CleanupTeterivBeerRig(id);
            squashKatakanaVfx?.HideOwner(id);
            if (e.StrashilkaWaitAudio != null) e.StrashilkaWaitAudio.Stop();
            ApplyUnitAlpha(e, 1f, Color.white);
            e.HitFlashRemaining = 0f;
            e.KnockbackTrailTimer = -1f;
            e.OrderFlashElapsed = -1f;
            e.HasRingColor = false;
            ClearActionClip(e);
            e.ActionBaseRate = 1f;
            e.DeathElapsed = -1f;
            e.Bodygroups?.ResetToDefaults(e.Renderers);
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

        const float DelusionShatterDuration = 0.26f;
        uint seenDelusionTransitionVersion;
        float delusionShatterRemaining;
        bool wasDelusionDecayRendered;
        readonly DelusionWorldAudio delusionWorldAudio = new DelusionWorldAudio();

        void SyncDelusionWorldTransition(ClientPrediction client, Simulation world)
        {
            if (client == null || world == null) return;
            uint ver = client.DelusionTransitionVersion;
            if (ver == seenDelusionTransitionVersion) return;
            seenDelusionTransitionVersion = ver;

            if (client.LastDelusionTransitionEntered)
            {
                // Entering the victim's delusion illusion is completely seamless: zero visual snap, audio cut, or hitch.
                delusionShatterRemaining = 0f;
                smoothing.OnCorrected(world);
                return;
            }

            // Shattering out of the delusion illusion back into the real authoritative world:
            // trigger a crisp shattering burst over the first ~0.42 s of Phase 3 so the collapsing world
            // visibly fractures away into the real behind-the-back scene rather than hard-cutting off.
            var realOwn = world.GetUnit(client.OwnUnitId);
            bool aliveReveal = realOwn != null && realOwn.IsAlive;
            delusionShatterRemaining = aliveReveal ? DelusionShatterDuration : 0f;
            if (aliveReveal)
                delusionWorldAudio.PlayRealityShatter(this);
            else
                delusionWorldAudio.Clear();
            smoothing.Clear();
            if (client.UsesLocalTimeline) smoothing.OnTick(world);
            foreach (var v in ownProjectiles.Values) { v.Effect?.Destroy(); v.RiderEffect?.Destroy(); v.BillyTrail = null; v.BoostTrailFx?.Destroy(); }
            foreach (var v in remoteProjectiles.Values) { v.Effect?.Destroy(); v.RiderEffect?.Destroy(); v.BillyTrail = null; v.BoostTrailFx?.Destroy(); }
            ownProjectiles.Clear();
            remoteProjectiles.Clear();
            ClearProjectilePoseTracks();

            long replayFloorTick = world.Tick - 2;
            var evs = world.Events;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e == null) continue;
                uint skipUpTo = 0;
                for (int k = 0; k < evs.Count; k++)
                {
                    var ev = evs[k];
                    if (ev.UnitId == i && ev.Tick < replayFloorTick && ev.Id > skipUpTo)
                        skipUpTo = ev.Id;
                }
                e.SeenEventId = skipUpTo;
                e.Resync = true;
                e.MoveSpeedHoldRemaining = 0f;
                e.HeldMoveSpeed = 0f;
                if (i < world.Units.Count)
                {
                    var u = world.Units[i];
                    e.SeenTeleportTick = u.LastTeleportTick;
                    e.SeenTurnTeleportTick = u.LastTeleportTick;
                    e.SeenTurnBlinkTick = u.LastBlinkTick;
                    e.SeenAttackTick = u.LastAttackTick;
                    e.SeenDamagedTick = u.LastDamagedTick;
                    e.LoadoutView?.MarkSeen(world, u, e, resetActive: true);
                }
            }
            FollowCamera.Shake(3.2f, 0.20f);
        }

        void Bind(ClientPrediction client)
        {
            if (client == boundClient && (client?.OwnUnitId ?? -1) == boundUnitId) return;
            if (client != null && client == boundClient && boundUnitId >= 0) { SwitchControlledHero(client); return; }
            boundClient = client;
            boundUnitId = client?.OwnUnitId ?? -1;
            seenDelusionTransitionVersion = client?.DelusionTransitionVersion ?? 0;
            ClearWorldAndOverlayFx();
            HideAllSquashKatakana();
            VfxPlayer.ClearBoundEffects();
            VfxPlayer.StopAllSounds();
            smoothing.Clear();
            FollowCamera.ClearShake();
            FollowCamera.ClearDisorient();
            foreach (var source in lightningPool) if (source != null) source.Stop();
            foreach (var v in ownProjectiles.Values) { v.Effect?.Destroy(); v.RiderEffect?.Destroy(); v.BillyTrail = null; v.BoostTrailFx?.Destroy(); }
            foreach (var v in remoteProjectiles.Values) { v.Effect?.Destroy(); v.RiderEffect?.Destroy(); v.BillyTrail = null; v.BoostTrailFx?.Destroy(); }
            ownProjectiles.Clear();
            remoteProjectiles.Clear();
            ClearProjectilePoseTracks();
            mapPropViews.ClearFlyingOnly();
            foreach (var f in follows) f.effect?.Destroy();
            follows.Clear();
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                e.Resync = true;
                e.WasUsingPredicted = false;
                e.MoveSpeedHoldRemaining = 0f;
                e.HeldMoveSpeed = 0f;
                CleanupEntry(e, i, dropTimed: false);
            }
            foreach (var fx in timedEffects) fx.Effect.Destroy();
            timedEffects.Clear();
            pendingFFHits.Clear();
            GameHud.ClearScreenFlash();
            HideAllIkkiAfterimages();
        }

        Entry Create(int id, string loadout, GameObject modelPrefab)
        {
            var loadoutView = CreateLoadoutView(loadout);
            bool emptyRoot = loadout == Loadouts.HitogamiRat || loadout == Loadouts.KnifeTrap || loadoutView?.UsesEmptyModelRoot == true;
            var prefab = emptyRoot ? null : (modelPrefab != null ? modelPrefab : unitModel);
            var go = emptyRoot ? new GameObject($"Unit {id}") : Instantiate(prefab, transform);
            if (emptyRoot) go.transform.SetParent(transform, false);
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

            var shadowGo = new GameObject("ContactShadow");
            shadowGo.transform.SetParent(go.transform, false);
            shadowGo.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            shadowGo.transform.localScale = new Vector3(1.06f, 1f, 1.06f);
            shadowGo.AddComponent<MeshFilter>().sharedMesh = GetSelectionRingMesh();
            var shadowRenderer = shadowGo.AddComponent<MeshRenderer>();
            shadowRenderer.sharedMaterial = GetContactShadowMaterial();
            shadowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shadowRenderer.receiveShadows = false;
            shadowRenderer.enabled = false;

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
                ContactShadow = shadowRenderer,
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
            EnqueueLoadoutPrecache(loadout);
            EnsureLoadoutRuntimeAssets(loadout);
            if (anim != null) anim.cullingType = AnimationCullingType.AlwaysAnimate;
            var audioGo = new GameObject("Audio");
            audioGo.SetActive(false);
            audioGo.transform.SetParent(go.transform, false);
            entry.Audio = AddAudioSource(audioGo, spatial: true);
            entry.VoiceAudio = AddAudioSource(audioGo, spatial: true);
            var lowPass = audioGo.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = 22000f;
            lowPass.lowpassResonanceQ = 1.15f;
            lowPass.enabled = false;
            entry.AudioLowPass = lowPass;
            audioGo.SetActive(true);

            var ik = loadoutView as IkkiLoadoutView;
            var zk = loadoutView as ZenitsuLoadoutView;
            var mv = loadoutView as MasterLoadoutView;
            Transform chestFallback = null;
            foreach (var at in go.GetComponentsInChildren<Transform>(true))
            {
                if (at.name == "chest") entry.HitLocation = at;
                else if (at.name == "attach_hitloc" && entry.HitLocation == null) entry.HitLocation = at;
                else if (chestFallback == null && (at.name == "Bip001 Spine1" || at.name == "Chest Ref")) chestFallback = at;
                if (at.name == "attach_head" || at.name == "G_Head_Attach" || at.name == "Head" || at.name == "head" || at.name == "Bip001 Head" || at.name == "Bip01 Head")
                    entry.HeadBone = at;
                else if (entry.HeadBone == null && at.name.IndexOf("Head", System.StringComparison.OrdinalIgnoreCase) >= 0
                    && at.name.IndexOf("Overhead", System.StringComparison.OrdinalIgnoreCase) < 0)
                    entry.HeadBone = at;
                if (ik != null)
                {
                    if (at.name == "attach_sword") ik.Sword = at;
                    if (at.name == "attach_sword1") ik.SwordTip = at;
                    if (at.name == "bone_016" || (at.name == "bone_010" && ik.RightHand == null)) ik.RightHand = at;
                    if (at.name == "bone_025" || (at.name == "bone_020" && ik.LeftHand == null)) ik.LeftHand = at;
                }
                else if (zk != null && at.name == "attach_breath") zk.Breath = at;
                else if (mv != null)
                {
                    if (at.name == "attach_gun") mv.Gun = at;
                    if (at.name == "attach_hand_hit") mv.HandHit = at;
                    if (at.name == "attach_hand") mv.Hand = at;
                    if (at.name == "attach_gems") mv.Gems = at;
                    if (mv.LeftHand == null && (at.name == "Bip001 L Hand" || at.name == "Bip001_L_Hand")) mv.LeftHand = at;
                }
            }
            if (ik != null) WrapIkkiHandAttachments(ik);
            if (mv != null) mv.HandSearched = true;
            if (entry.HitLocation == null) entry.HitLocation = chestFallback;
            if (loadout == Loadouts.Ikki && entry.HitLocation != null)
            {
                var hp = entry.HitLocation.position;
                entry.HitLocation.position = new Vector3(hp.x, baseY + 1.35f, hp.z);
            }
            return entry;
        }

        static float ResolveActionClipSpeed(Entry e, Unit unit)
        {
            if (unit.Casting != null)
            {
                var castVis = AbilityVisual.For(unit.Casting, unit);
                if (castVis != null && castVis.CastFreezeAt >= 0f && castVis.CastFreezeDuration > 0f)
                {
                    float castElapsed = unit.Casting.CastTimeFor(unit) - unit.CastRemaining;
                    if (castElapsed >= castVis.CastFreezeAt && castElapsed < castVis.CastFreezeAt + castVis.CastFreezeDuration)
                        return 0f;
                }
            }
            return e.ActionBaseRate * unit.TimeScale;
        }

        internal static bool IsUnitVisibleInView(Simulation drawnSim, Unit drawn, Unit viewer)
        {
            if (drawnSim == null || drawn == null) return false;
            if (drawn.Loadout == Loadouts.Squash && SquashAbility.Of(drawn) is SquashAbility privSq && privSq.IsPrivateHallucination)
                return drawn.IsAlive && viewer != null && viewer.Id == privSq.PrivateTargetUnitId && drawnSim.IsVisibleTo(drawn, viewer);
            if (viewer == null) return true;
            bool visible;
            if (drawn.IsAlive) visible = drawnSim.IsVisibleTo(drawn, viewer);
            else if (drawn.IsHiddenFromMap) visible = false;
            else if (drawnSim.AreAllies(drawn, viewer)) visible = true;
            else visible = drawnSim.HasSightFor(viewer, drawn.Position);
            if (!visible) return false;
            if (FogOfWarView.IsTriadHeadConcussed && !drawnSim.AreAllies(drawn, viewer)
                && FogOfWarView.TrySampleSimPointVisible(drawn.Position, out bool headVis) && !headVis)
                return false;
            return true;
        }

        internal static bool IsUnitVisibleInView(Simulation world, Unit predicted, Unit drawn, Unit viewer) =>
            IsUnitVisibleInView(world, drawn ?? predicted, viewer);

        internal static void SyncDeathAnimation(
            Animation anim, Bodygroups bodygroups, ClipFades fades,
            ref string currentClip, ref float deathElapsed,
            bool dead, bool stopPlayback, bool wasResync, bool worldPaused, float dt, float rate)
        {
            if (!dead)
            {
                deathElapsed = -1f;
                return;
            }
            if (deathElapsed < 0f)
                deathElapsed = wasResync ? float.PositiveInfinity : 0f;
            if (worldPaused) return;

            if (stopPlayback)
            {
                if (currentClip != null)
                {
                    if (anim != null) anim.Stop();
                    currentClip = null;
                }
            }
            else if (anim != null)
            {
                string clip = ResolveClip(anim, "death");
                var state = clip != null ? anim[clip] : null;
                if (state != null)
                {
                    state.wrapMode = WrapMode.ClampForever;
                    if (currentClip != clip)
                    {
                        bool fresh = deathElapsed <= 0.0001f;
                        float startTime = fresh ? 0f : Mathf.Min(deathElapsed, state.length);
                        float fadeOut = fades != null && currentClip != null ? fades.FadeOut(currentClip) : CrossFade;
                        float fade = fresh ? ViewClock.ScaledCrossFade(fadeOut, rate) : 0f;
                        currentClip = clip;
                        if (bodygroups != null) bodygroups.ApplyAt(state.clip, startTime);
                        if (fade > 0f) anim.CrossFade(clip, fade);
                        else anim.Play(clip);
                        state.time = startTime;
                        state.speed = rate;
                        if (fade <= 0f) anim.Sample();
                    }
                    else
                    {
                        state.speed = rate;
                        if (bodygroups != null && deathElapsed <= state.length + 0.1f)
                            bodygroups.ApplyAt(state.clip, state.time);
                    }
                }
            }
            deathElapsed += dt * rate;
        }

        static void StepLivingAnimation(
            Entry e, Simulation drawnWorld, Unit unit, float unitSpeed, bool acting,
            bool vanishFading, bool parkedMaster, bool despawnedCompanion, bool stopHiddenIdle, bool worldPaused)
        {
            bool revived = e.DeathElapsed >= 0f;
            e.DeathElapsed = -1f;
            if (revived && e.Bodygroups != null)
                e.Bodygroups.ResetToDefaults(e.Renderers);
            if (worldPaused) return;
            if (vanishFading)
                Play(e, ResolveIdleClip(drawnWorld, unit, e.Animation, e.LoadoutView), unit.TimeScale, unit.TimeScale, instant: revived);
            else if (!acting && !parkedMaster && !despawnedCompanion && !stopHiddenIdle && unit.Kind != UnitKind.Ward)
            {
                float walkMult = 1f;
                string clip = unit.Dash != null ? "spell_one"
                    : !unit.IsStunned && unitSpeed > RunThreshold ? ResolveWalkClip(drawnWorld, unit, e.Animation, out walkMult, e.LoadoutView)
                    : ResolveIdleClip(drawnWorld, unit, e.Animation, e.LoadoutView);
                Play(e, clip, unit.TimeScale * walkMult, unit.TimeScale, instant: revived);
            }
            else if ((parkedMaster || despawnedCompanion || (!acting && stopHiddenIdle)) && e.Clip != null)
            {
                if (e.Animation != null) e.Animation.Stop();
                e.Clip = null;
            }
            FreezeDashClip(e, unit);
            ApplyAnimationChannelScale(e, unit, true);
        }

        static string ResolveClip(Animation anim, string clip)
        {
            if (anim == null || string.IsNullOrEmpty(clip)) return null;
            if (anim[clip] != null) return clip;
            string mapped = clip switch
            {
                "stand" => anim["idle"] != null ? "idle" : (anim["lancer2_idle_true"] != null ? "lancer2_idle_true" : "lancer2_idle"),
                "walk" => anim["move"] != null ? "move" : "lancer2_walk",
                "death" => anim["die"] != null ? "die" : "lancer2_death",
                "attack_1" => anim["attack"] != null ? "attack" : "lancer2_attack_poke",
                "attack_2" => anim["attack"] != null ? "attack" : "lancer2_attack_thrash",
                "spell_one" => "lancer2_rush_attack",
                _ => null,
            };
            if (mapped != null && anim[mapped] != null) return mapped;
            if (clip == "walk" && anim["lancer2_walk1"] != null) return "lancer2_walk1";
            if (anim["stand"] != null) return "stand";
            if (anim["idle"] != null) return "idle";
            if (anim["lancer2_idle"] != null) return "lancer2_idle";
            return null;
        }

        static void Play(Entry e, string clip, float speed = 1f, float unitTimeScale = 1f, bool instant = false)
        {
            if (e.Animation == null) return;
            string resolved = ResolveClip(e.Animation, clip);
            if (resolved == null) return;
            clip = resolved;
            if (e.Clip != clip || !e.Animation.IsPlaying(clip))
            {
                float fade = instant ? 0f : ViewClock.ScaledCrossFade(Fade(e), unitTimeScale);
                e.Clip = clip;
                var st = e.Animation[clip];
                if (e.Bodygroups != null) e.Bodygroups.ApplyAt(st.clip, 0f);
                if (fade > 0f) e.Animation.CrossFade(clip, fade);
                else
                {
                    e.Animation.Play(clip);
                    st.time = 0f;
                    e.Animation.Sample();
                }
            }
            e.Animation[clip].speed = speed;
        }
    }
}
