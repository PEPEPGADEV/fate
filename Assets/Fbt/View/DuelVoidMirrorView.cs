using System;
using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;

namespace Fbt.View
{
    /// <summary>
    /// Renders the freestanding Victorian Gothic Void Mirror inside each Round 8 Duel Waiting Room
    /// whenever an allied hero on that team is currently inside a Void Mansion Trial (<see cref="IVoidTrialAbility"/>).
    /// Displays a live holographic mansion blueprint and moving ally beacon directly on the tilted mirror glass,
    /// and provides 3D raycast hit testing so teammates can walk up to or click the mirror to open the map.
    /// </summary>
    internal static class DuelVoidMirrorView
    {
        const float MirrorTiltDeg = -7.5f;
        const float GlassWidthM = 1.82f;
        const float GlassHeightM = 2.48f;
        const float MirrorCenterYM = 1.72f;
        const float CrownCrystalBaseYM = 3.58f;

        static readonly int IdBlueprintTex = Shader.PropertyToID("_BlueprintTex");
        static readonly int IdAllyPosUV = Shader.PropertyToID("_AllyPosUV");
        static readonly int IdKeyPosUV = Shader.PropertyToID("_KeyPosUV");
        static readonly int IdExitPosUV = Shader.PropertyToID("_ExitPosUV");
        static readonly int IdProximity = Shader.PropertyToID("_Proximity");
        static readonly int IdMirrorTime = Shader.PropertyToID("_MirrorTime");
        static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int IdColor = Shader.PropertyToID("_Color");

        sealed class MirrorSlot
        {
            public GameObject Root;
            public MeshRenderer GlassRenderer;
            public MaterialPropertyBlock GlassProps;
            public Transform CrystalTransform;
            public MeshRenderer CrystalRenderer;
            public MaterialPropertyBlock CrystalProps;
            public float ProximityBlend;
        }

        static readonly MirrorSlot[] slots = new MirrorSlot[2];
        static Mesh ironMesh;
        static Mesh goldMesh;
        static Mesh glassMesh;
        static Mesh crystalMesh;
        static Material ironMat;
        static Material goldMat;
        static Material glassMat;
        static Material crystalMat;
        static bool reloadHooked;

