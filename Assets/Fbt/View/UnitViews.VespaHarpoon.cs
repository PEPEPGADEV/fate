using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        enum VespaHarpoonPoseMode : byte
        {
            None = 0,
            Recall = 1,
            Catch = 2,
        }

        const float VespaHarpoonHeight = 1.05f;
        const float VespaHarpoonCatchHoldDuration = 0.45f;
        const float VespaHarpoonNormalizedLength = 1.86f;
        static readonly Vector3 VespaHarpoonFlyingScale = new Vector3(2.4f, 2.4f, 1.55f);
        static readonly Vector3 VespaHarpoonImpaledScale = new Vector3(2.2f, 2.2f, 1.50f);

        /// <summary>
        /// Instantiates <paramref name="prefab"/> inside an alignment wrapper without mutating the prefab root's
        /// imported FBX rotation (e.g. -90 deg X), centering the mesh at the pivot origin, normalizing its length to
        /// <see cref="VespaHarpoonNormalizedLength"/>, and aiming its sparse sharp tip toward local +Z.
        /// </summary>
        internal static GameObject CreateAlignedHarpoon(
            GameObject prefab,
            Transform parent,
            int unitId,
            List<Material> ownedMaterials = null,
            bool applyNightGlow = true)
        {
            var pivot = new GameObject($"VespaHarpoon {unitId}");
            var align = new GameObject("Align");
            align.transform.SetParent(pivot.transform, false);

            var meshGo = Instantiate(prefab, align.transform);
            var min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            var sampleVerts = new List<Vector3>(3072);

            var filters = meshGo.GetComponentsInChildren<MeshFilter>(true);
            for (int f = 0; f < filters.Length; f++)
            {
                var mesh = filters[f].sharedMesh;
                if (mesh == null) continue;
                var l2w = filters[f].transform.localToWorldMatrix;
                if (mesh.isReadable)
                {
                    var verts = mesh.vertices;
                    for (int v = 0; v < verts.Length; v++)
                    {
                        var wp = l2w.MultiplyPoint3x4(verts[v]);
                        min = Vector3.Min(min, wp);
                        max = Vector3.Max(max, wp);
                        sampleVerts.Add(wp);
                    }
                }
                else
                {
                    var b = mesh.bounds;
                    var ex = b.extents;
                    for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        var corner = l2w.MultiplyPoint3x4(b.center + new Vector3(ex.x * sx, ex.y * sy, ex.z * sz));
                        min = Vector3.Min(min, corner);
                        max = Vector3.Max(max, corner);
                    }
                }
            }

            if (float.IsInfinity(min.x))
            {
                var renderers = meshGo.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    min = Vector3.Min(min, renderers[r].bounds.min);
                    max = Vector3.Max(max, renderers[r].bounds.max);
                }
            }

            if (!float.IsInfinity(min.x))
            {
                var size = max - min;
                var center = (min + max) * 0.5f;
                int axis = size.x >= size.y && size.x >= size.z ? 0 : (size.y >= size.z ? 1 : 2);
                float span = size[axis];

                float tipSign = 1f;
                if (sampleVerts.Count > 4 && span > 1e-4f)
                {
                    float loCut = min[axis] + span * 0.35f;
                    float hiCut = max[axis] - span * 0.35f;
                    int loCount = 0, hiCount = 0;
                    for (int i = 0; i < sampleVerts.Count; i++)
                    {
                        float coord = sampleVerts[i][axis];
                        if (coord <= loCut) loCount++;
                        else if (coord >= hiCut) hiCount++;
                    }
                    // Tapered spear point has far fewer vertices than the ribbed grip/pommel.
                    tipSign = hiCount < loCount ? 1f : -1f;
                }

                Vector3 tipDir = axis == 0
                    ? Vector3.right * tipSign
                    : (axis == 1 ? Vector3.up * tipSign : Vector3.forward * tipSign);
                Vector3 upRef = Mathf.Abs(Vector3.Dot(tipDir, Vector3.up)) < 0.9f ? Vector3.up : Vector3.forward;
                var alignRot = Quaternion.Inverse(Quaternion.LookRotation(tipDir, upRef));
                float norm = span > 1e-4f ? VespaHarpoonNormalizedLength / span : 1f;

                align.transform.localRotation = alignRot;
                align.transform.localScale = Vector3.one * norm;
                align.transform.localPosition = -(alignRot * (center * norm));
            }

            if (applyNightGlow)
            {
                var renderers = meshGo.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    var shared = renderers[r].sharedMaterials;
                    if (shared == null || shared.Length == 0) continue;
                    var clones = new Material[shared.Length];
                    for (int m = 0; m < shared.Length; m++)
                    {
                        if (shared[m] == null) continue;
                        var mat = new Material(shared[m]);
                        if (mat.HasProperty("_BaseMap") && mat.HasProperty("_EmissionMap"))
                            mat.SetTexture("_EmissionMap", mat.GetTexture("_BaseMap"));
                        if (mat.HasProperty("_EmissionColor"))
                        {
                            mat.EnableKeyword("_EMISSION");
                            mat.SetColor("_EmissionColor", new Color(0.75f, 0.55f, 0.10f, 1f));
                        }
                        clones[m] = mat;
                        ownedMaterials?.Add(mat);
                    }
                    renderers[r].sharedMaterials = clones;
                }
            }

            if (parent != null) pivot.transform.SetParent(parent, false);
            return pivot;
        }

        static void SyncVespaHandHarpoon(Entry e, Unit unit)
        {
            if (e.LoadoutView is VespaLoadoutView vv && vv.HarpoonRenderer != null)
            {
                var t = VespaT.Of(unit);
                var vc = VespaCombo.Of(unit);
                bool showHand = !e.MeshHidden
                    && (t == null || t.State == VespaHarpoonState.InHand)
                    && (vc == null || !vc.HarpoonDetached);
                if (vv.HarpoonRenderer.enabled != showHand) vv.HarpoonRenderer.enabled = showHand;
            }
        }

        bool ShowVespaHarpoon(
            Entry e,
            VespaLoadoutView vv,
            Simulation drawnWorld,
            Unit unit,
            bool ownShake,
            bool hidden,
            Unit viewer,
            bool casterVisible,
            Vector3 casterGround,
            Quaternion casterRot,
            float unitSpeed)
        {
            if (!vv.HarpoonRendererSearched)
            {
                vv.HarpoonRendererSearched = true;
                if (e.Renderers != null)
                {
                    for (int r = 0; r < e.Renderers.Length; r++)
                    {
                        var rend = e.Renderers[r];
                        if (rend == null) continue;
                        string meshName = rend is SkinnedMeshRenderer smr && smr.sharedMesh != null ? smr.sharedMesh.name : null;
                        if (rend.name == "Mesh_harpoon" || meshName == "Mesh_harpoon")
                        {
                            vv.HarpoonRenderer = rend;
                            break;
                        }
                    }
                }
            }

            var t = VespaT.Of(unit);
            var prevHarpoonState = vv.SeenHarpoonState;
            var curHarpoonState = t?.State ?? VespaHarpoonState.InHand;
            bool caughtHarpoon = curHarpoonState == VespaHarpoonState.InHand
                && (prevHarpoonState == VespaHarpoonState.ReturningWithDamage
                    || prevHarpoonState == VespaHarpoonState.ReturningHarmless
                    || prevHarpoonState == VespaHarpoonState.Impaled);
            vv.SeenHarpoonState = curHarpoonState;

            bool comboActive = VespaCombo.Of(unit)?.Active == true;
            bool comboDetached = VespaCombo.Of(unit)?.HarpoonDetached == true;
            bool inHand = (t == null || curHarpoonState == VespaHarpoonState.InHand) && !comboDetached;
            if (vv.HarpoonRenderer != null)
            {
                bool showHand = !e.MeshHidden && inHand;
                if (vv.HarpoonRenderer.enabled != showHand) vv.HarpoonRenderer.enabled = showHand;
            }

            bool showWorldHarpoon = false;
            Vector3 worldPos = default;
            Quaternion worldRot = Quaternion.identity;
            Quaternion flatRot = Quaternion.identity;
            Vector3 harpoonScale = VespaHarpoonFlyingScale;
            Entry impaledVictim = null;
            Projectile activeProj = null;

            if (unit.IsAlive && comboDetached && VespaCombo.Of(unit) is VespaCombo vc)
            {
                ResolveVespaComboHarpoon(drawnWorld, unit, viewer, vc, out showWorldHarpoon, out worldPos, out worldRot, out flatRot, out harpoonScale, out activeProj);
            }
            else if (unit.IsAlive && t != null && !inHand)
            {
                if (t.State == VespaHarpoonState.Impaled)
                {
                    var victim = t.ImpaledTargetId >= 0 && t.ImpaledTargetId < entries.Count ? entries[t.ImpaledTargetId] : null;
                    if (victim != null && !victim.HiddenByFog && victim.Transform != null && victim.Transform.gameObject.activeSelf)
                    {
                        var dir = new Vector3(t.ImpaleDirection.X, 0f, t.ImpaleDirection.Y);
                        flatRot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : victim.Transform.rotation;
                        // Pitch +22 deg down along flight vector so the blade embeds in the chest (tip slightly exiting)
                        // and the long ribbed handle/guard protrudes clearly upward out of the entry side (-impaleDir).
                        worldRot = flatRot * Quaternion.Euler(22f, 0f, 0f);
                        var chestPos = HitPos(victim, 1.0f);
                        worldPos = chestPos - (worldRot * Vector3.forward) * 0.72f;
                        harpoonScale = VespaHarpoonImpaledScale;
                        impaledVictim = victim;
                        vv.LastImpaledPos = chestPos;
                        vv.LastImpaledGroundPos = victim.Transform.position;
                        vv.LastImpaledTargetId = t.ImpaledTargetId;
                        vv.HasLastImpaledPos = true;
                        showWorldHarpoon = true;
                    }
                }
                else
                {
                    for (int i = 0; i < drawnWorld.Projectiles.Count; i++)
                    {
                        if (drawnWorld.Projectiles[i].Id == t.ActiveProjectileId)
                        {
                            activeProj = drawnWorld.Projectiles[i];
                            break;
                        }
                    }
                    if (activeProj != null)
                    {
                        bool visible = viewer == null || unit.Team == viewer.Team || IsPointVisible(activeProj.Position);
                        if (visible)
                        {
                            worldPos = WorldScale.ToWorld(activeProj.Position) + Vector3.up * VespaHarpoonHeight;
                            var dir = new Vector3(activeProj.Direction.X, 0f, activeProj.Direction.Y);
                            worldRot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : Quaternion.identity;
                            flatRot = worldRot;
                            harpoonScale = VespaHarpoonFlyingScale;
                            showWorldHarpoon = true;
                        }
                    }
                }
            }

            // Standing R2 Harpoon Recall ("Return to me.") -> Catch poses (breaks cleanly if Vespa moves, casts, or dashes).
            bool canStandPose = !hidden && unit.IsAlive && !unit.IsStunned && unit.Casting == null
                && unit.Dash == null && !comboActive && unitSpeed <= RunThreshold && unit.AttackSwingRemaining <= 0f;
            bool r2JustExecuted = unit.LastExecuteAbility >= 0 && unit.LastExecuteAbility < unit.Abilities.Count
                && unit.Abilities[unit.LastExecuteAbility] is VespaTReturn
                && drawnWorld.Tick - unit.LastExecuteTick <= 4;
            bool r2Catch = caughtHarpoon && (prevHarpoonState == VespaHarpoonState.ReturningWithDamage
                || (prevHarpoonState == VespaHarpoonState.Impaled && r2JustExecuted));

            if (curHarpoonState == VespaHarpoonState.ReturningWithDamage && unit.IsAlive)
            {
                Vector3 toHarpoon = activeProj != null
                    ? WorldScale.ToWorld(activeProj.Position) - casterGround
                    : (vv.HasLastImpaledPos ? vv.LastImpaledGroundPos - casterGround : casterRot * Vector3.forward);
                toHarpoon.y = 0f;
                if (toHarpoon.sqrMagnitude > 1e-4f)
                {
                    vv.HarpoonPoseFacing = toHarpoon.normalized;
                    vv.HasHarpoonPoseFacing = true;
                }
            }

            if (r2Catch)
            {
                if (!hidden && unit.IsAlive && !unit.IsStunned)
                    PlayVespaVoice(e, vv, VespaVoiceCatch, priority: 1);
                if (canStandPose)
                {
                    vv.HarpoonPoseMode = VespaHarpoonPoseMode.Catch;
                    vv.HarpoonPoseElapsed = 0f;
                    vv.HarpoonCatchRemaining = VespaHarpoonCatchHoldDuration;
                    if (!vv.HasHarpoonPoseFacing)
                    {
                        var fwd = casterRot * Vector3.forward;
                        fwd.y = 0f;
                        vv.HarpoonPoseFacing = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
                        vv.HasHarpoonPoseFacing = true;
                    }
                    e.ActionRemaining = 0f;
                }
                if (casterVisible)
                {
                    var catchFwd = vv.HasHarpoonPoseFacing ? vv.HarpoonPoseFacing : (casterRot * Vector3.forward);
                    var catchDir = catchFwd.sqrMagnitude > 1e-4f ? catchFwd.normalized : Vector3.forward;
                    var catchRot = Quaternion.LookRotation(-catchDir, Vector3.up);
                    // Spawn catch flash behind Vespa's outstretched back hand along the incoming harpoon line (-catchDir).
                    SpawnVespaLinearSlash(unit, casterGround + Vector3.up * 1.46f - catchDir * 0.65f, catchRot, 8, 1.35f);
                }
            }
            else if (caughtHarpoon)
            {
                if (!hidden && unit.IsAlive && !unit.IsStunned && unit.Casting == null && unit.Dash == null)
                {
                    PlayVespaVoice(e, vv, VespaVoiceCatch, priority: 0);
                    if (PlayFromStart(e, "lancer2_jump_end1", 1.6f * unit.TimeScale, unit.TimeScale))
                    {
                        e.ActionBaseRate = 1.6f;
                        e.ActionRemaining = 0.28f;
                        e.PlayOutRate = 1.6f;
                    }
                }
                if (casterVisible)
                    SpawnVespaLinearSlash(unit, HitPos(e, 1.1f), casterRot, 8, 1.25f);
            }

            bool harpoonPoseActing = false;
            if (curHarpoonState == VespaHarpoonState.ReturningWithDamage && canStandPose)
            {
                if (vv.HarpoonPoseMode != VespaHarpoonPoseMode.Recall)
                {
                    vv.HarpoonPoseMode = VespaHarpoonPoseMode.Recall;
                    vv.HarpoonPoseElapsed = 0f;
                    vv.HarpoonClenchFxSpawned = false;
                }
                else
                {
                    vv.HarpoonPoseElapsed += frameDt * unit.TimeScale;
                }
                vv.HarpoonCatchRemaining = 0f;
                e.ActionRemaining = 0f;
                if (vv.HasHarpoonPoseFacing && e.Transform != null)
                    e.Transform.rotation = Quaternion.LookRotation(vv.HarpoonPoseFacing, Vector3.up);
                // Golden trigger spark on Vespa's clenched left fist right as he snaps his hand closed to yank the harpoon!
                if (!vv.HarpoonClenchFxSpawned && vv.HarpoonPoseElapsed >= 0.06f && casterVisible)
                {
                    vv.HarpoonClenchFxSpawned = true;
                    var fistPos = vv.ComboPoseRig?.HandL != null
                        ? vv.ComboPoseRig.HandL.position
                        : casterGround + Vector3.up * 1.72f + (e.Transform != null ? e.Transform.rotation * new Vector3(-0.32f, 0f, 0.35f) : Vector3.zero);
                    SpawnVespaLinearSlash(unit, fistPos, e.Transform != null ? e.Transform.rotation : casterRot, 12, 0.72f);
                }
                SyncVespaHarpoonPoseClip(e);
                harpoonPoseActing = true;
            }
            else if (vv.HarpoonPoseMode == VespaHarpoonPoseMode.Catch && canStandPose && inHand && vv.HarpoonCatchRemaining > 0f)
            {
                vv.HarpoonPoseElapsed += frameDt * unit.TimeScale;
                vv.HarpoonCatchRemaining -= frameDt * unit.TimeScale;
                e.ActionRemaining = 0f;
                if (vv.HasHarpoonPoseFacing && e.Transform != null)
                    e.Transform.rotation = Quaternion.LookRotation(vv.HarpoonPoseFacing, Vector3.up);
                SyncVespaHarpoonPoseClip(e);
                harpoonPoseActing = true;
            }
            else if (vv.HarpoonPoseMode != VespaHarpoonPoseMode.None)
            {
                vv.HarpoonPoseMode = VespaHarpoonPoseMode.None;
                vv.HarpoonCatchRemaining = 0f;
                vv.HarpoonPoseElapsed = 0f;
                vv.HarpoonClenchFxSpawned = false;
            }

            if (showWorldHarpoon && vespaHarpoonModel != null)
            {
                if (vv.HarpoonWorldInstance == null)
                    vv.HarpoonWorldInstance = CreateAlignedHarpoon(vespaHarpoonModel, transform, unit.Id, vv.HarpoonMaterials);
                if (!vv.HarpoonWorldInstance.activeSelf) vv.HarpoonWorldInstance.SetActive(true);
                vv.HarpoonWorldInstance.transform.SetPositionAndRotation(worldPos, worldRot);
                vv.HarpoonWorldInstance.transform.localScale = harpoonScale;
            }
            else if (vv.HarpoonWorldInstance != null && vv.HarpoonWorldInstance.activeSelf)
            {
                vv.HarpoonWorldInstance.SetActive(false);
            }

            // One-shot T / T2 transition VFX (clean launch slash, thrust impact + cracks, authentic crimson blood rip-out).
            if (curHarpoonState != prevHarpoonState && unit.IsAlive)
            {
                if (curHarpoonState == VespaHarpoonState.FlyingOut && (showWorldHarpoon || casterVisible))
                {
                    var launchDir = showWorldHarpoon ? (flatRot * Vector3.forward) : (casterRot * Vector3.forward);
                    var launchOrigin = showWorldHarpoon ? worldPos : casterGround + Vector3.up * VespaHarpoonHeight;
                    // No competing 5m beam on throw so the flying 3D harpoon + aligned wake read as a single crisp projectile.
                    SpawnVespaLinearSlash(unit, launchOrigin + launchDir * 0.9f, Quaternion.LookRotation(launchDir), 8, 1.35f);
                }
                else if (curHarpoonState == VespaHarpoonState.Impaled && impaledVictim != null)
                {
                    var vGround = impaledVictim.Transform.position;
                    var vHit = HitPos(impaledVictim, 0.95f);
                    PlaySound(impaledVictim, "Vespa/vespa_r_hit");
                    SpawnVespaMdx(unit, AbilityVisual.VespaThrustImpactMdx, vHit, flatRot, 0.65f, 1.15f, 0.85f);
                    SpawnTimed(AbilityVisual.VespaSpearHitEffect, unit, -1, null, 2.4f, vGround, flatRot);
                    SpawnTimed(AbilityVisual.VespaCracksEffect, unit, -1, null, 2.4f, vGround, Quaternion.identity);
                    SpawnVespaCrossSlash(unit, vHit, flatRot, 10, 14, 1.80f);
                    if (ownShake) FollowCamera.Shake(7.5f, 0.24f);
                }
                else if (curHarpoonState == VespaHarpoonState.ReturningWithDamage)
                {
                    if (vv.HasLastImpaledPos && (showWorldHarpoon || IsPointVisible(WorldScale.ToSim(vv.LastImpaledGroundPos))))
                    {
                        var pullDir = showWorldHarpoon ? (flatRot * Vector3.forward) : (casterGround - vv.LastImpaledGroundPos);
                        pullDir.y = 0f;
                        SpawnVespaBlood(unit, vv.LastImpaledPos, pullDir, 2.2f);
                        SpawnVespaCrossSlash(unit, vv.LastImpaledPos, flatRot, 11, 15, 1.85f);
                        Entry ripVictim = vv.LastImpaledTargetId >= 0 && vv.LastImpaledTargetId < entries.Count
                            ? entries[vv.LastImpaledTargetId] : null;
                        PlaySound(ripVictim ?? e, "Vespa/vespa_r_rip");
                    }
                    if (casterVisible)
                        SpawnVespaLinearSlash(unit, HitPos(e, 1.15f), casterRot, 12, 1.30f);
                }
            }

            if (curHarpoonState != VespaHarpoonState.Impaled)
                vv.HasLastImpaledPos = false;

            // Continuous flying spear VFX: gae_bolg_proj_outline (CP3) + huskar_burning_spear_trail (CP3).
            bool flyingDamage = showWorldHarpoon && (comboDetached || curHarpoonState == VespaHarpoonState.FlyingOut || curHarpoonState == VespaHarpoonState.ReturningWithDamage);
            bool flyingAny = flyingDamage || (showWorldHarpoon && curHarpoonState == VespaHarpoonState.ReturningHarmless);
            float projClockMult = activeProj != null ? activeProj.Clock.Scale : 1f;
            bool destroyHarpoonFx = hidden || (activeProj != null && !showWorldHarpoon);

            if (curHarpoonState != prevHarpoonState && (curHarpoonState == VespaHarpoonState.FlyingOut
                || curHarpoonState == VespaHarpoonState.ReturningWithDamage
                || curHarpoonState == VespaHarpoonState.ReturningHarmless))
            {
                if (vv.HarpoonOutlineFx != null) { if (destroyHarpoonFx) vv.HarpoonOutlineFx.Destroy(); else vv.HarpoonOutlineFx.Stop(); vv.HarpoonOutlineFx = null; }
                if (vv.HarpoonTrailFx != null) { if (destroyHarpoonFx) vv.HarpoonTrailFx.Destroy(); else vv.HarpoonTrailFx.Stop(); vv.HarpoonTrailFx = null; }
                if (vv.HarpoonLightningFx != null) { if (destroyHarpoonFx) vv.HarpoonLightningFx.Destroy(); else vv.HarpoonLightningFx.Stop(); vv.HarpoonLightningFx = null; }
            }

            var flyFwd = flatRot * Vector3.forward;
            // gae_bolg_proj_outline has m_bDisableZBuffering=true and spans [-2.5m..+3.0m] around CP3:
            // offset CP3 -3.15m behind worldPos so lightning trails off the shaft/pommel without obscuring the 3D spearhead.
            var outlinePos = worldPos - flyFwd * 3.15f;
            SyncLoopEffect(ref vv.HarpoonOutlineFx, flyingDamage, AbilityVisual.VespaSpearOutlineEffect, unit.Id,
                outlinePos, flatRot, destroyOnEnd: destroyHarpoonFx);
            if (vv.HarpoonOutlineFx != null && vv.HarpoonOutlineFx.IsAlive)
            {
                vv.HarpoonOutlineFx.SetControlPoint(3, outlinePos, flatRot);
                vv.HarpoonOutlineFx.ClockMultiplier = projClockMult;
            }

            var trailPos = worldPos - flyFwd * 1.05f;
            bool spawnedTrail = SyncLoopEffect(ref vv.HarpoonTrailFx, flyingAny, AbilityVisual.VespaSpearTrailEffect, unit.Id,
                trailPos, flatRot, destroyOnEnd: destroyHarpoonFx);
            if (vv.HarpoonTrailFx != null && vv.HarpoonTrailFx.IsAlive)
            {
                if (spawnedTrail) vv.HarpoonTrailOrigin = trailPos;
                vv.HarpoonTrailFx.SetControlPoint(0, vv.HarpoonTrailOrigin, flatRot);
                vv.HarpoonTrailFx.SetControlPoint(1, trailPos + flyFwd * 8f, flatRot);
                vv.HarpoonTrailFx.SetControlPoint(3, trailPos, flatRot);
                vv.HarpoonTrailFx.ClockMultiplier = projClockMult;
            }

            SyncLoopEffect(ref vv.HarpoonLightningFx, flyingAny, AbilityVisual.VespaSpearLightningMdx, unit.Id,
                worldPos, flatRot, destroyOnEnd: destroyHarpoonFx, fx => fx.Scale = 0.85f);
            if (vv.HarpoonLightningFx != null && vv.HarpoonLightningFx.IsAlive)
                vv.HarpoonLightningFx.ClockMultiplier = projClockMult;

            return harpoonPoseActing;
        }

        static void SyncVespaHarpoonPoseClip(Entry e)
        {
            if (e.Animation == null) return;
            string resolved = ResolveClip(e.Animation, "lancer2_idle_true");
            if (resolved == null) return;
            if (e.Clip != resolved || !e.Animation.IsPlaying(resolved))
            {
                e.Clip = resolved;
                e.Animation.Play(resolved, PlayMode.StopAll);
            }
            var st = e.Animation[resolved];
            if (st != null)
            {
                st.wrapMode = WrapMode.ClampForever;
                st.speed = 0f;
                st.time = 0f;
                e.Bodygroups?.ApplyAt(st.clip, 0f);
            }
        }

        static void ApplyVespaHarpoonReturnPose(VespaComboPoseRig r, VespaHarpoonPoseMode mode, float elapsed, float catchRemaining)
        {
            if (r == null || r.Root == null || mode == VespaHarpoonPoseMode.None) return;
            var rr = r.Root.rotation;
            var fwd = rr * Vector3.forward; // +Z = toward enemy / incoming harpoon origin
            var up = rr * Vector3.up;
            var right = rr * Vector3.right;

            if (mode == VespaHarpoonPoseMode.Recall)
            {
                // Phase 1 (0..0.06s): raise left hand OPEN beside face ("Return to me.").
                // Phase 2 (0.06..0.14s): sharp single FIST CLENCH trigger yanking the harpoon out of the enemy!
                // Phase 3 (0.14..0.26s): smoothly pivot shoulder sideways (-76 deg) & sweep left arm behind (-Z) to receive.
                float raiseT = Mathf.Clamp01(elapsed / 0.06f);
                float raiseEase = 1f - (1f - raiseT) * (1f - raiseT);
                float clenchT = Mathf.Clamp01((elapsed - 0.055f) / 0.055f);
                float clenchEase = clenchT * clenchT * (3f - 2f * clenchT);
                float prepT = Mathf.Clamp01((elapsed - 0.14f) / 0.12f);
                float prepEase = prepT * prepT * (3f - 2f * prepT);

                if (prepEase > 0.001f)
                    RotateInRootSpace(r.Hips, r.Root, 0f, -76f * prepEase, 0f);

                float torsoYaw = Mathf.Lerp(-6f - 4f * clenchEase, 0f, prepEase) * raiseEase;
                float chestYaw = Mathf.Lerp(-8f - 4f * clenchEase, 0f, prepEase) * raiseEase;
                float headYaw = Mathf.Lerp((14f + 8f * clenchEase) * raiseEase, 70f, prepEase);
                RotateInRootSpace(r.Spine, r.Root, 0f, torsoYaw, 0f);
                RotateInRootSpace(r.Chest, r.Root, (-2f - clenchEase) * (1f - prepEase) * raiseEase, chestYaw, 0f);
                RotateInRootSpace(r.Head, r.Root, -2f * raiseEase, headYaw, 0f);

                var openUpper = new Vector3(-0.62f, -0.08f, 0.78f).normalized;
                var clenchUpper = new Vector3(-0.56f, -0.14f, 0.82f).normalized;
                var backUpper = new Vector3(-0.08f, 0.04f, -0.99f).normalized;

                var openLower = new Vector3(-0.26f, 0.80f, 0.54f).normalized;
                var clenchLower = new Vector3(-0.16f, 0.88f, 0.45f).normalized;
                var backLower = new Vector3(-0.03f, 0.02f, -0.998f).normalized;

                var openHand = new Vector3(-0.18f, 0.86f, 0.47f).normalized;
                var clenchHand = new Vector3(-0.10f, 0.90f, 0.42f).normalized;
                var backHand = Vector3.back;

                var uDir = Vector3.Slerp(Vector3.Slerp(openUpper, clenchUpper, clenchEase), backUpper, prepEase);
                var lDir = Vector3.Slerp(Vector3.Slerp(openLower, clenchLower, clenchEase), backLower, prepEase);
                var hDir = Vector3.Slerp(Vector3.Slerp(openHand, clenchHand, clenchEase), backHand, prepEase);

                AimBoneUp(r.UpperArmL, rr * uDir, raiseEase);
                AimBoneUp(r.LowerArmL, rr * lDir, raiseEase);
                AimBoneUp(r.HandL, rr * hDir, raiseEase);
                if (prepEase < 0.999f)
                    RotateInRootSpace(r.HandL, r.Root, 0f, Mathf.Lerp(-35f, -25f, clenchEase) * (1f - prepEase) * raiseEase, 0f);

                // Finger pose: open palm (+0.55) -> sharp tight fist clench (-0.35) on trigger!
                // (In lancer2_idle_true hand.L starts semi-curled: +angle around hand.L.right opens palm, -angle curls into fist.)
                float fistWeight = Mathf.Lerp(0.55f, -0.35f, clenchEase);
                ApplyLeftHandFist(r, fistWeight);

                BillowCoat(r, Mathf.Lerp(12f + 6f * clenchEase, 18f, prepEase) * raiseEase);
            }
            else if (mode == VespaHarpoonPoseMode.Catch)
            {
                // Sideways shoulder stance (-76 deg yaw): right shoulder toward enemy (+Z), head calmly glancing
                // over right shoulder at enemy (+Z), left arm stretched straight horizontally BEHIND him (-Z)
                // catching the flying harpoon mid-air with the blade pointing cleanly away along -Z!
                float snap = Mathf.Clamp01(elapsed / 0.06f);
                float snapEase = 1f - (1f - snap) * (1f - snap);
                float holdFrac = Mathf.Clamp01(catchRemaining / VespaHarpoonCatchHoldDuration);

                RotateInRootSpace(r.Hips, r.Root, 0f, -76f, 0f);
                RotateInRootSpace(r.Head, r.Root, -2f, 70f, 0f);

                var uDir = Vector3.Slerp(new Vector3(-0.35f, 0.06f, -0.93f).normalized, new Vector3(-0.08f, 0.04f, -0.99f).normalized, snapEase);
                var lDir = Vector3.Slerp(new Vector3(-0.14f, 0.10f, -0.98f).normalized, new Vector3(-0.03f, 0.02f, -0.998f).normalized, snapEase);
                AimBoneUp(r.UpperArmL, rr * uDir, 1f);
                AimBoneUp(r.LowerArmL, rr * lDir, 1f);
                AimBoneUp(r.HandL, -fwd, 1f);

                // Tightly grip the harpoon shaft in left fist!
                ApplyLeftHandFist(r, -0.32f);

                if (r.Harpoon != null && r.HandL != null)
                {
                    // Harpoon flew along -Z (from enemy +Z past Vespa to behind him -Z): blade (+X) points straight along -Z!
                    r.Harpoon.position = r.HandL.position + fwd * 0.14f - up * 0.025f;
                    r.Harpoon.rotation = Quaternion.LookRotation(right, up);
                }

                float coatAngle = Mathf.Lerp(16f, 24f, holdFrac);
                RotateInRootSpace(r.CoatL0, r.Root, coatAngle, 0f, -coatAngle * 0.6f);
                RotateInRootSpace(r.CoatL1, r.Root, coatAngle * 0.5f, 0f, -coatAngle * 0.25f);
                RotateInRootSpace(r.CoatR0, r.Root, coatAngle, 0f, coatAngle * 0.6f);
                RotateInRootSpace(r.CoatR1, r.Root, coatAngle * 0.5f, 0f, coatAngle * 0.25f);
            }
        }

        static void ApplyLeftHandFist(VespaComboPoseRig r, float openAmount)
        {
            if (r?.HandL == null || Mathf.Abs(openAmount) < 0.01f) return;
            // Verified on vespa.fbx: +angle around hand.L.right opens the semi-curled idle hand flat,
            // while -angle curls fingers tightly inward into a closed fist.
            var curlAxis = r.HandL.right;
            if (r.LeftFingers != null)
            {
                for (int i = 0; i < r.LeftFingers.Length; i++)
                {
                    var f = r.LeftFingers[i];
                    if (f == null) continue;
                    string n = f.name;
                    float baseDeg = n.Contains("intermediate") ? 88f : (n.Contains("distal") ? 68f : 76f);
                    f.rotation = Quaternion.AngleAxis(baseDeg * openAmount, curlAxis) * f.rotation;
                }
            }
            if (r.LeftThumb != null && openAmount < 0f)
            {
                var thumbAxis = r.HandL.forward;
                for (int i = 0; i < r.LeftThumb.Length; i++)
                {
                    var t = r.LeftThumb[i];
                    if (t != null) t.rotation = Quaternion.AngleAxis(-42f * openAmount, thumbAxis) * t.rotation;
                }
            }
        }

        static void AimBoneUp(Transform bone, Vector3 desiredWorldDir, float weight)
        {
            if (bone == null || weight <= 0.001f || desiredWorldDir.sqrMagnitude < 1e-6f) return;
            var delta = Quaternion.FromToRotation(bone.up, desiredWorldDir.normalized);
            if (weight < 0.999f) delta = Quaternion.Slerp(Quaternion.identity, delta, weight);
            bone.rotation = delta * bone.rotation;
        }

        static void SyncVespaSpeedLine(VespaLoadoutView vv, Entry e, bool active, Vector3 worldPos)
        {
            if (vv.FSpeedLine == null)
            {
                if (!active || e.Transform == null) return;
                var go = new GameObject("VespaFSpeedLine");
                go.transform.SetParent(e.Transform, worldPositionStays: false);
                go.transform.position = worldPos;
                var tr = go.AddComponent<TrailRenderer>();
                tr.time = 0.55f;
                tr.minVertexDistance = 0.08f;
                tr.numCapVertices = 2;
                tr.numCornerVertices = 2;
                tr.alignment = LineAlignment.View;
                tr.textureMode = LineTextureMode.Stretch;
                tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tr.receiveShadows = false;
                tr.widthCurve = new AnimationCurve(
                    new Keyframe(0f, 0.44f),
                    new Keyframe(0.35f, 0.24f),
                    new Keyframe(1f, 0.03f));
                var grad = new Gradient();
                grad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(1.00f, 0.98f, 0.72f), 0f),
                        new GradientColorKey(new Color(1.00f, 0.82f, 0.10f), 0.35f),
                        new GradientColorKey(new Color(0.95f, 0.58f, 0.02f), 1f),
                    },
                    new[]
                    {
                        new GradientAlphaKey(0.95f, 0f),
                        new GradientAlphaKey(0.75f, 0.45f),
                        new GradientAlphaKey(0f, 1f),
                    });
                tr.colorGradient = grad;
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    var mat = new Material(shader);
                    mat.SetFloat("_Surface", 1f);
                    mat.SetFloat("_Blend", 2f);
                    mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                    mat.SetFloat("_ZWrite", 0f);
                    mat.SetFloat("_Cull", 0f);
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.EnableKeyword("_BLENDMODE_ADD");
                    mat.renderQueue = 3000;
                    tr.sharedMaterial = mat;
                    vv.FSpeedLineMaterial = mat;
                }
                vv.FSpeedLine = tr;
            }

            if (!active)
            {
                vv.FSpeedLine.emitting = false;
                vv.FSpeedLine.Clear();
                vv.HasLastSpeedLinePos = false;
                return;
            }
            vv.FSpeedLine.transform.position = worldPos;
            if (vv.HasLastSpeedLinePos && (worldPos - vv.LastSpeedLinePos).sqrMagnitude > 36f)
                vv.FSpeedLine.Clear();
            vv.LastSpeedLinePos = worldPos;
            vv.HasLastSpeedLinePos = true;
            vv.FSpeedLine.emitting = true;
        }
    }
}
