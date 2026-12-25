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
    /// Renders real URP showcase screenshots on Fuyuki.unity demonstrating all 4 Heaven's Door VFX:
    ///   1) Victim's face peeling open sideways like a 3D manga book
    ///   2) Kishibe Rohan physically ripping a jagged manga page out of a target
    ///   3) Waving 3D torn manga rule page hovering above a target's head
    ///   4) Skill button ripped straight off the Combat HUD (mid-rip curling flap + torn-paper hole!)
    /// </summary>
    public static class RohanVfxShowcase
    {
        const string RohanFbxPath = "Assets/Art/Heroes/rohan/rohan.fbx";
        const string StandFbxPath = "Assets/Art/Heroes/rohan/rohan_stand.fbx";
        const string LeiHengFbxPath = "Assets/Art/Heroes/lei_heng/lei_heng.fbx";
        const string BrunoFbxPath = "Assets/Art/Heroes/bruno/bruno.fbx";
        const string ZenitsuFbxPath = "Assets/Art/Heroes/Zenitsu/HeroGmZenitsu.fbx";
        const string RicardoFbxPath = "Assets/Art/Heroes/ricardo/ricardo.fbx";

        const string PageTex1Path = "Assets/Art/Heroes/rohan/vfx/t_4rhn01_page1.png";
        const string PageTex2Path = "Assets/Art/Heroes/rohan/vfx/t_4rhn01_page2.png";
        const string HdrSketchPath = "Assets/Art/Heroes/rohan/vfx/4rhn01_eff_2d_hdr01.png";
        const string TrailTexPath = "Assets/Art/Heroes/rohan/vfx/4rhn01_eff_trail00.png";
        const string ParticleTexPath = "Assets/Art/Heroes/rohan/vfx/4rhn01_eff_particle00.png";

        const string PageRefMatPath = "Assets/Fbt/View/Resources/Vfx/RohanMangaPageRef.mat";
        const string SketchRefMatPath = "Assets/Fbt/View/Resources/Vfx/RohanSketchAuraRef.mat";

        const string OutDir = @"C:\Users\glebu\.gemini\antigravity\brain\6a9609ae-8577-4bd5-b602-1783d33a2e37\scratch\rohan_vfx_showcase";

        [MenuItem("Fbt/VFX/Ensure Rohan VFX Assets")]
        public static void EnsureAssets()
        {
            EnsureRefMat(PageRefMatPath, "Fbt/RohanMangaPage", AssetDatabase.LoadAssetAtPath<Texture2D>(PageTex1Path));
            EnsureRefMat(SketchRefMatPath, "Fbt/RohanSketchAura", AssetDatabase.LoadAssetAtPath<Texture2D>(HdrSketchPath));
            AssetDatabase.SaveAssets();
        }

        static void EnsureRefMat(string assetPath, string shaderName, Texture2D tex)
        {
            var sh = Shader.Find(shaderName);
            if (sh == null)
            {
                Debug.LogError($"RohanVfxShowcase: shader '{shaderName}' not found!");
                return;
            }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(assetPath));
                mat = new Material(sh) { name = Path.GetFileNameWithoutExtension(assetPath) };
                if (tex != null) mat.SetTexture("_MainTex", tex);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = sh;
                if (tex != null) mat.SetTexture("_MainTex", tex);
                EditorUtility.SetDirty(mat);
            }
        }

        [MenuItem("Fbt/VFX/Render Rohan Heaven's Door Showcase")]
        public static void CaptureAll()
        {
            EnsureAssets();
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

            var rohanPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RohanFbxPath);
            var standPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StandFbxPath);
            var leiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LeiHengFbxPath);
            var brunoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BrunoFbxPath);

            var page1 = AssetDatabase.LoadAssetAtPath<Texture2D>(PageTex1Path);
            var page2 = AssetDatabase.LoadAssetAtPath<Texture2D>(PageTex2Path);
            var hdrSketch = AssetDatabase.LoadAssetAtPath<Texture2D>(HdrSketchPath);
            var trailTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TrailTexPath);
            var partTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ParticleTexPath);
            var leiEIcon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Fbt/View/Resources/Hud/lei_heng_e.png");

            Vector3 plaza = new Vector3(-14.6f, WorldScale.GroundY(-14.6f, 5.8f), 5.8f);

            var stageRoot = new GameObject("__RohanVfxShowcaseStage");
            var camGo = new GameObject("__RohanVfxShowcaseCam");
            camGo.transform.SetParent(stageRoot.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 34f;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 240f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.allowHDR = true;

            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;

            var vfx = new RohanPageVfx(stageRoot.transform, page1, page2, hdrSketch, trailTex, partTex) { IgnoreFow = true };

            GameObject SpawnPosed(GameObject prefab, Vector3 pos, Vector3 lookDir, string clipName, float normTime)
            {
                var go = UnityEngine.Object.Instantiate(prefab, stageRoot.transform);
                go.transform.position = pos;
                Vector3 fwd = new Vector3(lookDir.x, 0f, lookDir.z);
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                go.transform.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);

                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    smr.updateWhenOffscreen = true;

                var anim = go.GetComponent<Animation>();
                if (anim != null)
                {
                    AnimationState picked = null;
                    if (!string.IsNullOrEmpty(clipName))
                    {
                        foreach (AnimationState st in anim)
                        {
                            if (st.name.Equals(clipName, StringComparison.OrdinalIgnoreCase))
                            { picked = st; break; }
                        }
                        if (picked == null)
                        {
                            foreach (AnimationState st in anim)
                            {
                                if (st.name.IndexOf(clipName, StringComparison.OrdinalIgnoreCase) >= 0)
                                { picked = st; break; }
                            }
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

            Texture2D CaptureTex(Vector3 camPos, Vector3 target, float fov = 34f)
            {
                cam.fieldOfView = fov;
                cam.transform.position = camPos;
                cam.transform.LookAt(target, Vector3.up);
                vfx.Step(0.001f, cam);
                for (int i = 0; i < 3; i++) cam.Render();

                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                return tex;
            }

            void SaveShot(string filename, Vector3 camPos, Vector3 target, float fov = 34f)
            {
                var tex = CaptureTex(camPos, target, fov);
                string path = Path.Combine(OutDir, filename);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                Debug.Log($"RohanVfxShowcase: wrote {path}");
            }

            void ClearObjs(params GameObject[] objs)
            {
                vfx.Clear();
                for (int i = 0; i < objs.Length; i++)
                    if (objs[i] != null) UnityEngine.Object.DestroyImmediate(objs[i]);
            }

            try
            {
                // =============================================================
                // SHOT 1: VICTIM'S FACE OPENS LIKE A MANGA BOOK (CLEAR MULTI-ANGLE + 3-STEP SEQUENCE!)
                // =============================================================
                {
                    Vector3 vPos = plaza;
                    Vector3 vFwd = new Vector3(-0.32f, 0f, -0.95f).normalized;
                    Vector3 vRight = Vector3.Cross(Vector3.up, vFwd).normalized;
                    var victim = SpawnPosed(leiPrefab, vPos, vFwd, "stand", 0.15f);

                    // 1A: Clean 3-stage opening triptych (25% -> 62% -> 100%) on Lei Heng's face, zero clutter!
                    float[] stages = { 0.28f, 0.62f, 1.00f };
                    var triptych = new Texture2D(1280, 720, TextureFormat.RGBA32, false);
                    int colW = 1280 / 3;
                    for (int s = 0; s < 3; s++)
                    {
                        vfx.Clear();
                        vfx.SpawnFaceBookOpen(victim.transform, vFwd, duration: 4f, manualOpen01: stages[s], spawnSketchFlash: false);
                        for (int k = 0; k < 6; k++) vfx.Step(0.02f, cam);

                        // Slight elevated 3/4 front angle so the center spine gutter & gull-wing arch read clearly!
                        Vector3 cPos = vPos + vFwd * 1.15f + vRight * 0.24f + Vector3.up * 2.24f;
                        Vector3 cTgt = vPos + Vector3.up * 1.96f;
                        var frame = CaptureTex(cPos, cTgt, fov: 30f);
                        int srcX0 = (frame.width - colW) / 2;
                        var block = frame.GetPixels(srcX0, 0, colW, 720);
                        triptych.SetPixels(s * colW, 0, colW, 720, block);
                        UnityEngine.Object.DestroyImmediate(frame);
                    }
                    // Crisp gold divider lines between the 3 progression stages
                    FillRect(triptych, colW - 2, 0, 4, 720, new Color(0.84f, 0.68f, 0.36f, 1f));
                    FillRect(triptych, colW * 2 - 2, 0, 4, 720, new Color(0.84f, 0.68f, 0.36f, 1f));
                    triptych.Apply();
                    File.WriteAllBytes(Path.Combine(OutDir, "01_face_book_open.png"), triptych.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(triptych);

                    // 1B: Clean hero close-up from elevated 3/4 angle (100% open, no sketch clutter) showing spine valley & page stacks!
                    vfx.Clear();
                    vfx.SpawnFaceBookOpen(victim.transform, vFwd, duration: 4f, manualOpen01: 1.0f, spawnSketchFlash: false);
                    for (int k = 0; k < 6; k++) vfx.Step(0.02f, cam);
                    SaveShot("01b_face_book_angle.png",
                        vPos + vFwd * 0.92f + vRight * 0.48f + Vector3.up * 2.34f,
                        vPos + Vector3.up * 1.98f,
                        fov: 28f);

                    // 1C: Full combat presentation with Heaven's Door Stand & sketch flash behind Lei Heng
                    var stand = SpawnPosed(standPrefab, vPos + new Vector3(-0.95f, 0.12f, -0.55f), new Vector3(0.88f, 0f, 0.47f), "spa_04_hit", 0.55f);
                    var rohan = SpawnPosed(rohanPrefab, vPos + new Vector3(-1.85f, 0f, -1.05f), new Vector3(0.85f, 0f, 0.52f), "spa_02", 0.48f);
                    vfx.Clear();
                    vfx.SpawnFaceBookOpen(victim.transform, vFwd, duration: 4f, manualOpen01: 1.0f, spawnSketchFlash: true);
                    for (int k = 0; k < 14; k++) vfx.Step(0.02f, cam);
                    SaveShot("01c_face_book_combat.png",
                        vPos + new Vector3(-0.88f, 2.15f, -2.05f),
                        vPos + new Vector3(-0.18f, 1.88f, -0.05f),
                        fov: 32f);

                    ClearObjs(victim, stand, rohan);
                }

                // =============================================================
                // SHOT 1D..1F: FACE-BOOK FIT CHECK ON BRUNO, ZENITSU & RICARDO!
                // =============================================================
                {
                    var heroDefs = new (string name, string path)[]
                    {
                        ("bruno", BrunoFbxPath),
                        ("zenitsu", ZenitsuFbxPath),
                        ("ricardo", RicardoFbxPath),
                    };
                    Vector3 vPos = plaza;
                    Vector3 vFwd = new Vector3(-0.32f, 0f, -0.95f).normalized;
                    Vector3 vRight = Vector3.Cross(Vector3.up, vFwd).normalized;

                    for (int h = 0; h < heroDefs.Length; h++)
                    {
                        var pref = AssetDatabase.LoadAssetAtPath<GameObject>(heroDefs[h].path);
                        if (pref == null) continue;
                        var go = SpawnPosed(pref, vPos, vFwd, "stand", 0.12f);

                        // 2-panel side-by-side: LEFT = front close-up, RIGHT = elevated 3/4 close-up
                        var sheet = new Texture2D(1280, 720, TextureFormat.RGBA32, false);
                        vfx.Clear();
                        vfx.SpawnFaceBookOpen(go.transform, vFwd, duration: 4f, manualOpen01: 1.0f, spawnSketchFlash: false);
                        for (int k = 0; k < 5; k++) vfx.Step(0.02f, cam);

                        Vector3 headPos = vPos + Vector3.up * 1.85f;
                        foreach (Transform ch in stageRoot.transform)
                            if (ch.name.StartsWith("RohanFaceBook_", StringComparison.Ordinal)) { headPos = ch.position; break; }

                        for (int view = 0; view < 2; view++)
                        {
                            Vector3 cPos = view == 0
                                ? headPos + vFwd * 1.15f + vRight * 0.14f + Vector3.up * 0.14f
                                : headPos + vFwd * 0.92f + vRight * 0.48f + Vector3.up * 0.34f;
                            Vector3 cTgt = headPos - Vector3.up * 0.04f;
                            var frame = CaptureTex(cPos, cTgt, fov: 28f);
                            sheet.SetPixels(view * 640, 0, 640, 720, frame.GetPixels(320, 0, 640, 720));
                            UnityEngine.Object.DestroyImmediate(frame);
                        }
                        FillRect(sheet, 638, 0, 4, 720, new Color(0.84f, 0.68f, 0.36f, 1f));
                        sheet.Apply();
                        File.WriteAllBytes(Path.Combine(OutDir, $"01_hero_{heroDefs[h].name}.png"), sheet.EncodeToPNG());
                        UnityEngine.Object.DestroyImmediate(sheet);
                        ClearObjs(go);
                    }
                }

                // =============================================================
                // SHOT 2: ROHAN PHYSICALLY RIPS A MANGA PAGE OUT OF A TARGET!
                // =============================================================
                {
                    Vector3 vPos = plaza + new Vector3(0.60f, 0f, 0.20f);
                    Vector3 rPos = plaza + new Vector3(-0.78f, 0f, -0.25f);
                    Vector3 vFwd = (rPos - vPos).normalized;
                    Vector3 rFwd = (vPos - rPos).normalized;

                    var victim = SpawnPosed(brunoPrefab, vPos, vFwd, "hurt", 0.35f);
                    var rohan = SpawnPosed(rohanPrefab, rPos, rFwd, "spa_01_hit", 0.52f);
                    var stand = SpawnPosed(standPrefab, rPos + new Vector3(-0.75f, 0.15f, 0.65f), rFwd, "spa_05_01", 0.48f);

                    // Victim's face is opened as a book while Rohan rips a jagged page straight out of it!
                    vfx.SpawnFaceBookOpen(victim.transform, vFwd, duration: 4f, manualOpen01: 0.85f, spawnSketchFlash: false);
                    vfx.SpawnPageRip(victim.transform, vFwd, rohan.transform,
                        rPos + Vector3.up * 1.48f + rFwd * 0.48f,
                        optionalSkillIcon: leiEIcon, duration: 2.0f, manualProgress01: 0.46f);

                    for (int k = 0; k < 10; k++) vfx.Step(0.02f, cam);

                    SaveShot("02_rohan_page_rip.png",
                        plaza + new Vector3(0.15f, 1.98f, -2.95f),
                        plaza + new Vector3(-0.08f, 1.48f, 0.05f),
                        fov: 32f);

                    ClearObjs(victim, rohan, stand);
                }

                // =============================================================
                // SHOT 3: FLOATING MANGA PAGE OVERHEAD (GAMEPLAY + CLOSEUP!)
                // =============================================================
                {
                    Vector3 vPos = plaza + new Vector3(0.75f, 0f, 0.25f);
                    Vector3 rPos = plaza + new Vector3(-1.35f, 0f, -0.45f);
                    Vector3 vFwd = (rPos - vPos).normalized;
                    Vector3 rFwd = (vPos - rPos).normalized;

                    var victim = SpawnPosed(leiPrefab, vPos, vFwd, "stand", 0.12f);
                    var rohan = SpawnPosed(rohanPrefab, rPos, rFwd, "stand", 0.0f);
                    var stand = SpawnPosed(standPrefab, rPos + new Vector3(-0.65f, 0.05f, 0.72f), rFwd, "stand", 0.0f);

                    vfx.SpawnOverheadPage(victim.transform, optionalRuleIcon: null, duration: 6f, manualWrite01: 0.62f);
                    for (int k = 0; k < 12; k++) vfx.Step(0.03f, cam);

                    // Shot 3a: Dramatic close-up of the floating overhead rule page
                    SaveShot("03a_overhead_page_closeup.png",
                        vPos + new Vector3(-0.35f, 2.75f, -3.15f),
                        vPos + new Vector3(0.0f, 2.20f, 0.0f),
                        fov: 32f);

                    // Shot 3b: Real isometric gameplay camera view (showing readability in combat!)
                    SaveShot("03b_overhead_page_gameplay.png",
                        plaza + new Vector3(0.0f, 7.6f, -7.8f),
                        plaza + new Vector3(0.0f, 1.25f, 0.1f),
                        fov: 36f);

                    // =============================================================
                    // SHOTS 4a + 4b: TORN HUD SKILL BUTTON ("дырка на бумаге вместо скилла")
                    // Composited live over real Fuyuki gameplay with FBT Combat HUD!
                    // =============================================================
                    var bgMid = CaptureTex(plaza + new Vector3(0.0f, 7.2f, -7.6f), plaza + new Vector3(0.0f, 1.1f, 0.1f), 36f);
                    CompositeCombatHud(bgMid, ripProgress01: 0.44f, page2, isMidRip: true);
                    File.WriteAllBytes(Path.Combine(OutDir, "04a_hud_torn_mid_rip.png"), bgMid.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(bgMid);

                    var bgHole = CaptureTex(plaza + new Vector3(0.0f, 7.2f, -7.6f), plaza + new Vector3(0.0f, 1.1f, 0.1f), 36f);
                    CompositeCombatHud(bgHole, ripProgress01: 1.0f, page2, isMidRip: false);
                    File.WriteAllBytes(Path.Combine(OutDir, "04b_hud_torn_hole.png"), bgHole.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(bgHole);

                    ClearObjs(victim, rohan, stand);
                }
            }
            finally
            {
                vfx.Dispose();
                cam.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(stageRoot);
            }

            Debug.Log($"RohanVfxShowcase: all shots written to {OutDir}");
        }

        // =====================================================================
        // REAL FBT COMBAT HUD BAR COMPOSITOR + 4x ZOOMED INSET OF TORN SLOT
        // =====================================================================
        static void CompositeCombatHud(Texture2D canvas, float ripProgress01, Texture2D mangaBack, bool isMidRip)
        {
            var portrait = MakeReadableCopy(AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Fbt/View/Resources/Hud/lei_heng_portrait.png"));
            string[] iconPaths =
            {
                "Assets/Fbt/View/Resources/Hud/lei_heng_q.png",
                "Assets/Fbt/View/Resources/Hud/lei_heng_w.png",
                "Assets/Fbt/View/Resources/Hud/lei_heng_e.png",
                "Assets/Fbt/View/Resources/Hud/lei_heng_d.png",
                "Assets/Fbt/View/Resources/Hud/lei_heng_f.png",
                "Assets/Fbt/View/Resources/Hud/lei_heng_r.png",
            };
            var icons = new Texture2D[iconPaths.Length];
            for (int i = 0; i < iconPaths.Length; i++)
                icons[i] = MakeReadableCopy(AssetDatabase.LoadAssetAtPath<Texture2D>(iconPaths[i]));
            var mangaRead = MakeReadableCopy(mangaBack);

            try
            {
                // Exact FBT bottom Combat HUD deck centered horizontally
                int deckW = 620, deckH = 114;
                int deckX = (canvas.width - deckW) / 2;
                int deckY = 18;

                // Dark slate deck background + warm gold top/outer border
                FillRect(canvas, deckX, deckY, deckW, deckH, new Color(0.045f, 0.055f, 0.095f, 0.92f));
                DrawBorder(canvas, deckX, deckY, deckW, deckH, 2, new Color(0.76f, 0.62f, 0.32f, 0.95f));
                // Inner accent line
                FillRect(canvas, deckX + 2, deckY + deckH - 4, deckW - 4, 2, new Color(0.92f, 0.78f, 0.44f, 0.65f));

                // Breakout Hero Portrait on left
                int pSize = 96;
                int pX = deckX + 12;
                int pY = deckY + 12;
                if (portrait != null) BlitTexture(canvas, portrait, pX, pY, pSize, pSize);
                DrawBorder(canvas, pX, pY, pSize, pSize, 2, new Color(0.84f, 0.68f, 0.36f, 1f));

                // HP & Mana bars under the skill row
                int barX = pX + pSize + 14;
                int barW = deckW - (barX - deckX) - 16;
                // HP bar (emerald green)
                FillRect(canvas, barX, deckY + 28, barW, 18, new Color(0.08f, 0.10f, 0.14f, 1f));
                FillRect(canvas, barX + 1, deckY + 29, Mathf.RoundToInt((barW - 2) * 0.78f), 16, new Color(0.18f, 0.68f, 0.32f, 1f));
                DrawBorder(canvas, barX, deckY + 28, barW, 18, 1, new Color(0.45f, 0.38f, 0.24f, 0.85f));
                // Mana bar (cobalt blue)
                FillRect(canvas, barX, deckY + 12, barW, 11, new Color(0.08f, 0.10f, 0.14f, 1f));
                FillRect(canvas, barX + 1, deckY + 13, Mathf.RoundToInt((barW - 2) * 0.64f), 9, new Color(0.20f, 0.48f, 0.88f, 1f));
                DrawBorder(canvas, barX, deckY + 12, barW, 11, 1, new Color(0.32f, 0.38f, 0.54f, 0.85f));

                // 6 Ability slots (Q W E D F R) — slot index 2 ('E') is ripped out by Heaven's Door!
                int slotSize = 58;
                int slotGap = 10;
                int slotY = deckY + 51;
                int tornIdx = 2;
                char[] keys = { 'Q', 'W', 'E', 'D', 'F', 'R' };

                for (int i = 0; i < icons.Length; i++)
                {
                    int sx = barX + i * (slotSize + slotGap);
                    if (i == tornIdx)
                    {
                        CompositeTornSlotOnto(canvas, sx, slotY, slotSize,
                            icons[i], mangaRead, ripProgress01, seed: 7.31f, drawGoldBorder: true);
                    }
                    else
                    {
                        CompositeTornSlotOnto(canvas, sx, slotY, slotSize,
                            icons[i], mangaRead, ripProgress01: 0f, seed: 1f, drawGoldBorder: true);
                    }
                    // Tiny keycap pill at bottom-center of each intact slot
                    int kw = 18, kh = 14;
                    int kx = sx + (slotSize - kw) / 2;
                    int ky = slotY - 5;
                    if (i != tornIdx)
                    {
                        FillRect(canvas, kx, ky, kw, kh, new Color(0.05f, 0.06f, 0.10f, 0.96f));
                        DrawBorder(canvas, kx, ky, kw, kh, 1, new Color(0.76f, 0.62f, 0.32f, 0.95f));
                        DrawTinyGlyph(canvas, keys[i], kx + 6, ky + 4, new Color(0.95f, 0.91f, 0.78f, 1f));
                    }
                }

                // 4x ZOOMED CLOSE-UP INSET of the torn HUD slot right in the upper-right corner!
                int insetSlot = 186;
                int insetPad = 48;
                int insetBoxW = insetSlot + insetPad * 2;
                int insetBoxH = insetSlot + insetPad * 2;
                int insetX = canvas.width - insetBoxW - 28;
                int insetY = canvas.height - insetBoxH - 28;

                // Subtle dark callout frame + emerald-gold Heaven's Door accent border
                FillRect(canvas, insetX, insetY, insetBoxW, insetBoxH, new Color(0.045f, 0.055f, 0.095f, 0.94f));
                DrawBorder(canvas, insetX, insetY, insetBoxW, insetBoxH, 2, new Color(0.42f, 0.92f, 0.64f, 0.95f));
                CompositeTornSlotOnto(canvas, insetX + insetPad, insetY + insetPad, insetSlot,
                    icons[tornIdx], mangaRead, ripProgress01, seed: 7.31f, drawGoldBorder: true);

                canvas.Apply();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(portrait);
                for (int i = 0; i < icons.Length; i++) UnityEngine.Object.DestroyImmediate(icons[i]);
                UnityEngine.Object.DestroyImmediate(mangaRead);
            }
        }

        static void CompositeTornSlotOnto(Texture2D canvas, int x, int y, int size, Texture2D icon,
            Texture2D mangaRead, float ripProgress01, float seed, bool drawGoldBorder)
        {
            if (icon != null) BlitTexture(canvas, icon, x, y, size, size);
            if (ripProgress01 > 0f)
            {
                var hole = RohanHudTearVfx.GetOrCreateTornHoleTexture(Mathf.Clamp(size, 64, 256), seed);
                if (hole != null) BlitTexture(canvas, hole, x, y, size, size);
            }
            if (drawGoldBorder)
                DrawBorder(canvas, x, y, size, size, 2, new Color(0.76f, 0.62f, 0.32f, 0.95f));
        }

        static Texture2D MakeReadableCopy(Texture2D src)
        {
            if (src == null) return null;
            var tmp = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(src, tmp);
            var prev = RenderTexture.active;
            RenderTexture.active = tmp;
            var copy = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
            copy.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(tmp);
            return copy;
        }

        static void FillRect(Texture2D tex, int x, int y, int w, int h, Color col)
        {
            for (int dy = 0; dy < h; dy++)
            {
                int py = y + dy;
                if (py < 0 || py >= tex.height) continue;
                for (int dx = 0; dx < w; dx++)
                {
                    int px = x + dx;
                    if (px < 0 || px >= tex.width) continue;
                    Color d = tex.GetPixel(px, py);
                    float a = col.a;
                    tex.SetPixel(px, py, new Color(d.r * (1f - a) + col.r * a, d.g * (1f - a) + col.g * a, d.b * (1f - a) + col.b * a, 1f));
                }
            }
        }

        static void DrawBorder(Texture2D tex, int x, int y, int w, int h, int t, Color col)
        {
            FillRect(tex, x, y, w, t, col);
            FillRect(tex, x, y + h - t, w, t, col);
            FillRect(tex, x, y, t, h, col);
            FillRect(tex, x + w - t, y, t, h, col);
        }

        static void BlitTexture(Texture2D dst, Texture2D src, int x, int y, int w, int h)
        {
            for (int dy = 0; dy < h; dy++)
            {
                int py = y + dy;
                if (py < 0 || py >= dst.height) continue;
                float v = (dy + 0.5f) / h;
                for (int dx = 0; dx < w; dx++)
                {
                    int px = x + dx;
                    if (px < 0 || px >= dst.width) continue;
                    float u = (dx + 0.5f) / w;
                    Color s = src.GetPixelBilinear(u, v);
                    Color d = dst.GetPixel(px, py);
                    float a = s.a;
                    dst.SetPixel(px, py, new Color(d.r * (1f - a) + s.r * a, d.g * (1f - a) + s.g * a, d.b * (1f - a) + s.b * a, 1f));
                }
            }
        }

        static void DrawTinyGlyph(Texture2D tex, char ch, int x, int y, Color col)
        {
            string[] rows;
            switch (ch)
            {
                case 'Q': rows = new[] { "01110", "10001", "10001", "10101", "10010", "01101" }; break;
                case 'W': rows = new[] { "10001", "10001", "10101", "10101", "11011", "10001" }; break;
                case 'E': rows = new[] { "11111", "10000", "11110", "10000", "10000", "11111" }; break;
                case 'D': rows = new[] { "11110", "10001", "10001", "10001", "10001", "11110" }; break;
                case 'F': rows = new[] { "11111", "10000", "11110", "10000", "10000", "10000" }; break;
                case 'R': rows = new[] { "11110", "10001", "11110", "10100", "10010", "10001" }; break;
                default: return;
            }
            for (int r = 0; r < rows.Length; r++)
            {
                int py = y + (rows.Length - 1 - r);
                if (py < 0 || py >= tex.height) continue;
                for (int c = 0; c < rows[r].Length; c++)
                {
                    if (rows[r][c] != '1') continue;
                    int px = x + c;
                    if (px >= 0 && px < tex.width) tex.SetPixel(px, py, col);
                }
            }
        }
    }
}