        internal static void UpdateTeamMirror(
            Simulation world,
            int team,
            Unit voidAlly,
            bool visible,
            bool viewerNearMirror,
            float dt)
        {
            if (team != 0 && team != 1) return;
            if (!visible || world == null || voidAlly == null)
            {
                HideSlot(team);
                return;
            }
            if (!EnsureAssets())
            {
                HideSlot(team);
                return;
            }

            var slot = EnsureSlot(team);
            var posSim = MapNavGrid.DuelLobbyVoidMirrorCenter(team);
            var fwdSim = MapNavGrid.DuelLobbyVoidMirrorForward(team);
            Vector3 worldPos = WorldScale.ToWorld(posSim);
            Vector3 worldFwd = new Vector3(fwdSim.X, 0f, fwdSim.Y);
            if (worldFwd.sqrMagnitude < 1e-5f) worldFwd = Vector3.back;
            else worldFwd.Normalize();

            slot.Root.transform.position = worldPos;
            slot.Root.transform.rotation = Quaternion.LookRotation(worldFwd, Vector3.up);
            if (!slot.Root.activeSelf) slot.Root.SetActive(true);

            float targetProx = viewerNearMirror ? 1f : 0f;
            float step = Mathf.Clamp(dt, 0f, 0.1f) * 6.5f;
            slot.ProximityBlend = Mathf.MoveTowards(slot.ProximityBlend, targetProx, step);

            // Sample live ally / key / exit normalized blueprint UVs.
            Vector4 allyUv = new Vector4(0.5f, 0.5f, 0f, 0f);
            Vector4 keyUv = new Vector4(0.5f, 0.5f, 0f, 0f);
            Vector4 exitUv = new Vector4(0.5f, 0.5f, 0f, 0f);

            VoidTrialViewState state = default;
            bool hasState = false;
            var abs = voidAlly.Abilities;
            for (int i = 0; i < abs.Count; i++)
            {
                if (abs[i] is IVoidTrialAbility vt && vt.TryGetVoidTrialState(voidAlly, out state) && state.Active)
                {
                    hasState = true;
                    break;
                }
            }

            Vector2 allyN = SimToBlueprintUV(voidAlly.Position.X, voidAlly.Position.Y);
            float allyH = world.Nav != null && world.Nav.IsLoaded
                ? world.Nav.GroundHeight(voidAlly.Position.X, voidAlly.Position.Y)
                : MapNavGrid.SampleMansionHeight(voidAlly.Position.X, voidAlly.Position.Y);
            bool upper = allyH >= (MapNavGrid.MansionGroundHeight + MapNavGrid.MansionUpperHeight) * 0.5f;
            allyUv = new Vector4(allyN.x, allyN.y, 1f, upper ? 1f : 0f);

            if (hasState)
            {
                if (!state.KeyCollected)
                {
                    Vector2 kN = SimToBlueprintUV(state.KeyPosition.X, state.KeyPosition.Y);
                    keyUv = new Vector4(kN.x, kN.y, 1f, 0f);
                }
                Vector2 eN = SimToBlueprintUV(state.ExitPosition.X, state.ExitPosition.Y);
                exitUv = new Vector4(eN.x, eN.y, 1f, 0f);
            }

            float t = Time.unscaledTime;
            var bpTex = VoidMansionMapPanel.GetSharedBlueprintTexture();
            if (bpTex != null) slot.GlassProps.SetTexture(IdBlueprintTex, bpTex);
            slot.GlassProps.SetVector(IdAllyPosUV, allyUv);
            slot.GlassProps.SetVector(IdKeyPosUV, keyUv);
            slot.GlassProps.SetVector(IdExitPosUV, exitUv);
            slot.GlassProps.SetFloat(IdProximity, slot.ProximityBlend);
            slot.GlassProps.SetFloat(IdMirrorTime, t);
            slot.GlassRenderer.SetPropertyBlock(slot.GlassProps);

            if (slot.CrystalTransform != null)
            {
                float bob = Mathf.Sin(t * 2.6f + team * 1.2f) * 0.045f;
                slot.CrystalTransform.localPosition = new Vector3(0f, CrownCrystalBaseYM + bob, 0.05f);
                slot.CrystalTransform.localRotation = Quaternion.Euler(0f, t * 48f, 0f);
                float pulse = 0.78f + 0.22f * Mathf.Sin(t * 4.2f);
                Color crystalCol = Color.Lerp(
                    new Color(1.00f, 0.20f, 0.34f, 1f),
                    new Color(0.45f, 0.96f, 1.00f, 1f),
                    slot.ProximityBlend * 0.75f) * (1.25f * pulse);
                crystalCol.a = 1f;
                slot.CrystalProps.SetColor(IdBaseColor, crystalCol);
                slot.CrystalProps.SetColor(IdColor, crystalCol);
                slot.CrystalRenderer.SetPropertyBlock(slot.CrystalProps);
            }
        }

        internal static bool TryHitVoidMirror(Ray ray, Simulation world, Unit ownUnit)
        {
            if (world == null || !world.Rounds.Enabled || !world.Rounds.Active || !world.Rounds.Duel.IsVoidMirrorActive)
                return false;
            if (ownUnit == null || !ownUnit.IsAlive || world.IsInVoidTrial(ownUnit))
                return false;
            int team = ownUnit.Team;
            if (team != 0 && team != 1) return false;
            if (!DuelState.IsInTeamLobby(team, ownUnit.Position))
                return false;
            if (world.FindTeamVoidMansionHero(team, excludeUnitId: ownUnit.Id) == null)
                return false;

            var center = WorldScale.ToWorld(MapNavGrid.DuelLobbyVoidMirrorCenter(team));
            var mirrorBounds = new Bounds(center + new Vector3(0f, 1.85f, 0f), new Vector3(3.10f, 3.90f, 2.60f));
            return mirrorBounds.IntersectRay(ray);
        }

