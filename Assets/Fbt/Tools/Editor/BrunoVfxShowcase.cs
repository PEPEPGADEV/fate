using System;
using System.IO;
using System.Reflection;
using Fbt.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.Tools
{
    /// <summary>
    /// Ensures Bruno VFX shader ref materials &amp; texture import settings and renders
    /// real URP showcase screenshots of Bruno's zippers and JoJo katakana on Fuyuki.unity.
    /// </summary>
    public static class BrunoVfxShowcase
    {
        const string AtlasPath = "Assets/Fbt/View/Resources/Vfx/BrunoJojoKatakana.png";
        const string VoidRefPath = "Assets/Fbt/View/Resources/Vfx/BrunoZipperVoidRef.mat";
        const string MetalRefPath = "Assets/Fbt/View/Resources/Vfx/BrunoZipperMetalRef.mat";
        const string CutCapRefPath = "Assets/Fbt/View/Resources/Vfx/BrunoZipperCutCapRef.mat";
        const string KataRefPath = "Assets/Fbt/View/Resources/Vfx/BrunoKatakanaRef.mat";
        const string BrunoFbxPath = "Assets/Art/Heroes/bruno/bruno.fbx";
        const string StandFbxPath = "Assets/Art/Heroes/bruno/bruno_stand.fbx";
        const string DefaultOutDir = @"C:\Users\glebu\.gemini\antigravity\brain\4729d7e3-8c39-4724-b0c2-ccb63eae37ab\scratch\unity_shots";

        [MenuItem("Fbt/VFX/Ensure Bruno VFX Assets")]
        public static void EnsureAssets()
        {
            if (AssetImporter.GetAtPath(AtlasPath) is TextureImporter ti)
            {
                bool dirty = ti.sRGBTexture
                    || ti.alphaIsTransparency
                    || ti.alphaSource != TextureImporterAlphaSource.FromInput
                    || ti.wrapMode != TextureWrapMode.Clamp
                    || ti.textureCompression != TextureImporterCompression.Uncompressed
                    || !ti.mipmapEnabled
                    || ti.filterMode != FilterMode.Trilinear
                    || ti.anisoLevel != 8;
                if (dirty)
                {
                    ti.textureType = TextureImporterType.Default;
                    ti.sRGBTexture = false;
                    ti.alphaSource = TextureImporterAlphaSource.FromInput;
                    ti.alphaIsTransparency = false;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.mipmapEnabled = true;
                    ti.filterMode = FilterMode.Trilinear;
                    ti.anisoLevel = 8;
                    ti.npotScale = TextureImporterNPOTScale.None;
                    ti.textureCompression = TextureImporterCompression.Uncompressed;
                    ti.SaveAndReimport();
                }
            }

            EnsureRefMat(VoidRefPath, "Fbt/BrunoZipperVoid", null);
            EnsureRefMat(MetalRefPath, "Fbt/BrunoZipperMetal", null);
            EnsureRefMat(CutCapRefPath, "Fbt/BrunoZipperCutCap", null);
            EnsureRefMat(KataRefPath, "Fbt/BrunoKatakana", AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath));
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            LogModelAudit("Bruno", BrunoFbxPath);
            LogModelAudit("StickyFingers", StandFbxPath);
        }

        static void EnsureRefMat(string assetPath, string shaderName, Texture2D mainTex)
        {
            var sh = Shader.Find(shaderName);
            if (sh == null)
            {
                Debug.LogError($"BrunoVfxShowcase: shader '{shaderName}' not found!");
                return;
            }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(assetPath));
                mat = new Material(sh) { name = Path.GetFileNameWithoutExtension(assetPath) };
                if (mainTex != null) mat.SetTexture("_MainTex", mainTex);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = sh;
                if (mainTex != null) mat.SetTexture("_MainTex", mainTex);
                EditorUtility.SetDirty(mat);
            }
        }

        static void LogModelAudit(string label, string fbxPath)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (go == null) { Debug.LogError($"BrunoVfxShowcase: missing {fbxPath}"); return; }
            var anim = go.GetComponent<Animation>();
            int clips = anim != null ? AnimationUtility.GetAnimationClips(go).Length : 0;
            var smrs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            string matName = smrs.Length > 0 && smrs[0].sharedMaterial != null
                ? $"{smrs[0].sharedMaterial.name} ({smrs[0].sharedMaterial.shader.name})" : "(none)";
            Debug.Log($"BrunoVfxShowcase audit [{label}]: clips={clips}, smrs={smrs.Length}, mat={matName}");
        }

        static Vector3 FindWideFlatPlaza()
        {
            // Scan candidate Fuyuki plaza/courtyard coordinates for a flat +/-4.5m open stone area.
            Vector2[] candidates =
            {
                new Vector2(-12f, 2f),
                new Vector2(-14f, 6f),
                new Vector2(-10f, 8f),
                new Vector2(-16f, -2f),
                new Vector2(-2.2f, -14.5f),
                new Vector2(12f, 4f),
                new Vector2(0f, 12f),
            };
            Vector3 best = new Vector3(-12f, WorldScale.GroundY(-12f, 2f), 2f);
            float bestVar = float.MaxValue;
            foreach (var c in candidates)
            {
                float y0 = WorldScale.GroundY(c.x, c.y);
                if (y0 < 0.2f) continue; // avoid river bed
                float maxDiff = 0f;
                for (float dx = -4.5f; dx <= 4.5f; dx += 1.5f)
                {
                    for (float dz = -4.5f; dz <= 4.5f; dz += 1.5f)
                    {
                        float y = WorldScale.GroundY(c.x + dx, c.y + dz);
                        maxDiff = Mathf.Max(maxDiff, Mathf.Abs(y - y0));
                    }
                }
                // Check for overhanging building/prop colliders in 4m radius
                bool blocked = Physics.CheckSphere(new Vector3(c.x, y0 + 2.0f, c.y), 3.6f);
                float score = maxDiff + (blocked ? 50f : 0f);
                if (score < bestVar)
                {
                    bestVar = score;
                    best = new Vector3(c.x, y0, c.y);
                }
            }
            return best;
        }

        [MenuItem("Fbt/VFX/Render Bruno VFX Showcase")]
        public static void CaptureAll()
        {
            EnsureAssets();

            string outDir = Environment.GetEnvironmentVariable("FBT_BRUNO_SHOTS_DIR");
            if (string.IsNullOrWhiteSpace(outDir)) outDir = DefaultOutDir;
            Directory.CreateDirectory(outDir);

            EditorSceneManager.OpenScene("Assets/Scenes/Fuyuki.unity", OpenSceneMode.Single);
            Shader.SetGlobalFloat("_FbtFowEnabled", 0f);
            Shader.SetGlobalFloat("_FbtMapTimeActive", 1f);
            Shader.SetGlobalFloat("_FbtMapTime", 12.5f);

            var mapWorld = UnityEngine.Object.FindFirstObjectByType<MapWorld>();
            if (mapWorld != null)
            {
                typeof(MapWorld).GetMethod("OnEnable", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(mapWorld, null);
            }

            // Use a clean bright daytime lighting setup via MapSky if present, or ensure directional sun is active
            var mapSky = UnityEngine.Object.FindFirstObjectByType<MapSky>();
            if (mapSky != null)
            {
                var apply = typeof(MapSky).GetMethod("ApplyPreset", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (apply != null)
                {
                    var pType = apply.GetParameters()[0].ParameterType;
                    if (pType.IsEnum) apply.Invoke(mapSky, new[] { Enum.ToObject(pType, 0) });
                }
            }

            var brunoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BrunoFbxPath);
            var standPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StandFbxPath);
            if (brunoPrefab == null || standPrefab == null)
            {
                Debug.LogError("BrunoVfxShowcase: failed to load Bruno / Stand FBX prefabs.");
                return;
            }

            // Auto-locate a wide, completely flat, unobstructed sunlit plaza patch on Fuyuki!
            Vector3 streetCenter = FindWideFlatPlaza();
            Debug.Log($"BrunoVfxShowcase: streetCenter={streetCenter}");

            var stageRoot = new GameObject("__BrunoShowcaseStage");
            var camGo = new GameObject("__BrunoShowcaseCam");
            camGo.transform.SetParent(stageRoot.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 36f;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 240f;
            cam.allowHDR = true;
            cam.allowMSAA = true;

            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;

            var zippers = new BrunoZipperVfx(stageRoot.transform);
            var kata = new BrunoKatakanaVfx(stageRoot.transform);

            GameObject SpawnPosed(GameObject prefab, Vector3 pos, Vector3 lookDir, string clipName, float normTime)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                inst.transform.SetParent(stageRoot.transform, false);
                Vector3 fwd = new Vector3(lookDir.x, 0f, lookDir.z);
                if (fwd.sqrMagnitude < 1e-5f) fwd = Vector3.forward;
                inst.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd.normalized, Vector3.up));
                var anim = inst.GetComponent<Animation>();
                if (anim != null)
                {
                    var clip = anim.GetClip(clipName);
                    if (clip != null)
                        clip.SampleAnimation(inst, Mathf.Clamp01(normTime) * clip.length);
                    else
                        Debug.LogWarning($"BrunoVfxShowcase: clip '{clipName}' not found on {prefab.name}");
                }
                return inst;
            }

            void RenderShot(string fileName, Vector3 camPos, Vector3 camTarget, float fov = 36f)
            {
                cam.fieldOfView = fov;
                cam.transform.position = camPos;
                cam.transform.LookAt(camTarget, Vector3.up);
                zippers.Step(0f, cam);
                kata.Step(0f, cam);

                // Warm up 3 frames so URP + D3D12 lighting/bloom/buffers settle cleanly
                for (int f = 0; f < 3; f++) cam.Render();

                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;

                string full = Path.Combine(outDir, fileName);
                File.WriteAllBytes(full, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                Debug.Log($"BrunoVfxShowcase: wrote {full}");
            }

            void ClearDiorama(params GameObject[] actors)
            {
                zippers.Clear();
                kata.Clear();
                foreach (var a in actors)
                    if (a != null) UnityEngine.Object.DestroyImmediate(a);
            }

            try
            {
                // ================================================================
                // SHOT 1: Ground Zipper Portal + Bruno Emerging + Menacing ゴゴゴ
                // ================================================================
                {
                    Vector3 c = streetCenter;
                    var bruno = SpawnPosed(brunoPrefab, c + new Vector3(0f, 0.04f, -0.05f), new Vector3(0.35f, 0f, -1f), "stand_alternate", 0.35f);
                    var zh = zippers.SpawnGroundZipper(c, new Vector3(0.30f, 0f, -0.95f), length: 3.1f, maxHalfWidth: 0.62f, toothScale: 1.08f, curveBend: 0.14f);
                    zippers.SetProgress(zh, openFrontU: 0.80f, closeTailU: 0f, alpha: 1f);
                    if (zippers.TryGetSliderPose(zh, out var sPos, out var sRot))
                        zippers.SpawnBurstSparks(sPos, Vector3.up, sRot * Vector3.forward, 6, 1.0f);

                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Go, c + new Vector3(-1.05f, 1.35f, 0.10f), Vector3.zero, BrunoKatakanaVfx.Palette.BrunoDeepBlue, size: 0.78f, tiltDeg: -10f, outerRimAlpha: 0.95f, startProgress: 0.30f);
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Go, c + new Vector3( 1.02f, 1.65f, 0.25f), Vector3.zero, BrunoKatakanaVfx.Palette.BrunoIndigo, size: 0.92f, tiltDeg: 11f, outerRimAlpha: 0.0f, startProgress: 0.32f);
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Go, c + new Vector3( 1.38f, 0.92f, -0.20f), Vector3.zero, BrunoKatakanaVfx.Palette.StickyCobalt, size: 0.62f, tiltDeg: -6f, outerRimAlpha: 0.95f, startProgress: 0.35f);
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Ji, c + new Vector3(-0.72f, 0.42f, -1.05f), Vector3.zero, BrunoKatakanaVfx.Palette.BrunoDeepBlue, size: 0.56f, tiltDeg: -14f, outerRimAlpha: 0.95f, startProgress: 0.28f);

                    zippers.Step(0.05f, cam);
                    RenderShot("01_ground_portal_bruno.png", c + new Vector3(-2.45f, 2.35f, -3.55f), c + new Vector3(0.05f, 0.62f, -0.10f), 35f);
                    ClearDiorama(bruno);
                }

                // ================================================================
                // SHOT 2: Wall / Object Surface Zipper + Sticky Fingers Ambush
                // ================================================================
                {
                    var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wall.name = "__ShowcaseWallProp";
                    wall.transform.SetParent(stageRoot.transform, false);
                    Vector3 wBase = streetCenter + new Vector3(0f, 0f, 1.6f);
                    wall.transform.position = wBase + new Vector3(0f, 2.2f, 0f);
                    wall.transform.localScale = new Vector3(4.6f, 4.4f, 0.7f);
                    var wallMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.DontSave };
                    wallMat.SetColor("_BaseColor", new Color(0.76f, 0.72f, 0.65f, 1f));
                    wallMat.SetFloat("_Smoothness", 0.12f);
                    wall.GetComponent<MeshRenderer>().sharedMaterial = wallMat;

                    Vector3 wallFront = wBase + new Vector3(0f, 1.65f, -0.355f);
                    Vector3 wallNormal = Vector3.back;
                    Vector3 diagSeam = new Vector3(0.42f, -0.90f, 0f).normalized;

                    var zhWall = zippers.SpawnSurfaceZipper(wallFront, wallNormal, diagSeam,
                        length: 3.1f, maxHalfWidth: 0.58f, curveBend: 0.18f, toothScale: 1.05f, sampleGround: false);
                    zippers.SetProgress(zhWall, openFrontU: 0.82f, closeTailU: 0f, alpha: 1f);

                    var stand = SpawnPosed(standPrefab, wallFront + new Vector3(0.05f, -1.25f, -0.22f), new Vector3(0.15f, 0f, -1f), "spell_two", 0.52f);
                    if (zippers.TryGetSliderPose(zhWall, out var sPos, out var sRot))
                        zippers.SpawnBurstSparks(sPos, wallNormal, sRot * Vector3.forward, 7, 1.0f);

                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Ji,  wallFront + new Vector3( 1.25f, -0.45f, -0.35f), Vector3.zero, BrunoKatakanaVfx.Palette.StickyCobalt, size: 0.72f, tiltDeg: 10f, startProgress: 0.28f);
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Tsu, wallFront + new Vector3( 1.78f, -0.82f, -0.40f), Vector3.zero, BrunoKatakanaVfx.Palette.BrunoDeepBlue, size: 0.50f, tiltDeg: 14f, startProgress: 0.28f);
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Do,  wallFront + new Vector3(-1.32f,  0.55f, -0.35f), Vector3.zero, BrunoKatakanaVfx.Palette.BrunoDeepBlue, size: 0.92f, tiltDeg: -12f, startProgress: 0.30f);
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Go,  wallFront + new Vector3(-1.10f, -0.35f, -0.40f), Vector3.zero, BrunoKatakanaVfx.Palette.BrunoIndigo, size: 0.72f, tiltDeg: -6f, startProgress: 0.34f);

                    zippers.Step(0.04f, cam);
                    RenderShot("02_wall_object_zipper.png", wallFront + new Vector3(-1.65f, 0.35f, -4.65f), wallFront + new Vector3(0.05f, -0.10f, 0f), 38f);
                    ClearDiorama(stand, wall);
                    UnityEngine.Object.DestroyImmediate(wallMat);
                }

                // ================================================================
                // SHOT 3: Dash Zipper Track (MOBA Gameplay Camera Angle!)
                // ================================================================
                {
                    Vector3 p0 = streetCenter + new Vector3(-0.9f, 0f, -3.6f);
                    var track = zippers.BeginDashTrack(p0, new Vector3(0.25f, 0f, 1f), maxHalfWidth: 0.48f, toothScale: 1.02f, sampleGround: true);
                    Vector3[] pts =
                    {
                        streetCenter + new Vector3(-0.7f, 0f, -2.5f),
                        streetCenter + new Vector3(-0.2f, 0f, -1.3f),
                        streetCenter + new Vector3( 0.4f, 0f,  0.0f),
                        streetCenter + new Vector3( 0.7f, 0f,  1.4f),
                        streetCenter + new Vector3( 0.4f, 0f,  2.8f),
                        streetCenter + new Vector3(-0.2f, 0f,  4.1f),
                    };
                    for (int i = 0; i < pts.Length; i++) zippers.AppendDashPoint(track, pts[i]);
                    zippers.SetProgress(track, openFrontU: 0.92f, closeTailU: 0.28f, alpha: 1f);

                    Vector3 dashHead = pts[pts.Length - 1];
                    dashHead.y = WorldScale.GroundY(dashHead.x, dashHead.z);
                    var bruno = SpawnPosed(brunoPrefab, dashHead + new Vector3(0.15f, 0f, -0.45f), new Vector3(-0.35f, 0f, 0.92f), "walk", 0.45f);
                    var stand = SpawnPosed(standPrefab, dashHead + new Vector3(-0.25f, 0.08f, 0.55f), new Vector3(-0.35f, 0f, 0.92f), "walk", 0.40f);

                    if (zippers.TryGetSliderPose(track, out var sPos, out var sRot))
                        zippers.SpawnBurstSparks(sPos, Vector3.up, sRot * Vector3.forward, 8, 1.1f);

                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Zu,  streetCenter + new Vector3( 1.25f, 1.10f, -0.4f), Vector3.zero, BrunoKatakanaVfx.Palette.BrunoDeepBlue, size: 0.85f, tiltDeg: -12f, startProgress: 0.30f);
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Ji,  streetCenter + new Vector3( 1.35f, 1.45f,  2.1f), Vector3.zero, BrunoKatakanaVfx.Palette.StickyCobalt, size: 0.92f, tiltDeg: -8f, startProgress: 0.26f);
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Tsu, streetCenter + new Vector3( 1.75f, 0.90f,  3.1f), Vector3.zero, BrunoKatakanaVfx.Palette.BrunoIndigo, size: 0.65f, tiltDeg: 10f, startProgress: 0.24f);

                    zippers.Step(0.04f, cam);
                    RenderShot("03_dash_zipper_track.png", streetCenter + new Vector3(5.6f, 8.2f, -5.8f), streetCenter + new Vector3(0.1f, 0.4f, 0.4f), 38f);
                    ClearDiorama(bruno, stand);
                }

                // ================================================================
                // SHOT 4: Synchronized Teleport Zipper Pair (Entry + Circular Exit)
                // ================================================================
                {
                    Vector3 entryPos = streetCenter + new Vector3(-0.6f, 0f, -2.5f);
                    Vector3 exitPos = streetCenter + new Vector3( 0.5f, 0f,  2.1f);
                    entryPos.y = WorldScale.GroundY(entryPos.x, entryPos.z);
                    exitPos.y = WorldScale.GroundY(exitPos.x, exitPos.z);

                    var zEntry = zippers.SpawnGroundZipper(entryPos, new Vector3(0.25f, 0f, 0.96f), length: 2.6f, maxHalfWidth: 0.54f, toothScale: 1.05f);
                    zippers.SetProgress(zEntry, openFrontU: 0.54f, closeTailU: 0f, alpha: 0.96f);

                    var zExit = zippers.SpawnCircularZipper(exitPos, Vector3.up, new Vector3(0.4f, 0f, -0.9f), radius: 1.04f, toothScale: 1.05f, sampleGround: true);
                    zippers.SetProgress(zExit, openFrontU: 0.88f, closeTailU: 0f, alpha: 1f);

                    var bruno = SpawnPosed(brunoPrefab, exitPos + new Vector3(-0.18f, 0.04f, -0.05f), new Vector3(0.75f, 0f, -0.65f), "spell_down_three", 0.72f);
                    var stand = SpawnPosed(standPrefab, exitPos + new Vector3(-0.65f, 0.12f, 0.55f), new Vector3(0.75f, 0f, -0.65f), "birth", 0.65f);

                    if (zippers.TryGetSliderPose(zExit, out var ePos, out var eRot))
                        zippers.SpawnBurstSparks(ePos, Vector3.up, eRot * Vector3.forward, 8, 1.05f);

                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Ji, entryPos + new Vector3(0.15f, 1.05f, 0f), Vector3.zero, BrunoKatakanaVfx.Palette.StickyCobalt, size: 0.72f, tiltDeg: -10f, startProgress: 0.36f);
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Do, exitPos + new Vector3(-0.95f, 1.90f, 0.35f), Vector3.zero, BrunoKatakanaVfx.Palette.BrunoDeepBlue, size: 0.96f, tiltDeg: -12f, startProgress: 0.25f);
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Go, exitPos + new Vector3( 1.05f, 1.50f, -0.35f), Vector3.zero, BrunoKatakanaVfx.Palette.BrunoIndigo, size: 0.80f, tiltDeg: 10f, startProgress: 0.28f);

                    zippers.Step(0.04f, cam);
                    RenderShot("04_teleport_pair.png", streetCenter + new Vector3(5.8f, 6.0f, -4.6f), streetCenter + new Vector3(0.0f, 0.6f, 0.1f), 38f);
                    ClearDiorama(bruno, stand);
                }

                // ================================================================
                // SHOT 5: ARI ARI ARI Barrage + Deep Royal-Blue JoJo Katakana
                // ================================================================
                {
                    Vector3 c = streetCenter;
                    var bruno = SpawnPosed(brunoPrefab, c + new Vector3(-0.45f, 0f, -0.55f), new Vector3(0.25f, 0f, 0.96f), "spell_down", 0.40f);
                    var stand = SpawnPosed(standPrefab, c + new Vector3( 0.25f, 0.10f,  0.55f), new Vector3(0.25f, 0f, 0.96f), "spell_channel_one", 0.38f);

                    var zh = zippers.SpawnGroundZipper(c + new Vector3(-0.1f, 0f, 0.1f), new Vector3(0.25f, 0f, 0.96f), length: 3.4f, maxHalfWidth: 0.50f, toothScale: 1.02f);
                    zippers.SetProgress(zh, openFrontU: 0.88f, closeTailU: 0f, alpha: 1f);

                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.A,  c + new Vector3( 0.55f, 1.95f,  1.65f), Vector3.zero, BrunoKatakanaVfx.Palette.BrunoDeepBlue, size: 0.84f, tiltDeg: -14f, startProgress: 0.26f);
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Ri, c + new Vector3( 0.65f, 1.38f,  2.25f), Vector3.zero, BrunoKatakanaVfx.Palette.StickyCobalt,  size: 0.78f, tiltDeg:  10f, startProgress: 0.28f);
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.A,  c + new Vector3( 0.75f, 0.82f,  1.55f), Vector3.zero, BrunoKatakanaVfx.Palette.BrunoIndigo,   size: 0.68f, tiltDeg:  -8f, startProgress: 0.34f);
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Ri, c + new Vector3( 0.82f, 0.66f,  2.15f), Vector3.zero, BrunoKatakanaVfx.Palette.BrunoDeepBlue, size: 0.64f, tiltDeg:  12f, startProgress: 0.34f);
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Ba, c + new Vector3( 0.20f, 2.38f,  1.05f), Vector3.zero, BrunoKatakanaVfx.Palette.StickyCobalt,  size: 0.88f, tiltDeg: -10f, startProgress: 0.24f);
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Go, c + new Vector3(-0.60f, 1.90f, -1.25f), Vector3.zero, BrunoKatakanaVfx.Palette.BrunoDeepBlue, size: 0.78f, tiltDeg:  -9f, outerRimAlpha: 0.0f, startProgress: 0.32f);
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Do, c + new Vector3(-0.70f, 1.15f, -1.45f), Vector3.zero, BrunoKatakanaVfx.Palette.BrunoIndigo,   size: 0.70f, tiltDeg:   8f, startProgress: 0.35f);

                    zippers.Step(0.04f, cam);
                    RenderShot("05_ari_barrage_katakana.png", c + new Vector3(-3.85f, 2.05f, -2.55f), c + new Vector3(0.15f, 1.15f, 0.65f), 38f);
                    ClearDiorama(bruno, stand);
                }

                // ================================================================
                // SHOT 6: Macro Close-Up of 3D Medallion Pull, Deep Void & Interlocking Teeth
                // ================================================================
                {
                    Vector3 c = streetCenter;
                    var zh = zippers.SpawnGroundZipper(c, new Vector3(0.45f, 0f, 0.89f),
                        length: 2.8f, maxHalfWidth: 0.60f, toothScale: 1.22f, curveBend: 0.20f, sampleGround: true);
                    zippers.SetProgress(zh, openFrontU: 0.72f, closeTailU: 0f, alpha: 1f);
                    Vector3 focus = c;
                    if (zippers.TryGetSliderPose(zh, out var sPos, out var sRot))
                    {
                        zippers.SpawnBurstSparks(sPos, Vector3.up, sRot * Vector3.forward, 5, 0.9f);
                        focus = Vector3.Lerp(c, sPos, 0.42f);
                    }

                    zippers.Step(0.03f, cam);
                    RenderShot("06_macro_zipper_craft.png", focus + new Vector3(1.65f, 1.32f, -1.55f), focus + new Vector3(-0.10f, 0.02f, 0.02f), 34f);

                    // ================================================================
                    // SHOT 7: Macro Close-Up of Golden Bottom-Stop End Clasp + Squared Cloth End + Deep Void
                    // ================================================================
                    Vector3 tailPos = c - new Vector3(0.45f, 0f, 0.89f) * 1.4f;
                    tailPos.y = WorldScale.GroundY(tailPos.x, tailPos.z);
                    RenderShot("07_macro_bottom_stop_and_void.png",
                        tailPos + new Vector3(-0.85f, 1.15f, -1.10f),
                        tailPos + new Vector3(0.28f, 0.02f, 0.55f), 34f);

                    ClearDiorama();
                }

                // ================================================================
                // ANIMATION SEQUENCE: Live Opening -> Hold -> Closing (44 real URP frames!)
                // ================================================================
                {
                    string animDir = Path.Combine(outDir, "anim_frames");
                    Directory.CreateDirectory(animDir);

                    var animRt = new RenderTexture(800, 450, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                    cam.targetTexture = animRt;
                    cam.fieldOfView = 35f;

                    Vector3 c = streetCenter;
                    Vector3 fwd = new Vector3(0.70f, 0f, 0.71f).normalized;
                    cam.transform.position = c + new Vector3(1.95f, 2.35f, -2.55f);
                    cam.transform.LookAt(c + new Vector3(0.08f, 0.08f, 0.08f), Vector3.up);

                    // Open 0.56s -> Hold 0.44s -> Close 0.60s = 1.60s total (44 frames @ ~27.5fps)
                    var zh = zippers.SpawnGroundZipper(c, fwd, length: 3.1f, maxHalfWidth: 0.60f,
                        openDur: 0.56f, holdDur: 0.44f, closeDur: 0.60f, toothScale: 1.12f, curveBend: 0.16f, sampleGround: true);

                    const int totalFrames = 44;
                    float dt = 1.56f / totalFrames;
                    var tex = new Texture2D(animRt.width, animRt.height, TextureFormat.RGB24, false);

                    for (int fi = 0; fi < totalFrames; fi++)
                    {
                        if (fi == 5 && zippers.TryGetSliderPose(zh, out var pOpen, out _))
                            kata.SpawnZipperCue(pOpen + Vector3.up * 0.08f, fwd, 2, 0.78f);
                        if (fi == 16)
                            kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Go, c + new Vector3(-0.78f, 0.72f, 0.35f), new Vector3(0f, 0.28f, 0f),
                                BrunoKatakanaVfx.Palette.BrunoDeepBlue, size: 0.64f, duration: 0.72f, tiltDeg: -10f);
                        if (fi == 30 && zippers.TryGetSliderPose(zh, out var pClose, out _))
                            kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Tsu, pClose + Vector3.up * 0.32f, new Vector3(-0.28f, 0.56f, 0f),
                                BrunoKatakanaVfx.Palette.StickyCobalt, size: 0.54f, duration: 0.52f, tiltDeg: 12f);

                        zippers.Step(fi == 0 ? 0.036f : dt, cam);
                        kata.Step(fi == 0 ? 0.036f : dt, cam);

                        // Warm up frame 0, then 1 clean URP render per frame
                        int passes = fi == 0 ? 3 : 1;
                        for (int k = 0; k < passes; k++) cam.Render();

                        var prev = RenderTexture.active;
                        RenderTexture.active = animRt;
                        tex.ReadPixels(new Rect(0, 0, animRt.width, animRt.height), 0, 0);
                        tex.Apply();
                        RenderTexture.active = prev;

                        File.WriteAllBytes(Path.Combine(animDir, $"frame_{fi:000}.png"), tex.EncodeToPNG());
                    }

                    UnityEngine.Object.DestroyImmediate(tex);
                    cam.targetTexture = rt;
                    UnityEngine.Object.DestroyImmediate(animRt);
                    ClearDiorama();
                    Debug.Log($"BrunoVfxShowcase: wrote {totalFrames} animation frames to {animDir}");
                }
            }
            finally
            {
                zippers.Dispose();
                kata.Dispose();
                cam.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(stageRoot);
            }
        }
    }
}
