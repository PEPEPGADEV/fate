using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const float VespaHarpoonHeight = 1.05f;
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
            int prevImpaledTargetId = vv.LastImpaledTargetId;
            var curHarpoonState = t?.State ?? VespaHarpoonState.InHand;
            bool caughtFromDash = curHarpoonState == VespaHarpoonState.InHand
                && prevHarpoonState == VespaHarpoonState.DashingTo;
            bool caughtHarpoon = curHarpoonState == VespaHarpoonState.InHand
                && (prevHarpoonState == VespaHarpoonState.ReturningWithDamage
                    || prevHarpoonState == VespaHarpoonState.ReturningHarmless
                    || prevHarpoonState == VespaHarpoonState.Impaled
                    || prevHarpoonState == VespaHarpoonState.Planted
                    || prevHarpoonState == VespaHarpoonState.DashingTo);
            vv.SeenHarpoonState = curHarpoonState;

            bool comboDetached = VespaCombo.Of(unit)?.HarpoonDetached == true;
            bool inHand = (t == null || curHarpoonState == VespaHarpoonState.InHand) && !comboDetached;
            if (vv.HarpoonRenderer != null)
            {
                bool showHand = !e.MeshHidden && inHand;
                if (vv.HarpoonRenderer.enabled != showHand) vv.HarpoonRenderer.enabled = showHand;
            }

            bool showWorldHarpoon = false;
            bool plantedVisible = false;
            Vector3 plantedGround = default;
            Vector3 worldPos = default;
            Quaternion worldRot = Quaternion.identity;
            Quaternion flatRot = Quaternion.identity;
            Vector3 harpoonScale = VespaHarpoonFlyingScale;
            Entry impaledVictim = null;
            Projectile activeProj = null;

            bool anchoredImpaled = t != null && (t.State == VespaHarpoonState.Impaled
                || (t.State == VespaHarpoonState.DashingTo && t.ImpaledTargetId >= 0 && t.ActiveProjectileId < 0));
            bool anchoredPlanted = t != null && (t.State == VespaHarpoonState.Planted
                || (t.State == VespaHarpoonState.DashingTo && t.ImpaledTargetId < 0 && t.ActiveProjectileId < 0));

            if (unit.IsAlive && comboDetached && VespaCombo.Of(unit) is VespaCombo vc)
            {
                ResolveVespaComboHarpoon(drawnWorld, unit, viewer, vc, out showWorldHarpoon, out worldPos, out worldRot, out flatRot, out harpoonScale, out activeProj);
            }
            else if (unit.IsAlive && t != null && !inHand)
            {
                if (anchoredImpaled)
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
                else if (anchoredPlanted)
                {
                    bool visible = viewer == null || unit.Team == viewer.Team || IsPointVisible(t.PlantedPosition);
                    if (visible)
                    {
                        plantedGround = WorldScale.ToWorld(t.PlantedPosition);
                        var dir = new Vector3(t.ImpaleDirection.X, 0f, t.ImpaleDirection.Y);
                        flatRot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : Quaternion.identity;
                        // Pitch steeply into the earth (+68 deg) so the spearhead buries into the ground with shaft towering upward.
                        worldRot = flatRot * Quaternion.Euler(68f, 0f, 0f);
                        worldPos = plantedGround + Vector3.up * 0.12f - (worldRot * Vector3.forward) * 1.15f;
                        harpoonScale = VespaHarpoonImpaledScale;
                        vv.LastImpaledPos = plantedGround + Vector3.up * 0.85f;
                        vv.LastImpaledGroundPos = plantedGround;
                        vv.LastImpaledTargetId = -1;
                        vv.HasLastImpaledPos = true;
                        showWorldHarpoon = true;
                        plantedVisible = true;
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

            // Harpoon Recall ("Return to me.") -> Catch -> Recovery poses: plays whenever Vespa is not busy with skills
            // (full-body sideways stance when idle; upper-body & left-arm overlay when running or auto-attacking).
            var hp = vv.HarpoonPose;
            bool canHarpoonPose = CanPlayVespaHarpoonPose(unit, hidden, e.Clip, e.ActionRemaining);
            bool isMoving = unitSpeed > RunThreshold;
            bool isAttacking = unit.AttackSwingRemaining > 0f
                || (e.ActionRemaining > 0f && (e.Clip == "attack_1" || e.Clip == "attack_2"
                    || e.Clip == "lancer2_attack_poke" || e.Clip == "lancer2_attack_thrash"));
            bool overlayMode = isMoving || isAttacking;
            bool r2JustExecuted = unit.LastExecuteAbility >= 0 && unit.LastExecuteAbility < unit.Abilities.Count
                && unit.Abilities[unit.LastExecuteAbility] is VespaTReturn
                && drawnWorld.Tick - unit.LastExecuteTick <= 4;
            bool r2Catch = caughtHarpoon && (prevHarpoonState == VespaHarpoonState.ReturningWithDamage
                || ((prevHarpoonState == VespaHarpoonState.Impaled || prevHarpoonState == VespaHarpoonState.Planted) && r2JustExecuted));

            float remFlightSec = -1f;
            if ((curHarpoonState == VespaHarpoonState.ReturningWithDamage
                    || curHarpoonState == VespaHarpoonState.ReturningHarmless) && unit.IsAlive)
            {
                if (overlayMode)
                {
                    var fwd = casterRot * Vector3.forward;
                    fwd.y = 0f;
                    if (fwd.sqrMagnitude > 1e-4f) { hp.Facing = fwd.normalized; hp.HasFacing = true; }
                }
                else
                {
                    Vector3 toHarpoon = activeProj != null
                        ? WorldScale.ToWorld(activeProj.Position) - casterGround
                        : (vv.HasLastImpaledPos ? vv.LastImpaledGroundPos - casterGround : casterRot * Vector3.forward);
                    toHarpoon.y = 0f;
                    if (toHarpoon.sqrMagnitude > 1e-4f)
                    {
                        hp.Facing = toHarpoon.normalized;
                        hp.HasFacing = true;
                    }
                }
                if (activeProj != null && curHarpoonState == VespaHarpoonState.ReturningWithDamage)
                {
                    float returnSpeed = t != null && t.ReturnSpeed > 1f ? t.ReturnSpeed : 6000f;
                    float projScale = activeProj.Clock.Scale > 0.01f ? activeProj.Clock.Scale : 1f;
                    float simDist = System.Numerics.Vector2.Distance(unit.Position, activeProj.Position);
                    remFlightSec = simDist / (returnSpeed * projScale);
                }
            }

            if (caughtFromDash)
            {
                if (!hidden && unit.IsAlive && !unit.IsStunned)
                    PlayVespaVoice(e, vv, VespaVoiceCatch, priority: 1);
                if (casterVisible)
                {
                    PlaySound(e, "Vespa/vespa_r_rip");
                    SpawnVespaCrossSlash(unit, HitPos(e, 1.0f), casterRot, 10, 14, 1.75f);
                }
            }
            else if (caughtHarpoon)
            {
                if (!hidden && unit.IsAlive && !unit.IsStunned && (r2Catch || canHarpoonPose))
                    PlayVespaVoice(e, vv, VespaVoiceCatch, priority: r2Catch ? 1 : 0);
                if (canHarpoonPose)
                {
                    // Snapshot live pose at the exact moment of arrival so short/mid-range and harmless catches blend with zero pop.
                    bool fromRecall = hp.Mode == VespaHarpoonPoseMode.Recall;
                    float entryGap = fromRecall ? Mathf.Clamp01(1f - hp.RecallProgress) : 1f;
                    hp.CatchEntryPose = hp.HasLastPose ? hp.LastPose : VespaHarpoonPose.Neutral;
                    hp.CatchBlendDuration = Mathf.Lerp(0.035f, 0.11f, entryGap);
                    if (!fromRecall) hp.MoveBlend = overlayMode ? 1f : 0f;
                    hp.Mode = VespaHarpoonPoseMode.Catch;
                    hp.Elapsed = 0f;
                    hp.CatchRemaining = VespaHarpoonCatchDuration;
                    hp.CatchFxPending = casterVisible;
                    if (!hp.HasFacing || overlayMode)
                    {
                        var fwd = casterRot * Vector3.forward;
                        fwd.y = 0f;
                        hp.Facing = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
                        hp.HasFacing = true;
                    }
                    if (!overlayMode || e.Clip == "lancer2_jump")
                        e.ActionRemaining = 0f;
                }
                else if (casterVisible)
                {
                    var catchFwd = hp.HasFacing ? hp.Facing : (casterRot * Vector3.forward);
                    var catchDir = catchFwd.sqrMagnitude > 1e-4f ? catchFwd.normalized : Vector3.forward;
                    var catchRot = Quaternion.LookRotation(-catchDir, Vector3.up);
                    SpawnVespaLinearSlash(unit, casterGround + Vector3.up * 1.46f - catchDir * 0.65f, catchRot, 8, 1.35f);
                }
            }

            bool harpoonPoseActing = false;
            float poseDt = frameDt * unit.TimeScale;
            float targetMoveBlend = overlayMode ? 1f : 0f;
            float moveBlendStep = poseDt > 0f ? poseDt / 0.14f : 1f;
            if (curHarpoonState == VespaHarpoonState.ReturningWithDamage && canHarpoonPose)
            {
                if (hp.Mode != VespaHarpoonPoseMode.Recall)
                {
                    hp.Mode = VespaHarpoonPoseMode.Recall;
                    hp.Elapsed = 0f;
                    hp.RecallProgress = 0f;
                    hp.MoveBlend = targetMoveBlend;
                    hp.ClenchFxSpawned = false;
                    hp.CatchFxPending = false;
                    hp.HasLastPose = false;
                }
                else
                {
                    hp.Elapsed += poseDt;
                    hp.MoveBlend = Mathf.MoveTowards(hp.MoveBlend, targetMoveBlend, moveBlendStep);
                }

                // Distance-adaptive normalized Recall progress (0..1): finishes all transitional frames cleanly at every range.
                float totalEst = remFlightSec >= 0f ? Mathf.Max(0.14f, hp.Elapsed + remFlightSec) : 0.26f;
                float targetP = Mathf.Clamp01(hp.Elapsed / totalEst);
                float maxStep = poseDt / 0.13f;
                float minStep = poseDt / 0.45f;
                hp.RecallProgress = Mathf.Clamp01(Mathf.Max(
                    hp.RecallProgress + minStep * 0.25f,
                    Mathf.MoveTowards(hp.RecallProgress, targetP, maxStep)));

                hp.CatchRemaining = 0f;
                harpoonPoseActing = ApplyHarpoonPoseStandingOrOverlay(e, hp, unit.TimeScale, casterRot, poseDt, overlayMode);
            }
            else if (hp.Mode == VespaHarpoonPoseMode.Catch && canHarpoonPose && inHand && hp.CatchRemaining > 0f)
            {
                hp.Elapsed += poseDt;
                hp.CatchRemaining -= poseDt;
                hp.MoveBlend = Mathf.MoveTowards(hp.MoveBlend, targetMoveBlend, moveBlendStep);
                harpoonPoseActing = ApplyHarpoonPoseStandingOrOverlay(e, hp, unit.TimeScale, casterRot, poseDt, overlayMode);
            }
            else if (hp.Mode != VespaHarpoonPoseMode.None)
            {
                hp.Reset(hideRig: true);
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

            // One-shot T / T2 transition VFX (clean launch slash, impale / ground plant cracks, rip-out FX).
            bool harpoonStateChanged = curHarpoonState != prevHarpoonState;
            bool impaleTargetSwitched = curHarpoonState == VespaHarpoonState.Impaled && t != null && t.ImpaledTargetId != prevImpaledTargetId;
            if ((harpoonStateChanged || impaleTargetSwitched) && unit.IsAlive)
            {
                if (harpoonStateChanged && curHarpoonState == VespaHarpoonState.FlyingOut && (showWorldHarpoon || casterVisible))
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
                else if (harpoonStateChanged && curHarpoonState == VespaHarpoonState.Planted && plantedVisible)
                {
                    PlayPositionalSound("Vespa/vespa_r_hit", plantedGround, unit.TimeScale, unit.Id);
                    SpawnVespaMdx(unit, AbilityVisual.VespaThrustImpactMdx, plantedGround + Vector3.up * 0.45f, flatRot, 0.72f, 1.15f, 0.85f);
                    SpawnTimed(AbilityVisual.VespaSpearHitEffect, unit, -1, null, 2.4f, plantedGround, flatRot);
                    SpawnTimed(AbilityVisual.VespaCracksEffect, unit, -1, null, 2.4f, plantedGround, Quaternion.identity);
                    SpawnVespaCrossSlash(unit, plantedGround + Vector3.up * 0.65f, flatRot, 10, 14, 1.65f);
                    if (ownShake) FollowCamera.Shake(5.5f, 0.18f);
                }
                else if (harpoonStateChanged && curHarpoonState == VespaHarpoonState.ReturningWithDamage)
                {
                    if (vv.HasLastImpaledPos && (showWorldHarpoon || IsPointVisible(WorldScale.ToSim(vv.LastImpaledGroundPos))))
                    {
                        var pullDir = showWorldHarpoon ? (flatRot * Vector3.forward) : (casterGround - vv.LastImpaledGroundPos);
                        pullDir.y = 0f;
                        if (vv.LastImpaledTargetId >= 0)
                        {
                            SpawnVespaBlood(unit, vv.LastImpaledPos, pullDir, 2.2f);
                            Entry ripVictim = vv.LastImpaledTargetId < entries.Count ? entries[vv.LastImpaledTargetId] : null;
                            PlaySound(ripVictim ?? e, "Vespa/vespa_r_rip");
                        }
                        else
                        {
                            SpawnTimed(AbilityVisual.VespaCracksEffect, unit, -1, null, 1.8f, vv.LastImpaledGroundPos, Quaternion.identity);
                            PlayPositionalSound("Vespa/vespa_r_rip", vv.LastImpaledGroundPos, unit.TimeScale, unit.Id);
                        }
                        SpawnVespaCrossSlash(unit, vv.LastImpaledPos, flatRot, 11, 15, 1.85f);
                    }
                    if (casterVisible)
                        SpawnVespaLinearSlash(unit, HitPos(e, 1.15f), casterRot, 12, 1.30f);
                }
            }

            if (curHarpoonState != VespaHarpoonState.Impaled
                && curHarpoonState != VespaHarpoonState.Planted
                && curHarpoonState != VespaHarpoonState.DashingTo)
                vv.HasLastImpaledPos = false;

            // Continuous flying spear VFX: gae_bolg_proj_outline (CP3) + huskar_burning_spear_trail (CP3).
            bool flyingOutgoing = curHarpoonState == VespaHarpoonState.FlyingOut
                || (curHarpoonState == VespaHarpoonState.DashingTo && t != null && t.ActiveProjectileId >= 0);
            bool flyingDamage = showWorldHarpoon && (comboDetached || flyingOutgoing || curHarpoonState == VespaHarpoonState.ReturningWithDamage);
            bool flyingAny = flyingDamage || (showWorldHarpoon && curHarpoonState == VespaHarpoonState.ReturningHarmless);
            bool lightningAny = flyingAny || (showWorldHarpoon && anchoredPlanted);
            float projClockMult = activeProj != null ? activeProj.Clock.Scale : 1f;
            bool destroyHarpoonFx = hidden || (activeProj != null && !showWorldHarpoon);

            if (curHarpoonState != prevHarpoonState && (curHarpoonState == VespaHarpoonState.FlyingOut
                || curHarpoonState == VespaHarpoonState.ReturningWithDamage
                || curHarpoonState == VespaHarpoonState.ReturningHarmless
                || curHarpoonState == VespaHarpoonState.Planted))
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

            var lightningPos = anchoredPlanted ? worldPos + (worldRot * Vector3.forward) * 0.35f : worldPos;
            var lightningRot = anchoredPlanted ? worldRot : flatRot;
            float lightningScale = anchoredPlanted ? 0.52f : 0.85f;
            SyncLoopEffect(ref vv.HarpoonLightningFx, lightningAny, AbilityVisual.VespaSpearLightningMdx, unit.Id,
                lightningPos, lightningRot, destroyOnEnd: destroyHarpoonFx, fx => fx.Scale = lightningScale);
            if (vv.HarpoonLightningFx != null && vv.HarpoonLightningFx.IsAlive)
                vv.HarpoonLightningFx.ClockMultiplier = projClockMult;

            return harpoonPoseActing;
        }

        static bool ApplyHarpoonPoseStandingOrOverlay(
            Entry e, VespaHarpoonPoseState hp, float unitTimeScale, Quaternion casterRot, float poseDt, bool overlayMode)
        {
            if (!overlayMode)
            {
                e.ActionRemaining = 0f;
                if (hp.HasFacing && e.Transform != null)
                {
                    var targetRot = Quaternion.LookRotation(hp.Facing, Vector3.up);
                    float turnT = poseDt > 0f ? 1f - Mathf.Exp(-26f * poseDt) : 1f;
                    e.Transform.rotation = Quaternion.Slerp(e.Transform.rotation, targetRot, turnT);
                }
                SyncVespaHarpoonPoseClip(e, unitTimeScale);
                return true;
            }
            if (e.Clip == "lancer2_jump") e.ActionRemaining = 0f;
            var fwd = casterRot * Vector3.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude > 1e-4f) { hp.Facing = fwd.normalized; hp.HasFacing = true; }
            return false;
        }

        static void SyncVespaHarpoonPoseClip(Entry e, float unitTimeScale)
        {
            if (e.Animation == null) return;
            string resolved = ResolveClip(e.Animation, "lancer2_idle_true");
            if (resolved == null) return;
            var st = e.Animation[resolved];
            if (st != null)
            {
                st.wrapMode = WrapMode.Loop;
                st.speed = 0f;
                st.time = 0f;
            }
            if (e.Clip != resolved || !e.Animation.IsPlaying(resolved))
            {
                float fade = !string.IsNullOrEmpty(e.Clip) ? ViewClock.ScaledCrossFade(0.08f, unitTimeScale) : 0f;
                e.Clip = resolved;
                if (fade > 0f) e.Animation.CrossFade(resolved, fade);
                else e.Animation.Play(resolved, PlayMode.StopAll);
            }
            if (st != null)
                e.Bodygroups?.ApplyAt(st.clip, 0f);
        }

        sealed class VespaHarpoonHandRig
        {
            public GameObject Root;
            public Transform StarGlint;
            public Transform EnergyRing;
            public Transform[] Motes;
            public bool Visible;
        }

        static Mesh harpoonHandRingMesh;

        static void DisposeSharedHarpoonHandAssets()
        {
            if (harpoonHandRingMesh != null) { Destroy(harpoonHandRingMesh); harpoonHandRingMesh = null; }
        }

        static void HideVespaHarpoonHandRig(VespaHarpoonPoseState st)
        {
            if (st?.HandRig != null && st.HandRig.Visible)
            {
                st.HandRig.Visible = false;
                if (st.HandRig.Root != null) st.HandRig.Root.SetActive(false);
            }
        }

        static void CleanupVespaHarpoonPose(VespaLoadoutView vv)
        {
            if (vv?.HarpoonPose == null) return;
            var rig = vv.HarpoonPose.HandRig;
            if (rig != null)
            {
                if (rig.Root != null) Destroy(rig.Root);
                vv.HarpoonPose.HandRig = null;
            }
            vv.HarpoonPose.Reset(hideRig: false);
        }

        static VespaHarpoonHandRig EnsureVespaHarpoonHandRig(Entry e, VespaHarpoonPoseState st)
        {
            if (st.HandRig != null) return st.HandRig;
            if (e?.Transform == null || !EnsureRendSpaceAssets()) return null;
            if (harpoonHandRingMesh == null)
                harpoonHandRingMesh = BuildMangTorusMesh(1f, 0.09f, 24, 8);

            var root = new GameObject("VespaHarpoonHandFx");
            root.transform.SetParent(e.Transform, false);

            var star = new GameObject("PalmStarGlint").transform;
            star.SetParent(root.transform, false);
            AddRendQuad(star, "Core", rendGlintMesh, rendHotMat, Quaternion.identity, Vector3.one);
            AddRendQuad(star, "Halo", rendGlintMesh, rendGoldMat, Quaternion.Euler(0f, 0f, 45f), Vector3.one * 0.72f);

            var ring = new GameObject("PalmEnergyRing").transform;
            ring.SetParent(root.transform, false);
            AddRendQuad(ring, "Torus", harpoonHandRingMesh, rendGoldMat, Quaternion.Euler(0f, 90f, 0f), Vector3.one);

            var motes = new Transform[VespaHarpoonHandMoteCount];
            for (int i = 0; i < VespaHarpoonHandMoteCount; i++)
            {
                var mote = new GameObject($"Spark_{i}").transform;
                mote.SetParent(root.transform, false);
                AddRendQuad(mote, "Glint", rendGlintMesh, (i % 2 == 0) ? rendHotMat : rendGoldMat, Quaternion.identity, Vector3.one);
                motes[i] = mote;
            }

            root.SetActive(false);
            st.HandRig = new VespaHarpoonHandRig { Root = root, StarGlint = star, EnergyRing = ring, Motes = motes };
            return st.HandRig;
        }

        static void UpdateVespaHarpoonHandRig(Entry e, VespaHarpoonPoseState st, VespaComboPoseRig rig)
        {
            var handRig = EnsureVespaHarpoonHandRig(e, st);
            if (handRig == null || rig.HandL == null) return;

            var cam = Camera.main;
            var camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
            var fwd = rig.Root.rotation * Vector3.forward;
            Vector3 palmPos = rig.HandL.position + rig.HandL.up * 0.06f;

            float starScale = 0f, ringRadius = 0f, moteRadius = 0f, moteScale = 0f;
            float spinDeg = st.Elapsed * 220f;
            Quaternion ringRot = Quaternion.LookRotation(fwd, Vector3.up);

            if (st.Mode == VespaHarpoonPoseMode.Recall)
            {
                float p = st.RecallProgress;
                if (p < VespaHarpoonClenchTriggerT)
                {
                    // Phase A: Summoning gather — golden star blooms & ring/motes converge inward into Vespa's open palm!
                    float gather = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((p - 0.06f) / (VespaHarpoonClenchTriggerT - 0.06f)));
                    starScale = Mathf.Lerp(0.06f, 0.36f, gather) * (0.90f + 0.14f * Mathf.Sin(st.Elapsed * 38f));
                    ringRadius = Mathf.Lerp(0.32f, 0.09f, gather);
                    moteRadius = Mathf.Lerp(0.38f, 0.07f, gather);
                    moteScale = Mathf.Lerp(0.04f, 0.095f, gather);
                    ringRot = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, 0f, spinDeg);
                }
                else
                {
                    // Phase B: Sharp clench trigger flash -> expanding shock ring + lingering catch-ready golden ember.
                    float burst = Mathf.Clamp01((p - VespaHarpoonClenchTriggerT) / 0.28f);
                    float flash = Mathf.Pow(1f - burst, 1.8f);
                    float readyPulse = 0.14f * (0.85f + 0.15f * Mathf.Sin(st.Elapsed * 32f));
                    starScale = Mathf.Max(readyPulse, 0.56f * flash);
                    ringRadius = burst < 0.98f ? Mathf.Lerp(0.08f, 0.44f, 1f - (1f - burst) * (1f - burst)) * (1f - burst * 0.85f) : 0f;
                    moteRadius = Mathf.Lerp(0.06f, 0.42f, burst);
                    moteScale = 0.105f * flash;
                    ringRot = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, 0f, -spinDeg * 1.4f);
                }
            }
            else if (st.Mode == VespaHarpoonPoseMode.Catch)
            {
                // Phase C: Crisp catch shockwave flash right on HandL as harpoon locks into his fist, fading cleanly away.
                float k = Mathf.Clamp01(st.Elapsed / 0.24f);
                if (k < 0.99f)
                {
                    float decay = Mathf.Pow(1f - k, 2.0f);
                    float expand = 1f - (1f - k) * (1f - k);
                    starScale = 0.64f * decay;
                    ringRadius = Mathf.Lerp(0.11f, 0.50f, expand) * (1f - k * 0.78f);
                    moteRadius = Mathf.Lerp(0.08f, 0.46f, expand);
                    moteScale = 0.11f * decay;
                    ringRot = Quaternion.LookRotation(-fwd, Vector3.up) * Quaternion.Euler(0f, 0f, spinDeg * 1.6f);
                }
            }

            if (starScale <= 0.01f && ringRadius <= 0.01f && moteScale <= 0.005f)
            {
                HideVespaHarpoonHandRig(st);
                return;
            }

            if (!handRig.Visible) { handRig.Visible = true; handRig.Root.SetActive(true); }
            handRig.Root.transform.SetPositionAndRotation(palmPos, Quaternion.identity);

            if (handRig.StarGlint != null)
            {
                bool showStar = starScale > 0.01f;
                if (handRig.StarGlint.gameObject.activeSelf != showStar) handRig.StarGlint.gameObject.SetActive(showStar);
                if (showStar)
                {
                    handRig.StarGlint.rotation = camRot * Quaternion.Euler(0f, 0f, spinDeg * 0.45f);
                    handRig.StarGlint.localScale = Vector3.one * starScale;
                }
            }
            if (handRig.EnergyRing != null)
            {
                bool showRing = ringRadius > 0.01f;
                if (handRig.EnergyRing.gameObject.activeSelf != showRing) handRig.EnergyRing.gameObject.SetActive(showRing);
                if (showRing)
                {
                    handRig.EnergyRing.rotation = ringRot;
                    handRig.EnergyRing.localScale = Vector3.one * ringRadius;
                }
            }
            if (handRig.Motes != null)
            {
                bool showMotes = moteScale > 0.005f;
                var basisRight = ringRot * Vector3.right;
                var basisUp = ringRot * Vector3.up;
                var basisFwd = ringRot * Vector3.forward;
                for (int i = 0; i < handRig.Motes.Length; i++)
                {
                    var mote = handRig.Motes[i];
                    if (mote == null) continue;
                    if (mote.gameObject.activeSelf != showMotes) mote.gameObject.SetActive(showMotes);
                    if (!showMotes) continue;

                    float ang = (i * (Mathf.PI * 2f / VespaHarpoonHandMoteCount)) + st.Elapsed * 9.5f;
                    float zJitter = Mathf.Sin(ang * 2f + i) * moteRadius * 0.25f;
                    mote.position = palmPos + (basisRight * Mathf.Cos(ang) + basisUp * Mathf.Sin(ang)) * moteRadius + basisFwd * zJitter;
                    mote.rotation = camRot * Quaternion.Euler(0f, 0f, spinDeg + i * 37f);
                    mote.localScale = Vector3.one * (moteScale * (0.80f + 0.35f * ((i % 2 == 0) ? 1f : 0.7f)));
                }
            }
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