        static Vector2 SimToBlueprintUV(float simX, float simY)
        {
            float lx = simX - MapNavGrid.MansionCenter.X;
            float ly = simY - MapNavGrid.MansionCenter.Y;
            float u = Mathf.Clamp01((lx + MapNavGrid.MansionHalfWidth) / (MapNavGrid.MansionHalfWidth * 2f));
            float v = Mathf.Clamp01((ly + MapNavGrid.MansionHalfDepth) / (MapNavGrid.MansionHalfDepth * 2f));
            return new Vector2(u, v);
        }

        static MirrorSlot EnsureSlot(int team)
        {
            var slot = slots[team];
            if (slot != null && slot.Root != null) return slot;

            var root = new GameObject($"DuelVoidMirror_{team}") { hideFlags = HideFlags.HideAndDontSave };

            AddPart(root.transform, "IronFrame", ironMesh, ironMat, castShadows: true);
            AddPart(root.transform, "GoldTrim", goldMesh, goldMat, castShadows: false);
            var glassMr = AddPart(root.transform, "MirrorGlass", glassMesh, glassMat, castShadows: false);

            var crystalGo = new GameObject("CrownCrystal") { hideFlags = HideFlags.HideAndDontSave };
            crystalGo.transform.SetParent(root.transform, false);
            crystalGo.transform.localPosition = new Vector3(0f, CrownCrystalBaseYM, 0.05f);
            crystalGo.AddComponent<MeshFilter>().sharedMesh = crystalMesh;
            var crystalMr = crystalGo.AddComponent<MeshRenderer>();
            crystalMr.sharedMaterial = crystalMat;
            crystalMr.shadowCastingMode = ShadowCastingMode.Off;
            crystalMr.receiveShadows = false;

            root.SetActive(false);

            slot = new MirrorSlot
            {
                Root = root,
                GlassRenderer = glassMr,
                GlassProps = new MaterialPropertyBlock(),
                CrystalTransform = crystalGo.transform,
                CrystalRenderer = crystalMr,
                CrystalProps = new MaterialPropertyBlock(),
            };
            slots[team] = slot;
            return slot;
        }

        static MeshRenderer AddPart(Transform parent, string name, Mesh mesh, Material mat, bool castShadows)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = castShadows;
            return mr;
        }

