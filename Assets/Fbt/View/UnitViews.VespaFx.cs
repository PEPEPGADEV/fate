using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        VfxPlayer.Effect SpawnVespaMdx(Unit unit, string path, Vector3 pos, Quaternion rot, float scale, float speedMult, float visibleDuration)
        {
            var fx = SpawnTimed(path, unit, -1, null, visibleDuration, pos, rot, destroyImmediate: true);
            if (fx == null) return null;
            fx.Scale = scale;
            fx.BindClock(unit.Id, speedMult);
            if (timedEffects.Count > 0 && timedEffects[timedEffects.Count - 1].Effect == fx)
                timedEffects[timedEffects.Count - 1].BaseClockMultiplier = speedMult;
            return fx;
        }

        void SpawnVespaLinearSlash(Unit unit, Vector3 pos, Quaternion rot, int sequenceIndex, float scale)
        {
            var fx = VfxPlayer.Play(AbilityVisual.VespaLinearSlashMdx, pos, rot);
            if (fx == null) return;
            fx.SetSequence(sequenceIndex);
            fx.Scale = scale;
            fx.BindClock(unit.Id);
        }

        void SpawnVespaCrossSlash(Unit unit, Vector3 pos, Quaternion rot, int seqA, int seqB, float scale)
        {
            SpawnVespaLinearSlash(unit, pos, rot, seqA, scale);
            SpawnVespaLinearSlash(unit, pos, rot, seqB, scale);
        }

        static void ResolveVespaDashLine(
            Simulation drawnWorld,
            Unit unit,
            Vector3 startGround,
            Vector3 fallbackForward,
            float defaultLength,
            float heightOffset,
            out Vector3 startPos,
            out Vector3 endPos,
            out Quaternion slopeRot,
            out float length3D)
        {
            var flatFwd = new Vector3(fallbackForward.x, 0f, fallbackForward.z);
            flatFwd = flatFwd.sqrMagnitude > 1e-6f ? flatFwd.normalized : Vector3.forward;

            var startSim = WorldScale.ToSim(startGround);
            System.Numerics.Vector2 endSim;
            if (unit.Dash != null)
            {
                endSim = unit.Dash.Destination;
                if (unit.Dash.Params.TerrainMode == DashTerrainMode.Stop
                    && drawnWorld?.Nav != null && drawnWorld.Nav.IsLoaded
                    && !drawnWorld.Nav.TraceDashSegment(startSim, endSim, out var safeEnd))
                {
                    endSim = safeEnd;
                }
            }
            else
            {
                endSim = startSim + new System.Numerics.Vector2(flatFwd.x, flatFwd.z) * (defaultLength / WorldScale.MetersPerUnit);
            }

            var endGround = WorldScale.ToWorld(endSim);
            float maxLift = 0f;
            for (int s = 1; s <= 3; s++)
            {
                float frac = s * 0.25f;
                float sx = Mathf.Lerp(startGround.x, endGround.x, frac);
                float sz = Mathf.Lerp(startGround.z, endGround.z, frac);
                float groundY = WorldScale.GroundY(sx, sz);
                float lineY = Mathf.Lerp(startGround.y, endGround.y, frac);
                if (groundY - lineY > maxLift) maxLift = groundY - lineY;
            }

            float lift = heightOffset + maxLift;
            startPos = startGround + Vector3.up * lift;
            endPos = endGround + Vector3.up * lift;
            var delta = endPos - startPos;
            length3D = delta.magnitude;
            if (length3D < 0.45f)
            {
                // Point-blank wall dash: keep a short readable slash right in front without piercing deep into the wall.
                length3D = 1.2f;
                endPos = startPos + flatFwd * length3D;
                delta = endPos - startPos;
            }
            slopeRot = Quaternion.LookRotation(delta / length3D, Vector3.up);
        }

        void SpawnVespaPierceLine(Unit unit, Vector3 origin, Vector3 tip, Quaternion rot, float duration)
        {
            var fx = SpawnTimed(AbilityVisual.VespaPierceEffect, unit, -1, null, duration, origin, rot);
            if (fx != null)
            {
                fx.SetControlPoint(0, origin, rot);
                fx.SetControlPoint(1, origin, rot);
                fx.SetControlPoint(5, tip, rot);
            }
        }

        void SpawnVespaPierce(Unit unit, Vector3 startGround, Vector3 forward, float lengthMeters, float duration)
        {
            var dir = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.forward;
            var origin = startGround + Vector3.up * VespaHarpoonHeight;
            var tip = origin + dir * lengthMeters;
            var rot = Quaternion.LookRotation(dir, Vector3.up);
            SpawnVespaPierceLine(unit, origin, tip, rot, duration);
        }

        void SpawnVespaDashSlash(Unit unit, Vector3 startPos, Vector3 endPos, Quaternion rot, float duration)
        {
            var fx = SpawnTimed(AbilityVisual.VespaDashSlashEffect, unit, -1, null, duration, startPos, rot);
            if (fx != null)
            {
                fx.SetControlPoint(2, startPos, rot);
                fx.SetControlPoint(3, endPos, rot);
            }
        }

        void SpawnVespaBlood(Unit unit, Vector3 hitPos, Vector3 sprayDir, float duration)
        {
            var dir = sprayDir.sqrMagnitude > 1e-6f ? sprayDir.normalized : Vector3.forward;
            // phantom_assassin_crit_impact sprays arterial blood along -CP1.Forward, so aim CP1 opposite sprayDir.
            var cp1Rot = Quaternion.LookRotation(-dir);
            var fx = SpawnTimed(AbilityVisual.VespaBloodBurstEffect, unit, -1, null, duration, hitPos, cp1Rot);
            if (fx != null)
            {
                fx.SetControlPoint(0, hitPos, cp1Rot);
                fx.SetControlPoint(1, hitPos, cp1Rot);
            }
        }

        void ShowVespaBlink(Entry e, Unit unit, System.Numerics.Vector2 fromSim, bool fromVisible, bool hidden)
        {
            if (VespaF.Of(unit) == null) return;
            var fromWorld = WorldScale.ToWorld(fromSim);
            var facing = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
            var rot = facing.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(facing.normalized, Vector3.up) : Quaternion.identity;
            if (!hidden) PlaySound(e, "Vespa/vespa_dash_1_1");
            else if (fromVisible) PlayPositionalSound("Vespa/vespa_dash_1_1", fromWorld, unit.TimeScale, unit.Id);
            if (fromVisible)
            {
                SpawnTimed(AbilityVisual.VespaDashBlinkEffect, unit, -1, null, 1.5f, fromWorld, rot);
                var t = VespaT.Of(unit);
                bool hideHarpoon = t != null && t.State != VespaHarpoonState.InHand;
                string clip = !string.IsNullOrEmpty(e.Clip) ? e.Clip : "lancer2_walk1";
                float clipTime = e.Animation != null && e.Animation[clip] is AnimationState st && st.length > 0f
                    ? Mathf.Repeat(st.time, st.length) : 0f;
                SpawnIkkiAfterimage(
                    e.ModelPrefab != null ? e.ModelPrefab : (vespaModel != null ? vespaModel : unitModel),
                    fromWorld, rot, clip, clipTime, unit.Id, unit.TimeScale,
                    animRate: 0f, freezeDuration: 0.12f, startAlpha: 0.80f, fadeDelay: 0f, fadeDuration: 0.55f,
                    tint: new Color(1.30f, 1.18f, 0.72f, 1f),
                    hideHarpoon: hideHarpoon,
                    glow: new Color(1.75f, 1.32f, 0.14f, 0.90f));
            }
            if (!hidden && e.Transform != null)
                SpawnTimed(AbilityVisual.VespaDashBlinkEffect, unit, -1, null, 1.5f, e.Transform.position, rot);
        }

        void ShowVespaAfterimages(Entry e, int entryIndex, Unit unit, bool hidden)
        {
            if (unit.Loadout != Loadouts.Vespa && VespaF.Of(unit) == null) return;
            var vv = EnsureVespa(e);
            var f = VespaF.Of(unit);
            bool active = !hidden && unit.IsAlive && ((f != null && f.BuffActive) || LightningFastModifier.Of(unit) != null);
            if (!active)
            {
                vv.AfterimageAccum = 0f;
                vv.AfterimageHasPos = false;
                return;
            }

            if (!vv.AfterimageHasPos)
            {
                vv.AfterimageLastPos = e.Transform.position;
                vv.AfterimageHasPos = true;
                vv.AfterimageAccum = 0.045f;
            }
            bool canTrail = !unit.IsStunned && unit.Dash == null && !unit.IsInvisible && !e.MeshHidden
                && unit.Casting == null && unit.LockRemaining <= 0f;
            if (canTrail && frameDt > 0f)
            {
                vv.AfterimageAccum += frameDt * unit.TimeScale;
                if (vv.AfterimageAccum >= 0.085f)
                {
                    vv.AfterimageAccum %= 0.085f;
                    var currPos = e.Transform.position;
                    float dx = currPos.x - vv.AfterimageLastPos.x;
                    float dz = currPos.z - vv.AfterimageLastPos.z;
                    float distSq = dx * dx + dz * dz;
                    bool walkClip = e.Clip == "lancer2_walk1" || e.Clip == "lancer2_walk";
                    if (distSq > 0.0025f && distSq <= 16f && walkClip)
                    {
                        var walkState = e.Animation != null ? e.Animation[e.Clip] : null;
                        float clipTime = walkState != null && walkState.length > 0f ? Mathf.Repeat(walkState.time, walkState.length) : 0f;
                        var t = VespaT.Of(unit);
                        bool hideHarpoon = t != null && t.State != VespaHarpoonState.InHand;
                        SpawnIkkiAfterimage(
                            e.ModelPrefab != null ? e.ModelPrefab : (vespaModel != null ? vespaModel : unitModel),
                            currPos,
                            e.Transform.rotation,
                            e.Clip,
                            clipTime,
                            entryIndex,
                            unit.TimeScale,
                            animRate: 1.5f,
                            freezeDuration: 0.08f,
                            startAlpha: 0.72f,
                            fadeDelay: 0f,
                            fadeDuration: 0.75f,
                            tint: new Color(1.30f, 1.18f, 0.72f, 1f),
                            hideHarpoon: hideHarpoon,
                            glow: new Color(1.75f, 1.32f, 0.14f, 0.85f));
                    }
                    vv.AfterimageLastPos = currPos;
                }
            }
            else if (!canTrail)
            {
                vv.AfterimageLastPos = e.Transform.position;
            }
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
            {
                harpoonHandRingMesh = BuildMangTorusMesh(1f, 0.09f, 24, 8);
                if (harpoonHandRingMesh != null && (harpoonHandRingMesh.colors == null || harpoonHandRingMesh.colors.Length == 0))
                {
                    var cols = new Color[harpoonHandRingMesh.vertexCount];
                    for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
                    harpoonHandRingMesh.colors = cols;
                }
            }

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
                var shader = ResolveShinParticleShader();
                if (shader != null)
                {
                    var mat = new Material(shader) { renderQueue = 3000 };
                    mat.SetTexture("_MainTex", Texture2D.whiteTexture);
                    mat.SetColor("_Tint", Color.white);
                    mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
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

        void PushVespaGroundIndicators(Entry e, Simulation drawnWorld, Unit unit, bool hidden, Unit viewer)
        {
            if (unit == null || !unit.IsAlive) return;
            bool sameTeam = viewer == null || unit.Team == viewer.Team;
            var unitG = e?.Transform != null
                ? new Vector3(e.Transform.position.x, WorldScale.GroundY(e.Transform.position.x, e.Transform.position.z), e.Transform.position.z)
                : WorldScale.ToWorld(unit.Position);

            // 1. R / R2 / D anchored harpoon tether + planted ground timer (electric lemon-gold, warning red near/past 2000u)
            if (VespaT.Of(unit) is VespaT vt && vt.IsAnchoredOut
                && vt.TryGetAnchorPosition(drawnWorld, out var anchorSim, out var victim))
            {
                bool anchorVis = sameTeam
                    || (victim != null
                        ? (victim.Id >= 0 && victim.Id < entries.Count && !entries[victim.Id].HiddenByFog)
                        : IsPointVisible(anchorSim));
                if (sameTeam || !hidden || anchorVis)
                {
                    Vector3 anchorG = (victim != null && victim.Id >= 0 && victim.Id < entries.Count
                        && entries[victim.Id].Transform != null && !entries[victim.Id].HiddenByFog)
                        ? new Vector3(entries[victim.Id].Transform.position.x,
                            WorldScale.GroundY(entries[victim.Id].Transform.position.x, entries[victim.Id].Transform.position.z),
                            entries[victim.Id].Transform.position.z)
                        : WorldScale.ToWorld(anchorSim);

                    float dist = System.Numerics.Vector2.Distance(unit.Position, anchorSim);
                    float maxRange = Mathf.Max(1f, vt.ReturnMaxRange);
                    float ratio = dist / maxRange;

                    if (ratio > 1.0f)
                    {
                        PushGroundCorridorDecal(
                            unitG, anchorG, simWidth: 78f,
                            new Color(0.92f, 0.12f, 0.12f, 0.52f),
                            new Color(2.35f, 0.22f, 0.20f, 0.76f),
                            dashed: true);
                    }
                    else if (ratio >= 0.80f)
                    {
                        float warn = Mathf.Clamp01((ratio - 0.80f) / 0.20f);
                        float pulse = 0.86f + 0.14f * Mathf.Sin(Time.time * 15f);
                        PushGroundCorridorDecal(
                            unitG, anchorG, simWidth: 90f,
                            Color.Lerp(new Color(0.96f, 0.84f, 0.08f, 0.58f), new Color(0.98f, 0.22f, 0.10f, 0.74f), warn),
                            Color.Lerp(new Color(2.35f, 2.15f, 0.32f, 0.84f), new Color(2.90f * pulse, 0.52f * pulse, 0.14f * pulse, 0.94f), warn),
                            dashed: false);
                    }
                    else
                    {
                        PushGroundCorridorDecal(
                            unitG, anchorG, simWidth: 84f,
                            new Color(0.96f, 0.84f, 0.08f, 0.52f),
                            new Color(2.35f, 2.15f, 0.32f, 0.82f),
                            dashed: false);
                    }

                    if (vt.State == VespaHarpoonState.Planted && (sameTeam || anchorVis))
                    {
                        float frac = vt.ImpaleDuration > 1e-4f ? Mathf.Clamp01(vt.ImpaleRemaining / vt.ImpaleDuration) : 0f;
                        float yaw = Time.time * 26f;
                        PushAoeZoneDecal(
                            anchorG, 125f,
                            new Color(0.96f, 0.84f, 0.08f, 0.62f),
                            new Color(2.40f, 2.20f, 0.34f, 0.88f),
                            yawDeg: yaw, dashed: false);
                        if (frac > 0.02f)
                        {
                            PushAoeFillPulseDecal(
                                anchorG, 125f, frac,
                                new Color(2.50f, 2.30f, 0.42f, Mathf.Lerp(0.42f, 0.78f, frac)),
                                yawDeg: -yaw);
                        }
                    }
                }
            }

            // 2. F Lightning Fast armed trigger ring (175u around feet at >= 3 stacks, visible to both teams)
            if (VespaF.Of(unit) is VespaF vf && vf.BuffActive && vf.Stacks >= vf.MinTriggerStacks && (sameTeam || !hidden))
            {
                bool maxStacks = vf.Stacks >= vf.MaxStacks;
                float pulse = 0.88f + 0.12f * Mathf.Sin(Time.time * (maxStacks ? 13f : 8f));
                PushAoeZoneDecal(
                    unitG, vf.TriggerRadius,
                    new Color(0.96f, 0.84f, 0.08f, (maxStacks ? 0.68f : 0.56f) * pulse),
                    maxStacks
                        ? new Color(2.60f * pulse, 2.42f * pulse, 0.50f * pulse, 0.94f)
                        : new Color(2.35f * pulse, 2.15f * pulse, 0.32f * pulse, 0.86f),
                    yawDeg: Time.time * (maxStacks ? 64f : 38f),
                    dashed: false);
            }

            // 3. Q2 Double Chaincleave fixed return-dash arrow (ally-only)
            if (sameTeam && VespaQ.Of(unit) is VespaQ vq && vq.RecastOpen && !VespaTalents.HasGungnirMastery(unit))
            {
                var retDir = vq.SavedDirection.LengthSquared() > 1e-6f ? -vq.SavedDirection : -Simulation.SafeForward(unit);
                float dist = vq.Recast != null && vq.Recast.DashDistance > 1f ? vq.Recast.DashDistance : vq.DashDistance;
                var endSim = unit.Position + retDir * dist;
                if (drawnWorld?.Nav != null && drawnWorld.Nav.IsLoaded
                    && !drawnWorld.Nav.TraceDashSegment(unit.Position, endSim, out var wallEnd))
                {
                    endSim = wallEnd;
                }
                float fade = Mathf.Clamp01(vq.RecastRemaining / 0.35f);
                PushGroundCorridorDecal(
                    unitG, WorldScale.ToWorld(endSim), simWidth: 96f,
                    new Color(0.96f, 0.84f, 0.08f, 0.48f * fade),
                    new Color(2.35f, 2.15f, 0.34f, 0.82f * fade),
                    dashed: false);
            }
        }
    }
}
