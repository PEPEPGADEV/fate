using System;
using System.IO;
using System.Reflection;
using Fbt.Core;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Fbt.Tools
{
    /// <summary>
    /// Captures real URP in-game isometric contact sheets (day &amp; night) of Yoshikage Kira's reworked F
    /// (Sheer Heart Attack): Windup crouch + 3D jump arc, mid-air Pounce leap, Flipped upside-down counterplay,
    /// and 3 detonation frames (ignition, peak fireball, smoke + scorch crater) on Fuyuki.unity.
    /// </summary>
    public static class KiraShaVisualAudit
    {
        const string ShaFbxPath = "Assets/Art/Heroes/kira/sheer_heart_attack.fbx";
        const string KiraFbxPath = "Assets/Art/Heroes/kira/kira.fbx";
        const string EnemyFbxPath = "Assets/Art/Heroes/bruno/bruno.fbx";

        public static string CaptureContactSheets(string outDir)
        {
            Directory.CreateDirectory(outDir);

            // Preserve scene dirty state and never open/clobber another session's scene.
            var activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !activeScene.isLoaded)
                return "ERROR: No loaded scene.";

            var prevFow = Shader.GetGlobalFloat("_FbtFowEnabled");
            var prevNight = Shader.GetGlobalFloat("_MapNightShare");
            Shader.SetGlobalFloat("_FbtFowEnabled", 0f);

            var mapWorld = UnityEngine.Object.FindFirstObjectByType<MapWorld>();
            if (mapWorld != null)
                typeof(MapWorld).GetMethod("OnEnable", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(mapWorld, null);

            var shaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShaFbxPath);
            var kiraPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KiraFbxPath);
            var enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyFbxPath);
            if (shaPrefab == null) return "ERROR: sheer_heart_attack.fbx not found.";

            var stageRoot = new GameObject("__KiraShaVisualAuditStage") { hideFlags = HideFlags.HideAndDontSave };
            var camGo = new GameObject("__KiraShaAuditCam") { hideFlags = HideFlags.HideAndDontSave };
            camGo.transform.SetParent(stageRoot.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 38f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 220f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.allowHDR = true;

            const int tileW = 340;
            const int tileH = 300;
            var rt = new RenderTexture(tileW, tileH, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;

            string boundsReport = "";
            try
            {
                Vector3 center = new Vector3(-14.6f, 0f, 5.8f);
                center.y = WorldScale.GroundY(center.x, center.z);

                // Measure real rendered bounds of sheer_heart_attack.fbx on the ground!
                var probeSha = SpawnModel(shaPrefab, stageRoot.transform, center, Vector3.right, "stand", 0f);
                Bounds shaBounds = ComputeBounds(probeSha);
                boundsReport = $"SHA Bounds size=({shaBounds.size.x:F3}, {shaBounds.size.y:F3}, {shaBounds.size.z:F3}) minY={shaBounds.min.y - center.y:F3} maxY={shaBounds.max.y - center.y:F3}";
                UnityEngine.Object.DestroyImmediate(probeSha);

                RenderModeSheet(outDir, "sha_audit_day.png", nightShare: 0f, cam, rt, stageRoot.transform, center, shaPrefab, kiraPrefab, enemyPrefab, tileW, tileH);
                RenderModeSheet(outDir, "sha_audit_night.png", nightShare: 1f, cam, rt, stageRoot.transform, center, shaPrefab, kiraPrefab, enemyPrefab, tileW, tileH);
            }
            finally
            {
                KiraWorldVfx.SetPreviewCameraOverride(null);
                Shader.SetGlobalFloat("_FbtFowEnabled", prevFow);
                Shader.SetGlobalFloat("_MapNightShare", prevNight);
                cam.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(stageRoot);
            }

            return $"OK | {boundsReport} | day={Path.Combine(outDir, "sha_audit_day.png")} | night={Path.Combine(outDir, "sha_audit_night.png")}";
        }

        static void RenderModeSheet(
            string outDir,
            string fileName,
            float nightShare,
            Camera cam,
            RenderTexture rt,
            Transform root,
            Vector3 center,
            GameObject shaPrefab,
            GameObject kiraPrefab,
            GameObject enemyPrefab,
            int tileW,
            int tileH)
        {
            Shader.SetGlobalFloat("_MapNightShare", nightShare);

            // Dim scene directional sun temporarily during night preview (restored in finally).
            Light sun = null;
            float prevSunIntensity = 1f;
            Color prevSunColor = Color.white;
            Color prevAmbient = RenderSettings.ambientLight;
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional && l.isActiveAndEnabled) { sun = l; break; }
            }
            if (sun != null) { prevSunIntensity = sun.intensity; prevSunColor = sun.color; }
            if (nightShare > 0.5f)
            {
                if (sun != null) { sun.intensity = prevSunIntensity * 0.22f; sun.color = new Color(0.45f, 0.56f, 0.88f); }
                RenderSettings.ambientLight = new Color(0.10f, 0.12f, 0.22f);
            }

            // Real isometric game camera matching FollowCamera (~52 deg pitch, slightly pulled back to frame full 3.40 m blast!)
            Vector3 camOffset = new Vector3(0f, 10.2f, -8.2f);
            cam.transform.position = center + camOffset;
            cam.transform.LookAt(center + Vector3.up * 0.65f, Vector3.up);
            KiraWorldVfx.SetPreviewCameraOverride(cam);

            var sheet = new Texture2D(tileW * 3, tileH * 2, TextureFormat.RGBA32, false);
            var tileTex = new Texture2D(tileW, tileH, TextureFormat.RGBA32, false);

            try
            {
                // ── Tile 0 (Top-Left): Windup Crouch + 3D Jump Arc + Locked Blast Ring ──
                CaptureTile(cam, rt, tileTex, root, () =>
                {
                    Vector3 shaPos = center + new Vector3(-1.55f, 0f, 0f);
                    shaPos.y = WorldScale.GroundY(shaPos.x, shaPos.z);
                    Vector3 landPos = center + new Vector3(1.45f, 0f, 0f);
                    landPos.y = WorldScale.GroundY(landPos.x, landPos.z);

                    var sha = SpawnModel(shaPrefab, root, shaPos, Vector3.right, "attack_1", 0.45f);
                    sha.transform.rotation = Quaternion.LookRotation(Vector3.right, Vector3.up) * Quaternion.Euler(-16f, 0f, 0f);
                    sha.transform.localScale = new Vector3(1.14f, 0.78f, 1.12f);

                    if (enemyPrefab != null)
                        SpawnModel(enemyPrefab, root, landPos + new Vector3(0.25f, 0f, 0.15f), Vector3.left, "stand", 0.2f);

                    // Stylized JoJo bomb-sight reticle (locked, prog=0.35) + 3D jump arc!
                    KiraFView.DrawShaBlastReticle(landPos, 3.40f, attackProgress: 0.35f, locked: true, phase: 1.4f);
                    KiraFView.DrawPounceArcPreview(shaPos, landPos, 1.60f, 0f, locked: true, phase: 1.4f);
                    // Crimson eyes
                    Vector3 head = shaPos + Vector3.right * 0.28f + Vector3.up * 0.34f;
                    KiraWorldVfx.DrawGlint(head + Vector3.forward * 0.10f, 0.42f, KiraWorldVfx.HdrCrimson, 12f, 0.55f, KiraWorldVfx.InkCrimson);
                    KiraWorldVfx.DrawGlint(head - Vector3.forward * 0.10f, 0.42f, KiraWorldVfx.HdrCrimson, -12f, 0.55f, KiraWorldVfx.InkCrimson);
                });
                BlitTile(sheet, tileTex, 0, 1, tileW, tileH);

                // ── Tile 1 (Top-Mid): Mid-Air Pounce Leap (1.60 m high!) + Drop Shadow + Stylized Bomb-Sight ──
                CaptureTile(cam, rt, tileTex, root, () =>
                {
                    Vector3 startPos = center + new Vector3(-1.55f, 0f, 0f);
                    startPos.y = WorldScale.GroundY(startPos.x, startPos.z);
                    Vector3 landPos = center + new Vector3(1.45f, 0f, 0f);
                    landPos.y = WorldScale.GroundY(landPos.x, landPos.z);
                    float prog = 0.52f;
                    Vector3 midPos = Vector3.Lerp(startPos, landPos, prog);
                    float groundY = WorldScale.GroundY(midPos.x, midPos.z);
                    midPos.y = groundY + 4f * 1.60f * prog * (1f - prog);

                    var sha = SpawnModel(shaPrefab, root, midPos, Vector3.right, "attack_1", 0.3f);
                    sha.transform.rotation = Quaternion.LookRotation(Vector3.right, Vector3.up) * Quaternion.Euler(8f, 0f, 0f);
                    sha.transform.localScale = new Vector3(0.93f, 1.09f, 1.14f);

                    if (enemyPrefab != null)
                        SpawnModel(enemyPrefab, root, landPos + new Vector3(0.45f, 0f, 0.25f), Vector3.left, "stand", 0.2f);

                    // Ground shadow + fiery wake streaks + stylized bomb-sight reticle at prog=0.68!
                    KiraWorldVfx.DrawGroundShadow(new Vector3(midPos.x, groundY + 0.025f, midPos.z), 0.48f, 0.54f);
                    KiraFView.DrawShaBlastReticle(landPos, 3.40f, attackProgress: 0.68f, locked: true, phase: 2.0f);
                    KiraFView.DrawPounceWakeStreaks(startPos, landPos, 1.60f, prog, 2.0f);
                    KiraFView.DrawPounceArcPreview(startPos, landPos, 1.60f, prog + 0.04f, locked: true, phase: 2.0f);
                });
                BlitTile(sheet, tileTex, 1, 1, tileW, tileH);

                // ── Tile 2 (Top-Right): Flipped Crack Seal + Echoes Gravity Crater + Optical Viewfinder Brackets ──
                CaptureTile(cam, rt, tileTex, root, () =>
                {
                    Vector3 shaPos = center + new Vector3(0.25f, 0f, 0.25f);
                    shaPos.y = WorldScale.GroundY(shaPos.x, shaPos.z);

                    var sha = SpawnModel(shaPrefab, root, shaPos + Vector3.up * 0.63f, Vector3.right, "dash", 0.35f);
                    sha.transform.rotation = Quaternion.LookRotation(Vector3.right, Vector3.up) * Quaternion.Euler(6f, 0f, 180f + 12f);

                    if (kiraPrefab != null)
                    {
                        Vector3 kiraPos = center + new Vector3(-2.3f, 0f, -0.3f);
                        kiraPos.y = WorldScale.GroundY(kiraPos.x, kiraPos.z);
                        SpawnModel(kiraPrefab, root, kiraPos, Vector3.right, "stand", 0f);
                        Vector3 handPos = kiraPos + Vector3.forward * 0.28f + Vector3.up * 1.1f;
                        KiraFView.DrawKiraGravityCrater(handPos, new Vector3(handPos.x, kiraPos.y, handPos.z), phase: 1.5f);
                    }
                    if (enemyPrefab != null)
                    {
                        Vector3 enemyPos = center + new Vector3(2.35f, 0f, 0.2f);
                        enemyPos.y = WorldScale.GroundY(enemyPos.x, enemyPos.z);
                        SpawnModel(enemyPrefab, root, enemyPos, Vector3.left, "stand", 0.3f);
                        KiraFView.DrawThermalLockBrackets(enemyPos, isFocused: true, pulse: 0.7f, phase: 1.5f);
                    }

                    KiraFView.DrawShaFlippedSeal(shaPos, phase: 1.8f);
                    KiraWorldVfx.DrawGlint(shaPos + new Vector3(0.40f, 0.74f, 0.1f), 0.26f, KiraWorldVfx.HdrBubbleCyan, 20f, 0.45f, KiraWorldVfx.InkIndigo);
                    KiraWorldVfx.DrawGlint(shaPos + new Vector3(-0.40f, 0.74f, -0.1f), 0.26f, KiraWorldVfx.HdrBrightGold, -20f, 0.45f, KiraWorldVfx.InkIndigo);
                });
                BlitTile(sheet, tileTex, 2, 1, tileW, tileH);

                // ── Tile 3 (Bottom-Left): Detonation t = 0.07 (3.40 m Ignition Core + Shock Rim + Inked Spikes + Debris) ──
                CaptureTile(cam, rt, tileTex, root, () =>
                {
                    if (enemyPrefab != null)
                        SpawnModel(enemyPrefab, root, center + new Vector3(2.3f, 0f, 0.4f), Vector3.left, "stand", 0f);
                    KiraWorldVfx.DrawScorchCrater(center, 3.25f, 0.04f, 2.1f, 1.85f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrCrimson);
                    KiraFView.DrawFullShaDetonation(center, 3.40f, t: 0.07f, seed: 3.0f);
                    KiraFView.DrawPreviewDebrisRing(center, 0.07f, 3.0f);
                });
                BlitTile(sheet, tileTex, 0, 0, tileW, tileH);

                // ── Tile 4 (Bottom-Mid): Detonation t = 0.22 (Peak 3.40 m 5-Lobe ASBR Fireball + Clear Shock Dome + Debris) ──
                CaptureTile(cam, rt, tileTex, root, () =>
                {
                    if (enemyPrefab != null)
                        SpawnModel(enemyPrefab, root, center + new Vector3(2.6f, 0f, 0.5f), Vector3.left, "stand", 0f);
                    KiraWorldVfx.DrawScorchCrater(center, 3.25f, 0.10f, 2.1f, 1.80f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrCrimson);
                    KiraFView.DrawFullShaDetonation(center, 3.40f, t: 0.22f, seed: 3.0f);
                    KiraFView.DrawPreviewDebrisRing(center, 0.22f, 3.0f);
                });
                BlitTile(sheet, tileTex, 1, 0, tileW, tileH);

                // ── Tile 5 (Bottom-Right): Detonation t = 0.54 (Inked Smoke Plume + 3.40 m Crater + SHA Recoil) ──
                CaptureTile(cam, rt, tileTex, root, () =>
                {
                    Vector3 recoilPos = center + new Vector3(-1.55f, 0.36f, -0.25f);
                    var sha = SpawnModel(shaPrefab, root, recoilPos, Vector3.right, "dash", 0.2f);
                    sha.transform.rotation = Quaternion.LookRotation(Vector3.right, Vector3.up) * Quaternion.Euler(-24f, 0f, 0f);
                    KiraWorldVfx.DrawScorchCrater(center, 3.25f, 0.24f, 2.1f, 1.65f, KiraWorldVfx.HdrBrightGold, KiraWorldVfx.HdrCrimson);
                    KiraFView.DrawFullShaDetonation(center, 3.40f, t: 0.54f, seed: 3.0f);
                    KiraFView.DrawPreviewDebrisRing(center, 0.54f, 3.0f);
                });
                BlitTile(sheet, tileTex, 2, 0, tileW, tileH);

                sheet.Apply(false, false);
                File.WriteAllBytes(Path.Combine(outDir, fileName), sheet.EncodeToPNG());
            }
            finally
            {
                if (sun != null) { sun.intensity = prevSunIntensity; sun.color = prevSunColor; }
                RenderSettings.ambientLight = prevAmbient;
                UnityEngine.Object.DestroyImmediate(tileTex);
                UnityEngine.Object.DestroyImmediate(sheet);
            }
        }

        static void CaptureTile(Camera cam, RenderTexture rt, Texture2D dst, Transform root, Action drawAction)
        {
            var tileGroup = new GameObject("__Tile") { hideFlags = HideFlags.HideAndDontSave };
            tileGroup.transform.SetParent(root, false);
            try
            {
                drawAction();
                cam.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                dst.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                dst.Apply(false, false);
                RenderTexture.active = prev;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tileGroup);
                // Clear all spawned child objects created directly under root except camera!
                for (int i = root.childCount - 1; i >= 0; i--)
                {
                    var ch = root.GetChild(i);
                    if (ch.name != "__KiraShaAuditCam")
                        UnityEngine.Object.DestroyImmediate(ch.gameObject);
                }
            }
        }

        static void BlitTile(Texture2D sheet, Texture2D tile, int col, int row, int w, int h)
        {
            var pixels = tile.GetPixels32();
            sheet.SetPixels32(col * w, row * h, w, h, pixels);
        }

        static GameObject SpawnModel(GameObject prefab, Transform parent, Vector3 pos, Vector3 fwd, string clipName, float normTime)
        {
            var go = UnityEngine.Object.Instantiate(prefab, parent);
            go.hideFlags = HideFlags.HideAndDontSave;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward, Vector3.up);
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                smr.updateWhenOffscreen = true;
            var anim = go.GetComponent<Animation>();
            if (anim != null)
            {
                AnimationState picked = anim[clipName];
                if (picked == null)
                    foreach (AnimationState st in anim) { picked = st; break; }
                if (picked != null)
                {
                    anim.Play(picked.name);
                    picked.time = picked.length * Mathf.Clamp01(normTime);
                    anim.Sample();
                }
            }
            return go;
        }

        static Bounds ComputeBounds(GameObject go)
        {
            var rends = go.GetComponentsInChildren<Renderer>(true);
            Bounds b = default;
            bool has = false;
            for (int i = 0; i < rends.Length; i++)
            {
                if (!has) { b = rends[i].bounds; has = true; }
                else b.Encapsulate(rends[i].bounds);
            }
            return b;
        }
    }
}