        static bool EnsureAssets()
        {
            HookReload();
            if (ironMesh == null) BuildMeshes();

            if (ironMat == null)
            {
                var lit = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Lit")
                    ?? ViewRuntimeUtils.ResolveShader(null, "Standard");
                if (lit == null) return false;
                ironMat = new Material(lit) { name = "DuelVoidMirrorIronMat", hideFlags = HideFlags.HideAndDontSave };
                ironMat.SetColor("_BaseColor", new Color(0.11f, 0.11f, 0.15f, 1f));
                ironMat.SetFloat("_Metallic", 0.72f);
                ironMat.SetFloat("_Smoothness", 0.42f);
                ironMat.EnableKeyword("_EMISSION");
                ironMat.SetColor("_EmissionColor", new Color(0.05f, 0.03f, 0.08f, 1f));
            }
            if (goldMat == null)
            {
                var lit = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Lit")
                    ?? ViewRuntimeUtils.ResolveShader(null, "Standard");
                if (lit == null) return false;
                goldMat = new Material(lit) { name = "DuelVoidMirrorGoldMat", hideFlags = HideFlags.HideAndDontSave };
                goldMat.SetColor("_BaseColor", new Color(0.76f, 0.58f, 0.24f, 1f));
                goldMat.SetFloat("_Metallic", 0.85f);
                goldMat.SetFloat("_Smoothness", 0.62f);
                goldMat.EnableKeyword("_EMISSION");
                goldMat.SetColor("_EmissionColor", new Color(0.24f, 0.15f, 0.05f, 1f));
            }
            if (crystalMat == null)
            {
                var unlit = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Unlit")
                    ?? ViewRuntimeUtils.ResolveShader(null, "Unlit/Color");
                if (unlit == null) return false;
                crystalMat = new Material(unlit) { name = "DuelVoidMirrorCrystalMat", hideFlags = HideFlags.HideAndDontSave };
                crystalMat.SetColor("_BaseColor", new Color(1.0f, 0.22f, 0.36f, 1f));
            }
            if (glassMat == null)
            {
                var glassShader = ViewRuntimeUtils.ResolveShader("VoidMirrorGlass", "Fbt/VoidMirrorGlass")
                    ?? ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Unlit");
                if (glassShader == null) return false;
                glassMat = new Material(glassShader) { name = "DuelVoidMirrorGlassMat", hideFlags = HideFlags.HideAndDontSave };
            }
            return ironMesh != null && goldMesh != null && glassMesh != null && crystalMesh != null;
        }

