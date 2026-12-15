using System;
using System.IO;
using System.Reflection;
using Fbt.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Renders real URP showcase screenshots &amp; live animation frames demonstrating Sticky Fingers'
    /// character zipper VFX: body slash, 2-piece reversible split, Bruno self-split dodge, and the
    /// iconic 7-piece "Arrivederci" zipper shatter finisher with 3D ballistic bounces on Fuyuki.unity!
    /// </summary>
    public static class BrunoCharacterZipperShowcase
    {
        const string BrunoFbxPath = "Assets/Art/Heroes/bruno/bruno.fbx";
        const string StandFbxPath = "Assets/Art/Heroes/bruno/bruno_stand.fbx";
        const string LeiHengFbxPath = "Assets/Art/Heroes/lei_heng/lei_heng.fbx";
        const string RicardoFbxPath = "Assets/Art/Heroes/ricardo/ricardo.fbx";
        const string MetalBatFbxPath = "Assets/Art/Heroes/metal_bat/metal_bat.fbx";
        const string OutDir = @"C:\Users\glebu\.gemini\antigravity\brain\4729d7e3-8c39-4724-b0c2-ccb63eae37ab\scratch\unity_shots\char_zippers";

        [MenuItem("Fbt/VFX/Render Bruno Character Zipper Showcase")]
        public static void CaptureCharacterZippers()
        {
            BrunoVfxShowcase.EnsureAssets();
            Directory.CreateDirectory(OutDir);

            EditorSceneManager.OpenScene("Assets/Scenes/Fuyuki.unity", OpenSceneMode.Single);
            Shader.SetGlobalFloat("_FbtFowEnabled", 0f);
            Shader.SetGlobalFloat("_FbtMapTimeActive", 1f);
            Shader.SetGlobalFloat("_FbtMapTime", 12.5f);

            var mapWorld = UnityEngine.Object.FindFirstObjectByType<MapWorld>();
            if (mapWorld != null)
                typeof(MapWorld).GetMethod("OnEnable", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(mapWorld, null);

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
            var leiHengPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LeiHengFbxPath);
            var ricardoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RicardoFbxPath);
            var metalBatPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MetalBatFbxPath);

            if (brunoPrefab == null || standPrefab == null || leiHengPrefab == null || ricardoPrefab == null || metalBatPrefab == null)
            {
                Debug.LogError("BrunoCharacterZipperShowcase: missing hero FBX prefabs.");
                return;
            }

            Vector3 plaza = new Vector3(-14.6f, WorldScale.GroundY(-14.6f, 5.8f), 5.8f);

            var stageRoot = new GameObject("__BrunoCharZipperStage");
            var camGo = new GameObject("__BrunoCharZipperCam");
            camGo.transform.SetParent(stageRoot.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 34f;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 240f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.allowHDR = true;

            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;

            var groundZippers = new BrunoZipperVfx(stageRoot.transform);
            var bodyZippers = new BrunoBodyZipperVfx(stageRoot.transform, groundZippers);
            var kata = new BrunoKatakanaVfx(stageRoot.transform);

            GameObject SpawnPosed(GameObject prefab, Vector3 pos, Vector3 lookDir, string preferredClip, float normTime)
            {
                var go = UnityEngine.Object.Instantiate(prefab, stageRoot.transform);
                go.transform.position = pos;
                Vector3 fwd = new Vector3(lookDir.x, 0f, lookDir.z);
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                go.transform.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);

                var anim = go.GetComponent<Animation>();
                if (anim != null)
                {
                    AnimationState picked = null;
                    if (!string.IsNullOrEmpty(preferredClip))
                    {
                        foreach (AnimationState st in anim)
                        {
                            if (st.name.Equals(preferredClip, StringComparison.OrdinalIgnoreCase)
                                || st.name.IndexOf(preferredClip, StringComparison.OrdinalIgnoreCase) >= 0)
                            { picked = st; break; }
                        }
                    }
                    if (picked == null)
                    {
                        foreach (AnimationState st in anim)
                        {
                            if (st.name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0
                                || st.name.IndexOf("stand", StringComparison.OrdinalIgnoreCase) >= 0)
                            { picked = st; break; }
                        }
                    }
                    if (picked == null) foreach (AnimationState st in anim) { picked = st; break; }
                    if (picked != null)
                    {
                        anim.Play(picked.name);
                        picked.time = picked.length * Mathf.Clamp01(normTime);
                        anim.Sample();
                    }
                }
                return go;
            }

            void RenderShot(string filename, Vector3 camPos, Vector3 target, float fov = 34f)
            {
                cam.fieldOfView = fov;
                cam.transform.position = camPos;
                cam.transform.LookAt(target, Vector3.up);
                kata.Step(0.001f, cam);
                groundZippers.Step(0.001f, cam);
                bodyZippers.Step(0.001f);

                for (int i = 0; i < 3; i++) cam.Render();

                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;

                string path = Path.Combine(OutDir, filename);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                Debug.Log($"BrunoCharacterZipperShowcase: wrote {path}");
            }

            void ClearStage(params GameObject[] objs)
            {
                bodyZippers.Clear();
                groundZippers.Clear();
                kata.Clear();
                for (int i = 0; i < objs.Length; i++)
                    if (objs[i] != null) UnityEngine.Object.DestroyImmediate(objs[i]);
            }

            try
            {
                // ================================================================
                // SHOT A01 + A02 + A03: ICONIC "ARRIVEDERCI" 7-PIECE SHATTER ON LEI HENG
                // (Tension Cracks -> Mid-Air 7-Piece Explosion -> Scattered Ground Aftermath!)
                // ================================================================
                {
                    Vector3 vPos = plaza;
                    Vector3 vFwd = new Vector3(-0.22f, 0f, -0.97f).normalized;
                    var victim = SpawnPosed(leiHengPrefab, vPos, vFwd, "stand", 0.20f);
                    var stand = SpawnPosed(standPrefab, vPos + new Vector3(-1.32f, 0.14f, -0.35f), new Vector3(0.92f, 0f, 0.38f), "spell_channel_one", 0.42f);
                    var bruno = SpawnPosed(brunoPrefab, vPos + new Vector3(-2.15f, 0f, -0.85f), new Vector3(0.90f, 0f, 0.42f), "stand", 0.18f);

                    var rends = victim.GetComponentsInChildren<Renderer>(true);
                    Vector3 blowDir = new Vector3(0.75f, 0f, 0.66f).normalized;
                    bodyZippers.SpawnArrivederciShatter(victim.transform, rends, null, vFwd, blowDir,
                        tensionDur: 0.26f, burstForce: 2.9f, toothScale: 0.38f);

                    // Step into tension crack peak (t = 0.22s): glowing golden zipper grid across whole body!
                    for (int k = 0; k < 11; k++) { bodyZippers.Step(0.02f); groundZippers.Step(0.02f, cam); }
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.A,  vPos + new Vector3(-0.55f, 2.30f,  0.10f), Vector3.zero, BrunoKatakanaVfx.Palette.BrunoDeepBlue, size: 0.72f, tiltDeg: -14f, startProgress: 0.26f);
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Ri, vPos + new Vector3( 0.85f, 2.15f,  0.05f), Vector3.zero, BrunoKatakanaVfx.Palette.StickyCobalt,  size: 0.70f, tiltDeg:  10f, startProgress: 0.28f);

                    RenderShot("a01_arrivederci_tension_cracks.png",
                        vPos + new Vector3(-0.45f, 2.10f, -4.10f),
                        vPos + new Vector3(-0.45f, 1.25f, 0.0f), 36f);

                    // Step into peak mid-air 7-piece explosion (t = 0.50s)!
                    kata.Clear();
                    for (int k = 0; k < 14; k++) { bodyZippers.Step(0.02f); groundZippers.Step(0.02f, cam); }
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Ba, vPos + new Vector3( 0.35f, 2.75f,  0.45f), Vector3.zero, BrunoKatakanaVfx.Palette.BrunoDeepBlue, size: 0.92f, tiltDeg: -10f, startProgress: 0.22f);
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Zu, vPos + new Vector3( 1.55f, 1.95f,  0.30f), Vector3.zero, BrunoKatakanaVfx.Palette.StickyCobalt,  size: 0.84f, tiltDeg:  12f, startProgress: 0.24f);
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Do, vPos + new Vector3(-0.55f, 2.45f,  0.15f), Vector3.zero, BrunoKatakanaVfx.Palette.BrunoIndigo,   size: 0.76f, tiltDeg:  -8f, startProgress: 0.26f);

                    RenderShot("a02_arrivederci_mid_explosion.png",
                        vPos + new Vector3(-0.35f, 2.65f, -5.05f),
                        vPos + new Vector3(0.25f, 1.45f, 0.35f), 38f);

                    // Step all the way to settled ground scatter aftermath (t = 1.65s)!
                    kata.Clear();
                    for (int k = 0; k < 58; k++) { bodyZippers.Step(0.02f); groundZippers.Step(0.02f, cam); }
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Go, vPos + new Vector3(-1.45f, 1.95f, -0.35f), Vector3.zero, BrunoKatakanaVfx.Palette.BrunoIndigo,   size: 0.72f, tiltDeg:  -9f, startProgress: 0.30f);
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Go, vPos + new Vector3(-2.35f, 1.45f, -0.60f), Vector3.zero, BrunoKatakanaVfx.Palette.BrunoDeepBlue, size: 0.56f, tiltDeg:   8f, startProgress: 0.34f);

                    RenderShot("a03_arrivederci_ground_scatter.png",
                        vPos + new Vector3(0.15f, 3.65f, -4.65f),
                        vPos + new Vector3(0.55f, 0.65f, 0.85f), 38f);
                    ClearStage(victim, stand, bruno);
                }

                // ================================================================
                // SHOT A04: 7-PIECE ARRIVEDERCI SHATTER ON RICARDO (Proves universal hero rig support!)
                // ================================================================
                {
                    Vector3 vPos = plaza;
                    Vector3 vFwd = new Vector3(-0.22f, 0f, -0.97f).normalized;
                    var victim = SpawnPosed(ricardoPrefab, vPos, vFwd, "stand", 0.15f);
                    var stand = SpawnPosed(standPrefab, vPos + new Vector3(-1.48f, 0.14f, -0.35f), new Vector3(0.92f, 0f, 0.38f), "attack_two", 0.55f);

                    var rends = victim.GetComponentsInChildren<Renderer>(true);
                    Vector3 blowDir = new Vector3(0.68f, 0f, 0.73f).normalized;
                    bodyZippers.SpawnArrivederciShatter(victim.transform, rends, null, vFwd, blowDir,
                        tensionDur: 0.24f, burstForce: 3.1f, toothScale: 0.40f);

                    for (int k = 0; k < 24; k++) { bodyZippers.Step(0.02f); groundZippers.Step(0.02f, cam); }
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Ba, vPos + new Vector3( 0.45f, 2.85f, 0.35f), Vector3.zero, BrunoKatakanaVfx.Palette.BrunoDeepBlue, size: 0.90f, tiltDeg: -10f, startProgress: 0.24f);
                    kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Zu, vPos + new Vector3( 1.65f, 1.95f, 0.25f), Vector3.zero, BrunoKatakanaVfx.Palette.StickyCobalt,  size: 0.82f, tiltDeg:  12f, startProgress: 0.26f);

                    RenderShot("a04_arrivederci_ricardo_shatter.png",
                        vPos + new Vector3(-0.25f, 2.75f, -5.15f),
                        vPos + new Vector3(0.20f, 1.48f, 0.30f), 38f);
                    ClearStage(victim, stand);
                }

                // ================================================================
                // LIVE ANIMATION: 52-Frame Full "ARRIVEDERCI" 7-Piece Shatter -> Bounce -> Scatter!
                // ================================================================
                {
                    string animDir = Path.Combine(OutDir, "arrivederci_frames");
                    Directory.CreateDirectory(animDir);

                    var animRt = new RenderTexture(800, 450, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                    cam.targetTexture = animRt;
                    cam.fieldOfView = 37f;

                    Vector3 vPos = plaza;
                    Vector3 vFwd = new Vector3(-0.20f, 0f, -0.98f).normalized;
                    var victim = SpawnPosed(metalBatPrefab, vPos, vFwd, "stand", 0.20f);
                    var stand = SpawnPosed(standPrefab, vPos + new Vector3(-1.35f, 0.14f, -0.35f), new Vector3(0.92f, 0f, 0.38f), "attack_two", 0.52f);

                    cam.transform.position = vPos + new Vector3(0.05f, 3.05f, -5.05f);
                    cam.transform.LookAt(vPos + new Vector3(0.35f, 1.15f, 0.45f), Vector3.up);

                    var rends = victim.GetComponentsInChildren<Renderer>(true);
                    Vector3 blowDir = new Vector3(0.72f, 0f, 0.69f).normalized;
                    bodyZippers.SpawnArrivederciShatter(victim.transform, rends, null, vFwd, blowDir,
                        tensionDur: 0.28f, burstForce: 2.95f, toothScale: 0.38f);

                    const int totalFrames = 52;
                    float dt = 1.72f / totalFrames;
                    var tex = new Texture2D(animRt.width, animRt.height, TextureFormat.RGB24, false);

                    for (int fi = 0; fi < totalFrames; fi++)
                    {
                        if (fi == 2)
                            kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Ji, vPos + new Vector3(-0.65f, 1.75f, -0.10f), new Vector3(-0.20f, 0.22f, 0f),
                                BrunoKatakanaVfx.Palette.StickyCobalt, size: 0.64f, duration: 0.42f, tiltDeg: -10f);
                        if (fi == 9)
                        {
                            kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Ba, vPos + new Vector3( 0.45f, 2.35f, 0.25f), new Vector3(0.25f, 0.38f, 0f),
                                BrunoKatakanaVfx.Palette.BrunoDeepBlue, size: 0.90f, duration: 0.64f, tiltDeg: -12f);
                            kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Zu, vPos + new Vector3( 1.45f, 1.75f, 0.25f), new Vector3(0.35f, 0.25f, 0f),
                                BrunoKatakanaVfx.Palette.StickyCobalt, size: 0.78f, duration: 0.58f, tiltDeg: 10f);
                        }
                        if (fi == 26)
                            kata.SpawnGlyph(BrunoKatakanaVfx.Glyph.Do, vPos + new Vector3( 1.65f, 1.10f, 0.85f), new Vector3(0.10f, 0.28f, 0f),
                                BrunoKatakanaVfx.Palette.BrunoIndigo, size: 0.70f, duration: 0.65f, tiltDeg: 8f);

                        bodyZippers.Step(fi == 0 ? 0.01f : dt);
                        groundZippers.Step(fi == 0 ? 0.01f : dt, cam);
                        kata.Step(fi == 0 ? 0.01f : dt, cam);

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
                    ClearStage(victim, stand);
                    Debug.Log($"BrunoCharacterZipperShowcase: wrote {totalFrames} Arrivederci frames to {animDir}");
                }
            }
            finally
            {
                bodyZippers.Dispose();
                groundZippers.Dispose();
                kata.Dispose();
                cam.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(stageRoot);
            }
        }
    }
}