        static void BuildMeshes()
        {
            var iron = new MeshBuilder();
            var gold = new MeshBuilder();

            // 1. Grounded stepped obsidian-iron pedestal base (sits flush at y = 0).
            iron.AddBox(new Vector3(0f, 0.07f, 0f), Quaternion.identity, new Vector3(2.58f, 0.14f, 0.92f));
            iron.AddBox(new Vector3(0f, 0.19f, 0f), Quaternion.identity, new Vector3(2.26f, 0.10f, 0.72f));
            gold.AddBox(new Vector3(0f, 0.145f, 0.45f), Quaternion.identity, new Vector3(2.42f, 0.035f, 0.06f));
            gold.AddBox(new Vector3(0f, 0.245f, 0.35f), Quaternion.identity, new Vector3(2.14f, 0.030f, 0.05f));

            // 2. Twin Victorian cheval side uprights with scrolled support feet & turned finial tops.
            for (int side = -1; side <= 1; side += 2)
            {
                float sx = side * 1.15f;
                // Upright shaft.
                iron.AddBox(new Vector3(sx, 1.52f, 0f), Quaternion.identity, new Vector3(0.14f, 2.64f, 0.16f));
                // Front/back splayed cheval feet.
                iron.AddBox(new Vector3(sx, 0.30f, 0.30f), Quaternion.Euler(26f, 0f, 0f), new Vector3(0.13f, 0.16f, 0.56f));
                iron.AddBox(new Vector3(sx, 0.30f, -0.30f), Quaternion.Euler(-26f, 0f, 0f), new Vector3(0.13f, 0.16f, 0.56f));
                // Antique gold collars & pivot knuckles + top finials.
                gold.AddBox(new Vector3(sx, 0.46f, 0f), Quaternion.identity, new Vector3(0.20f, 0.07f, 0.22f));
                gold.AddBox(new Vector3(sx, MirrorCenterYM, 0f), Quaternion.identity, new Vector3(0.22f, 0.16f, 0.24f));
                gold.AddBox(new Vector3(sx - side * 0.12f, MirrorCenterYM, 0f), Quaternion.identity, new Vector3(0.18f, 0.09f, 0.09f));
                gold.AddBox(new Vector3(sx, 2.86f, 0f), Quaternion.identity, new Vector3(0.20f, 0.08f, 0.22f));
                gold.AddBox(new Vector3(sx, 3.00f, 0f), Quaternion.Euler(0f, 45f, 0f), new Vector3(0.13f, 0.22f, 0.13f));
            }
            // Lower decorative tie-bar between uprights.
            iron.AddBox(new Vector3(0f, 0.34f, 0f), Quaternion.identity, new Vector3(2.16f, 0.09f, 0.10f));
            gold.AddBox(new Vector3(0f, 0.34f, 0.06f), Quaternion.identity, new Vector3(0.32f, 0.13f, 0.05f));

            // 3. Tilted Victorian Gothic Mirror Frame (angled slightly back so glass aims straight at the isometric camera!).
            Vector3 pivot = new Vector3(0f, MirrorCenterYM, 0f);
            Quaternion tilt = Quaternion.Euler(MirrorTiltDeg, 0f, 0f);
            float hw = GlassWidthM * 0.5f;   // 0.91 m
            float hh = GlassHeightM * 0.5f;  // 1.24 m
            const float outerRim = 0.15f;
            const float frameDepth = 0.16f;

            // Solid dark iron backing panel.
            iron.AddLocalBox(pivot, tilt, new Vector3(0f, 0f, -0.045f), new Vector3(GlassWidthM + outerRim * 1.4f, GlassHeightM + outerRim * 1.4f, 0.05f));
            // Left, right, bottom, top outer iron frame rails.
            iron.AddLocalBox(pivot, tilt, new Vector3(-(hw + outerRim * 0.5f), 0f, 0.01f), new Vector3(outerRim, GlassHeightM + outerRim * 2f, frameDepth));
            iron.AddLocalBox(pivot, tilt, new Vector3(+(hw + outerRim * 0.5f), 0f, 0.01f), new Vector3(outerRim, GlassHeightM + outerRim * 2f, frameDepth));
            iron.AddLocalBox(pivot, tilt, new Vector3(0f, -(hh + outerRim * 0.5f), 0.01f), new Vector3(GlassWidthM + outerRim * 2f, outerRim, frameDepth));
            iron.AddLocalBox(pivot, tilt, new Vector3(0f, +(hh + outerRim * 0.5f), 0.01f), new Vector3(GlassWidthM + outerRim * 2f, outerRim, frameDepth));

            // Inner antique-gold gilded bezel lining the glass pane.
            const float bezelW = 0.055f;
            gold.AddLocalBox(pivot, tilt, new Vector3(-(hw + bezelW * 0.35f), 0f, 0.065f), new Vector3(bezelW, GlassHeightM + bezelW * 1.2f, 0.06f));
            gold.AddLocalBox(pivot, tilt, new Vector3(+(hw + bezelW * 0.35f), 0f, 0.065f), new Vector3(bezelW, GlassHeightM + bezelW * 1.2f, 0.06f));
            gold.AddLocalBox(pivot, tilt, new Vector3(0f, -(hh + bezelW * 0.35f), 0.065f), new Vector3(GlassWidthM + bezelW * 1.6f, bezelW, 0.06f));
            gold.AddLocalBox(pivot, tilt, new Vector3(0f, +(hh + bezelW * 0.35f), 0.065f), new Vector3(GlassWidthM + bezelW * 1.6f, bezelW, 0.06f));

            // 4 ornate gilded corner rosette bosses.
            for (int cx = -1; cx <= 1; cx += 2)
                for (int cy = -1; cy <= 1; cy += 2)
                    gold.AddLocalBox(pivot, tilt,
                        new Vector3(cx * (hw + outerRim * 0.55f), cy * (hh + outerRim * 0.55f), 0.095f),
                        Quaternion.Euler(0f, 0f, 45f),
                        new Vector3(0.14f, 0.14f, 0.06f));

            // Sculpted Gothic stepped pediment crown atop the mirror frame.
            iron.AddLocalBox(pivot, tilt, new Vector3(0f, hh + outerRim + 0.09f, 0.015f), new Vector3(GlassWidthM + 0.44f, 0.12f, frameDepth + 0.06f));
            gold.AddLocalBox(pivot, tilt, new Vector3(0f, hh + outerRim + 0.04f, 0.095f), new Vector3(GlassWidthM + 0.36f, 0.045f, 0.05f));
            iron.AddLocalBox(pivot, tilt, new Vector3(0f, hh + outerRim + 0.22f, 0.01f), new Vector3(1.24f, 0.16f, frameDepth));
            gold.AddLocalBox(pivot, tilt, new Vector3(0f, hh + outerRim + 0.24f, 0.085f), new Vector3(1.06f, 0.05f, 0.05f));
            // Twin pointed gothic arch horns framing the floating crimson crystal apex.
            gold.AddLocalBox(pivot, tilt, new Vector3(-0.34f, hh + outerRim + 0.38f, 0.04f), Quaternion.Euler(0f, 0f, -24f), new Vector3(0.08f, 0.36f, 0.08f));
            gold.AddLocalBox(pivot, tilt, new Vector3(+0.34f, hh + outerRim + 0.38f, 0.04f), Quaternion.Euler(0f, 0f, +24f), new Vector3(0.08f, 0.36f, 0.08f));

            ironMesh = iron.ToMesh("DuelVoidMirrorIronMesh");
            goldMesh = gold.ToMesh("DuelVoidMirrorGoldMesh");

            // 4. Front-facing UV-mapped reflective glass pane (tilted with frame, facing +Z).
            glassMesh = BuildGlassQuad(pivot, tilt, GlassWidthM, GlassHeightM, zLocal: 0.048f);

            // 5. Faceted floating diamond crystal finial for the mirror crown.
            crystalMesh = BuildCrystalMesh("DuelVoidMirrorCrystalMesh", radius: 0.15f, halfHeight: 0.27f);
        }

        static Mesh BuildGlassQuad(Vector3 pivot, Quaternion tilt, float w, float h, float zLocal)
        {
            float hw = w * 0.5f;
            float hh = h * 0.5f;
            var localVerts = new[]
            {
                new Vector3(-hw, -hh, zLocal),
                new Vector3(+hw, -hh, zLocal),
                new Vector3(+hw, +hh, zLocal),
                new Vector3(-hw, +hh, zLocal),
            };
            var verts = new Vector3[4];
            var norms = new Vector3[4];
            Vector3 n = tilt * Vector3.forward;
            for (int i = 0; i < 4; i++)
            {
                verts[i] = pivot + tilt * localVerts[i];
                norms[i] = n;
            }
            // Note: looking at front (+Z) face, viewer's left is +X and viewer's right is -X,
            // so map U=0 at +hw (viewer's left = mansion West) and U=1 at -hw (viewer's right = mansion East)!
            var uvs = new[]
            {
                new Vector2(1f, 0f),
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
            };
            // Clockwise winding when viewed from +Z (front face visible with Cull Back).
            var tris = new[] { 0, 1, 2, 0, 2, 3 };

            var mesh = new Mesh { name = "DuelVoidMirrorGlassMesh", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh BuildCrystalMesh(string name, float radius, float halfHeight)
        {
            const int Sides = 6;
            var verts = new List<Vector3>(Sides * 6);
            var norms = new List<Vector3>(Sides * 6);
            var tris = new List<int>(Sides * 6);
            Vector3 top = new Vector3(0f, halfHeight, 0f);
            Vector3 bot = new Vector3(0f, -halfHeight, 0f);

            for (int i = 0; i < Sides; i++)
            {
                float a0 = (i / (float)Sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)Sides) * Mathf.PI * 2f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);

                AddTri(verts, norms, tris, top, p1, p0);
                AddTri(verts, norms, tris, bot, p0, p1);
            }

            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void AddTri(List<Vector3> verts, List<Vector3> norms, List<int> tris, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude > 1e-8f) n.Normalize();
            else n = Vector3.up;
            int idx = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            norms.Add(n); norms.Add(n); norms.Add(n);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
        }

        sealed class MeshBuilder
        {
            readonly List<Vector3> verts = new List<Vector3>(256);
            readonly List<Vector3> norms = new List<Vector3>(256);
            readonly List<int> tris = new List<int>(384);

            static readonly Vector3[] FaceNormals =
            {
                Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down,
            };
            static readonly Vector3[,] FaceCorners =
            {
                { new Vector3(-0.5f, -0.5f,  0.5f), new Vector3( 0.5f, -0.5f,  0.5f), new Vector3( 0.5f,  0.5f,  0.5f), new Vector3(-0.5f,  0.5f,  0.5f) },
                { new Vector3( 0.5f, -0.5f, -0.5f), new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(-0.5f,  0.5f, -0.5f), new Vector3( 0.5f,  0.5f, -0.5f) },
                { new Vector3( 0.5f, -0.5f,  0.5f), new Vector3( 0.5f, -0.5f, -0.5f), new Vector3( 0.5f,  0.5f, -0.5f), new Vector3( 0.5f,  0.5f,  0.5f) },
                { new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(-0.5f, -0.5f,  0.5f), new Vector3(-0.5f,  0.5f,  0.5f), new Vector3(-0.5f,  0.5f, -0.5f) },
                { new Vector3(-0.5f,  0.5f,  0.5f), new Vector3( 0.5f,  0.5f,  0.5f), new Vector3( 0.5f,  0.5f, -0.5f), new Vector3(-0.5f,  0.5f, -0.5f) },
                { new Vector3(-0.5f, -0.5f, -0.5f), new Vector3( 0.5f, -0.5f, -0.5f), new Vector3( 0.5f, -0.5f,  0.5f), new Vector3(-0.5f, -0.5f,  0.5f) },
            };

            public void AddBox(Vector3 center, Quaternion rot, Vector3 size)
            {
                for (int f = 0; f < 6; f++)
                {
                    int b = verts.Count;
                    Vector3 n = rot * FaceNormals[f];
                    for (int c = 0; c < 4; c++)
                    {
                        Vector3 lc = FaceCorners[f, c];
                        verts.Add(center + rot * new Vector3(lc.x * size.x, lc.y * size.y, lc.z * size.z));
                        norms.Add(n);
                    }
                    tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                    tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
                }
            }

            public void AddLocalBox(Vector3 pivot, Quaternion frameRot, Vector3 localPos, Vector3 size) =>
                AddBox(pivot + frameRot * localPos, frameRot, size);

            public void AddLocalBox(Vector3 pivot, Quaternion frameRot, Vector3 localPos, Quaternion extraRot, Vector3 size) =>
                AddBox(pivot + frameRot * localPos, frameRot * extraRot, size);

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
                m.SetVertices(verts);
                m.SetNormals(norms);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        static void HideSlot(int team)
        {
            var s = slots[team];
            if (s != null && s.Root != null && s.Root.activeSelf)
                s.Root.SetActive(false);
        }

        internal static void HideAll()
        {
            HideSlot(0);
            HideSlot(1);
        }

        static void HookReload()
        {
            if (reloadHooked) return;
            reloadHooked = true;
            Application.quitting += Dispose;
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Dispose;
#endif
        }

        internal static void Dispose()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                var s = slots[i];
                if (s == null) continue;
                ViewRuntimeUtils.DestroySafe(s.Root);
                slots[i] = null;
            }
            ViewRuntimeUtils.DestroySafe(ref ironMesh);
            ViewRuntimeUtils.DestroySafe(ref goldMesh);
            ViewRuntimeUtils.DestroySafe(ref glassMesh);
            ViewRuntimeUtils.DestroySafe(ref crystalMesh);
            ViewRuntimeUtils.DestroySafe(ref ironMat);
            ViewRuntimeUtils.DestroySafe(ref goldMat);
            ViewRuntimeUtils.DestroySafe(ref glassMat);
            ViewRuntimeUtils.DestroySafe(ref crystalMat);
        }
    }
}
