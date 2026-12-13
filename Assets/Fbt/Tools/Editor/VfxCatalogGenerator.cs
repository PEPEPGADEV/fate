using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Fbt.Vfx;
using Fbt.View;
using UnityEditor;
using UnityEngine;
using ParticleSystem = Fbt.Vfx.ParticleSystem;

namespace Fbt.Tools
{
    /// <summary>
    /// Renders multi-frame contact sheets of all imported WC3 (.mdx) and root Dota (.vpcf) effects
    /// into <c>docs/vfx_catalog/</c> and writes a searchable index to <c>docs/VFX_CATALOG.md</c>.
    /// </summary>
    public static partial class VfxCatalogGenerator
    {
        const string Wc3Root = "Assets/Art/VfxWc3/Resources/wc3";
        const string VpcfRoot = "Assets/Art/Vfx/Resources/vfx";
        const string ViewCodeRoot = "Assets/Fbt/View";
        const string CatalogDir = "docs/vfx_catalog";
        const string CatalogIndexPath = "docs/VFX_CATALOG.md";

        const int FrameSize = 160;
        const int FramesPerEffect = 3;
        const int HeaderHeight = 22;
        const int FrameGap = 2;
        const int TilePad = 8;
        const int ColsPerSheet = 3;
        const int RowsPerSheet = 5;
        const int EffectsPerSheet = ColsPerSheet * RowsPerSheet;
        const float SimDt = 1f / 60f;
        const float MaxPrepassTime = 1.6f;

        const int PreviewLayer = 31;
        static readonly Vector3 StudioOrigin = Vector3.zero;
        static readonly Color StudioBg = new Color(0.075f, 0.090f, 0.125f, 1f);
        static readonly Regex ChildRefRegex = new Regex(@"m_ChildRef\s*=\s*resource:""([^""]+)""", RegexOptions.Compiled);
        static readonly Regex UsedVfxRegex = new Regex(@"""((?:particles/[^""]+\.vpcf)|(?:[a-z0-9_/\\-]+\.mdx))""", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        sealed class CatalogEntry
        {
            public string Path;
            public string Group;
            public bool IsWc3;
            public bool IsLoop;
            public float Duration;
            public float SizeMeters;
            public string ColorName;
            public string Tags;
            public string UsedBy;
            public string SheetFile;
            public int CellIndex;
            public float[] SampleTimes;
            public Color32[][] Frames;
            public bool Empty;
        }

        [MenuItem("Fbt/VFX/Generate VFX Catalog")]
        public static void GenerateAll() => Run(includeWc3: true, includeVpcf: true);

        [MenuItem("Fbt/VFX/Generate VFX Catalog (WC3 Only)")]
        public static void GenerateWc3Only() => Run(includeWc3: true, includeVpcf: false);

        static void Run(bool includeWc3, bool includeVpcf)
        {
            if (Application.isPlaying)
            {
                Debug.LogError("VFX Catalog: exit Play Mode before generating the catalog.");
                return;
            }

            string repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string outDir = Path.Combine(repoRoot, CatalogDir);
            Directory.CreateDirectory(outDir);

            var usedBy = ScanUsedBy(Path.Combine(repoRoot, ViewCodeRoot));
            var entries = new List<CatalogEntry>();
            if (includeWc3) entries.AddRange(DiscoverWc3(Path.Combine(repoRoot, Wc3Root), usedBy));
            if (includeVpcf) entries.AddRange(DiscoverRootVpcf(Path.Combine(repoRoot, VpcfRoot), usedBy));

            if (entries.Count == 0)
            {
                Debug.LogWarning("VFX Catalog: no effects found to render.");
                return;
            }

            // Clear stale PNGs for the regenerated kinds.
            if (includeWc3) DeleteMatchingPngs(outDir, "wc3_*.png");
            if (includeVpcf) DeleteMatchingPngs(outDir, "vpcf_*.png");

            StudioRig rig = null;
            VfxPlayer previousPlayer = null;
            bool prevPaused = VfxPlayer.Paused;
            float prevScale = VfxPlayer.TimeScale;
            try
            {
                rig = CreateStudio();
                previousPlayer = VfxPlayer.EditorBeginSession(rig.Player, rig.Camera);
                VfxPlayer.Paused = false;
                VfxPlayer.TimeScale = 1f;

                for (int i = 0; i < entries.Count; i++)
                {
                    var e = entries[i];
                    if (EditorUtility.DisplayCancelableProgressBar(
                            "Generating VFX Catalog",
                            $"[{i + 1}/{entries.Count}] {e.Path}",
                            (float)i / entries.Count))
                        break;
                    CaptureEntry(rig, e);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                VfxPlayer.Paused = prevPaused;
                VfxPlayer.TimeScale = prevScale;
                if (rig != null)
                {
                    rig.Player.EditorClearEffects();
                    VfxPlayer.EditorEndSession(previousPlayer);
                    rig.Dispose();
                }
            }

            var wc3Entries = entries.Where(x => x.IsWc3 && x.Frames != null).ToList();
            var vpcfEntries = entries.Where(x => !x.IsWc3 && x.Frames != null).ToList();
            int wc3Sheets = WriteContactSheets(outDir, "wc3", wc3Entries);
            int vpcfSheets = WriteContactSheets(outDir, "vpcf", vpcfEntries);

            if (includeWc3 && includeVpcf)
                WriteMarkdownIndex(Path.Combine(repoRoot, CatalogIndexPath), wc3Entries, vpcfEntries);

            Debug.Log($"VFX Catalog generated: {wc3Entries.Count} WC3 ({wc3Sheets} sheets), {vpcfEntries.Count} Dota .vpcf ({vpcfSheets} sheets) -> {CatalogDir}");
        }

        static void DeleteMatchingPngs(string dir, string pattern)
        {
            if (!Directory.Exists(dir)) return;
            foreach (string f in Directory.GetFiles(dir, pattern)) File.Delete(f);
        }

        static Dictionary<string, string> ScanUsedBy(string viewDir)
        {
            var map = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            if (!Directory.Exists(viewDir)) return new Dictionary<string, string>();
            foreach (string file in Directory.GetFiles(viewDir, "*.cs", SearchOption.AllDirectories))
            {
                string fileName = Path.GetFileNameWithoutExtension(file);
                string owner = ShortOwnerLabel(fileName);
                string text = File.ReadAllText(file);
                foreach (Match m in UsedVfxRegex.Matches(text))
                {
                    string p = m.Groups[1].Value.Replace('\\', '/').ToLowerInvariant();
                    if (!map.TryGetValue(p, out var set)) map[p] = set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    set.Add(owner);
                }
            }
            return map.ToDictionary(kv => kv.Key, kv => string.Join(", ", kv.Value.OrderBy(s => s).Take(3)), StringComparer.OrdinalIgnoreCase);
        }

        static string ShortOwnerLabel(string fileName)
        {
            string s = fileName.Replace("AbilityVisuals.", "").Replace("UnitViews.", "").Replace("AbilityVisual", "shared");
            if (s.EndsWith("Fx", StringComparison.Ordinal) && s.Length > 2) s = s.Substring(0, s.Length - 2);
            if (s.EndsWith("Vfx", StringComparison.Ordinal) && s.Length > 3) s = s.Substring(0, s.Length - 3);
            return s.ToLowerInvariant();
        }

        static List<CatalogEntry> DiscoverWc3(string wc3Dir, Dictionary<string, string> usedBy)
        {
            var list = new List<CatalogEntry>();
            if (!Directory.Exists(wc3Dir)) return list;
            foreach (string full in Directory.GetFiles(wc3Dir, "*.mdx.bytes", SearchOption.AllDirectories))
            {
                string rel = full.Substring(wc3Dir.Length + 1).Replace('\\', '/').ToLowerInvariant();
                rel = rel.Substring(0, rel.Length - ".bytes".Length);
                usedBy.TryGetValue(rel, out string used);
                list.Add(new CatalogEntry
                {
                    Path = rel,
                    Group = rel.StartsWith("war3mapimported/", StringComparison.Ordinal) ? "wc3_custom" : "wc3_stock",
                    IsWc3 = true,
                    UsedBy = used ?? "-",
                });
            }
            list.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
            return list;
        }

        static List<CatalogEntry> DiscoverRootVpcf(string vpcfDir, Dictionary<string, string> usedBy)
        {
            var list = new List<CatalogEntry>();
            if (!Directory.Exists(vpcfDir)) return list;
            string[] allFiles = Directory.GetFiles(vpcfDir, "*.vpcf.txt", SearchOption.AllDirectories);
            var childSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string full in allFiles)
            {
                string text = File.ReadAllText(full);
                foreach (Match m in ChildRefRegex.Matches(text))
                    childSet.Add(m.Groups[1].Value.Replace('\\', '/').ToLowerInvariant());
            }

            foreach (string full in allFiles)
            {
                string rel = full.Substring(vpcfDir.Length + 1).Replace('\\', '/').ToLowerInvariant();
                rel = rel.Substring(0, rel.Length - ".txt".Length);
                bool directlyUsed = usedBy.TryGetValue(rel, out string used);
                if (childSet.Contains(rel) && !directlyUsed) continue;
                list.Add(new CatalogEntry
                {
                    Path = rel,
                    Group = ExtractVpcfGroup(rel),
                    IsWc3 = false,
                    UsedBy = used ?? "-",
                });
            }
            list.Sort((a, b) =>
            {
                int g = string.CompareOrdinal(a.Group, b.Group);
                return g != 0 ? g : string.CompareOrdinal(a.Path, b.Path);
            });
            return list;
        }

        static string ExtractVpcfGroup(string path)
        {
            var parts = path.Split('/');
            if (parts.Length >= 4 && parts[1] == "main" && (parts[2] == "vfx" || parts[2] == "heroes" || parts[2] == "masters"))
                return parts[3];
            if (parts.Length >= 3 && parts[1] == "custom") return "custom/" + parts[2];
            if (parts.Length >= 2) return parts[1];
            return "misc";
        }

        sealed class StudioRig : IDisposable
        {
            public GameObject Root;
            public VfxPlayer Player;
            public Camera Camera;
            public RenderTexture Rt;
            public Texture2D Readback;
            public Texture2D FloorTex;
            public Material FloorMat;
            public Color32[] BgCache;
            public Vector3 BgCamPos;
            public Quaternion BgCamRot;

            public void Dispose()
            {
                if (Camera != null) Camera.targetTexture = null;
                if (Rt != null) { Rt.Release(); UnityEngine.Object.DestroyImmediate(Rt); }
                if (Readback != null) UnityEngine.Object.DestroyImmediate(Readback);
                if (FloorTex != null) UnityEngine.Object.DestroyImmediate(FloorTex);
                if (FloorMat != null) UnityEngine.Object.DestroyImmediate(FloorMat);
                if (Root != null) UnityEngine.Object.DestroyImmediate(Root);
            }
        }

        static StudioRig CreateStudio()
        {
            var root = new GameObject("FbtVfxCatalogStudio") { hideFlags = HideFlags.HideAndDontSave };
            root.transform.position = StudioOrigin;

            var player = root.AddComponent<VfxPlayer>();

            var floorGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            floorGo.name = "StudioFloor";
            floorGo.layer = PreviewLayer;
            floorGo.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DestroyImmediate(floorGo.GetComponent<Collider>());
            floorGo.transform.SetParent(root.transform, false);
            floorGo.transform.localPosition = new Vector3(0f, -0.005f, 0f);
            floorGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            floorGo.transform.localScale = new Vector3(40f, 40f, 1f);

            var floorTex = CreateGridTexture();
            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            var floorMat = new Material(unlitShader) { hideFlags = HideFlags.HideAndDontSave };
            floorMat.mainTexture = floorTex;
            if (floorMat.HasProperty("_BaseMap")) floorMat.SetTexture("_BaseMap", floorTex);
            if (floorMat.HasProperty("_BaseColor")) floorMat.SetColor("_BaseColor", Color.white);
            floorMat.mainTextureScale = new Vector2(20f, 20f);
            if (floorMat.HasProperty("_BaseMap")) floorMat.SetTextureScale("_BaseMap", new Vector2(20f, 20f));
            floorGo.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            var lightGo = new GameObject("StudioKeyLight") { hideFlags = HideFlags.HideAndDontSave };
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.cullingMask = 1 << PreviewLayer;
            light.intensity = 1.25f;
            light.color = new Color(0.95f, 0.97f, 1f);

            var camGo = new GameObject("StudioCamera") { hideFlags = HideFlags.HideAndDontSave };
            camGo.transform.SetParent(root.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.cameraType = CameraType.Game;
            cam.cullingMask = 1 << PreviewLayer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = StudioBg;
            cam.fieldOfView = 36f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 90f;
            cam.allowMSAA = false;
            cam.allowHDR = false;

            var rt = new RenderTexture(FrameSize, FrameSize, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                hideFlags = HideFlags.HideAndDontSave,
                antiAliasing = 1,
            };
            rt.Create();
            cam.targetTexture = rt;

            var readback = new Texture2D(FrameSize, FrameSize, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };

            return new StudioRig
            {
                Root = root,
                Player = player,
                Camera = cam,
                Rt = rt,
                Readback = readback,
                FloorTex = floorTex,
                FloorMat = floorMat,
            };
        }

        static void CaptureEntry(StudioRig rig, CatalogEntry entry)
        {
            rig.Player.EditorClearEffects();

            // 1) CPU pre-pass: measure real lifespan, bounds, and loop status without GPU renders.
            Vector3 spawnPos = StudioOrigin + new Vector3(0f, entry.IsWc3 ? 0.02f : 0.05f, 0f);
            Quaternion spawnRot = Quaternion.LookRotation(Vector3.right, Vector3.up);

            var probe = SpawnConfigured(entry, spawnPos, spawnRot, out bool hasStandAndDeath, out float seqDuration, out bool seqLoops);
            if (probe == null)
            {
                entry.Empty = true;
                entry.ColorName = "none";
                entry.Tags = "missing";
                entry.SampleTimes = new[] { 0.1f, 0.35f, 0.8f };
                entry.Frames = new[] { SolidFrame(StudioBg), SolidFrame(StudioBg), SolidFrame(StudioBg) };
                return;
            }

            Vector3 bMin = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            Vector3 bMax = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            bool hasBounds = false;
            float lastAliveTime = 0f;
            float firstVisibleTime = -1f;
            bool finishedEarly = false;
            int totalSteps = Mathf.CeilToInt(MaxPrepassTime / SimDt);

            for (int step = 1; step <= totalSteps; step++)
            {
                float t = step * SimDt;
                rig.Player.EditorStep(SimDt);
                if (!probe.IsAlive)
                {
                    finishedEarly = true;
                    break;
                }
                lastAliveTime = t;
                if (firstVisibleTime < 0f && VfxPlayer.EditorActiveParticleCount(probe) > 0)
                    firstVisibleTime = t;
                if (rig.Player.EditorTryGetBounds(probe, out var mn, out var mx))
                {
                    if (IsValidBounds(mn, mx, spawnPos))
                    {
                        bMin = Vector3.Min(bMin, mn);
                        bMax = Vector3.Max(bMax, mx);
                        hasBounds = true;
                    }
                }
            }
            rig.Player.EditorClearEffects();

            entry.IsLoop = entry.IsWc3 ? seqLoops : !finishedEarly;
            entry.Duration = entry.IsWc3 && seqDuration > 0.02f ? seqDuration : lastAliveTime;

            float[] times = ChooseSampleTimes(entry, finishedEarly, lastAliveTime, firstVisibleTime, hasStandAndDeath);
            entry.SampleTimes = times;

            // Compute auto-framed camera for this effect.
            PositionCamera(rig.Camera, spawnPos, hasBounds, bMin, bMax, out float extentMeters);
            entry.SizeMeters = extentMeters;

            // Render clean background reference at this camera for HSV delta analysis.
            var bgPixels = RenderFrame(rig);

            // 2) Render 3 frames cleanly using the fixed camera.
            var fx = SpawnConfigured(entry, spawnPos, spawnRot, out _, out _, out _);
            entry.Frames = new Color32[FramesPerEffect][];
            float simTime = 0f;
            bool triggeredDeath = false;

            for (int f = 0; f < FramesPerEffect; f++)
            {
                float target = times[f];
                if (hasStandAndDeath && f == FramesPerEffect - 1 && !triggeredDeath && fx != null && fx.IsAlive)
                {
                    fx.Stop();
                    triggeredDeath = true;
                    float deathTarget = simTime + 0.18f;
                    while (simTime + 0.0001f < deathTarget && fx.IsAlive)
                    {
                        rig.Player.EditorStep(SimDt);
                        simTime += SimDt;
                    }
                    entry.SampleTimes[f] = simTime;
                }
                else
                {
                    while (simTime + 0.0001f < target)
                    {
                        if (fx == null || !fx.IsAlive) break;
                        rig.Player.EditorStep(SimDt);
                        simTime += SimDt;
                    }
                }
                entry.Frames[f] = RenderFrame(rig);
            }

            rig.Player.EditorClearEffects();

            entry.ColorName = ClassifyDominantColor(entry.Frames, bgPixels, out bool looksEmpty);
            entry.Empty = looksEmpty;
            entry.Tags = InferTags(entry);
        }

        static VfxPlayer.Effect SpawnConfigured(
            CatalogEntry entry,
            Vector3 spawnPos,
            Quaternion spawnRot,
            out bool hasStandAndDeath,
            out float seqDuration,
            out bool seqLoops)
        {
            hasStandAndDeath = false;
            seqDuration = 0f;
            seqLoops = false;

            var fx = VfxPlayer.Play(entry.Path, spawnPos, spawnRot);
            if (fx == null) return null;
            fx.MuteSounds = true;

            if (fx.Mdx != null)
            {
                var def = fx.Mdx.Definition;
                bool hasStand = false, hasDeath = false;
                for (int i = 0; i < def.Sequences.Count; i++)
                {
                    string n = def.Sequences[i].Name ?? "";
                    if (n.IndexOf("stand", StringComparison.OrdinalIgnoreCase) >= 0) hasStand = true;
                    if (n.IndexOf("death", StringComparison.OrdinalIgnoreCase) >= 0) hasDeath = true;
                }
                hasStandAndDeath = hasStand && hasDeath;
                if (def.Sequences.Count > 0)
                {
                    var active = def.Sequences[0];
                    for (int i = 0; i < def.Sequences.Count; i++)
                    {
                        if (string.Equals(def.Sequences[i].Name, fx.Mdx.ActiveSequenceName, StringComparison.OrdinalIgnoreCase))
                        {
                            active = def.Sequences[i];
                            break;
                        }
                    }
                    seqDuration = Mathf.Max(0f, (active.EndFrame - active.StartFrame) / 1000f);
                    seqLoops = !active.NonLooping;
                }
            }
            else if (fx.System != null)
            {
                // StudioOrigin is (0,0,0): CP1 at (3m, 0, 0) works both as a 3m beam endpoint and a 300u AoE radius.
                // CP2 is a scalar velocity/speed vector (450 u/s) so Dota projectile effects fly cleanly across frame.
                fx.SetControlPoint(1, spawnPos + Vector3.right * 3.0f, spawnRot);
                VfxPlayer.SetControlPointValue(fx, 2, new Vector3(450f, 0f, 0f));
                fx.SetControlPoint(3, spawnPos + Vector3.up * 0.8f, spawnRot);
                fx.SetControlPoint(4, spawnPos + Vector3.right * 1.5f + Vector3.up * 0.5f, spawnRot);
                VfxPlayer.SetControlPointValue(fx, 15, new Vector3(255f, 220f, 160f));
                VfxPlayer.SetControlPointValue(fx, 16, new Vector3(1f, 0f, 0f));
                VfxPlayer.SetControlPointValue(fx, 59, new Vector3(1f, 0f, 0f));
            }
            return fx;
        }

        static float[] ChooseSampleTimes(CatalogEntry entry, bool finishedEarly, float lastAlive, float firstVisible, bool hasStandAndDeath)
        {
            if (hasStandAndDeath) return new[] { 0.12f, 0.45f, 0.65f };
            float start = firstVisible > 0f ? Mathf.Clamp(firstVisible + 0.03f, 0.05f, 0.25f) : 0.08f;
            if (finishedEarly && lastAlive > 0.06f)
            {
                float end = Mathf.Max(start + 0.04f, lastAlive - 0.04f);
                float t1 = Mathf.Lerp(start, end, 0.12f);
                float t2 = Mathf.Lerp(start, end, 0.48f);
                float t3 = Mathf.Lerp(start, end, 0.85f);
                return new[] { t1, t2, t3 };
            }
            if (entry.IsWc3 && !entry.IsLoop && entry.Duration > 0.1f && entry.Duration < 1.5f)
            {
                float d = entry.Duration;
                return new[] { Mathf.Max(0.05f, d * 0.16f), d * 0.48f, d * 0.82f };
            }
            return new[] { Mathf.Max(0.08f, start), 0.38f, 0.85f };
        }

        static bool IsValidBounds(Vector3 mn, Vector3 mx, Vector3 origin)
        {
            if (float.IsNaN(mn.x) || float.IsInfinity(mn.x) || float.IsNaN(mx.x) || float.IsInfinity(mx.x)) return false;
            Vector3 size = mx - mn;
            if (size.magnitude < 0.01f || size.magnitude > 80f) return false;
            Vector3 center = (mn + mx) * 0.5f;
            return (center - origin).magnitude < 30f;
        }

        static void PositionCamera(Camera cam, Vector3 origin, bool hasBounds, Vector3 bMin, Vector3 bMax, out float extentMeters)
        {
            Vector3 target;
            float radius;
            if (hasBounds)
            {
                Vector3 size = bMax - bMin;
                extentMeters = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
                Vector3 center = (bMin + bMax) * 0.5f;
                // Keep camera anchored near origin so drifting debris doesn't pull framing away.
                target = Vector3.Lerp(origin + Vector3.up * 0.6f, center, 0.65f);
                target.y = Mathf.Clamp(target.y, origin.y + 0.15f, origin.y + 4.5f);
                radius = Mathf.Clamp(extentMeters * 0.55f, 1.15f, 11f);
            }
            else
            {
                extentMeters = 3.0f;
                target = origin + Vector3.up * 0.6f;
                radius = 2.0f;
            }

            float dist = Mathf.Clamp(radius / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.12f, 3.4f, 18f);
            Vector3 viewDir = new Vector3(0.0f, 0.72f, -0.78f).normalized;
            cam.transform.position = target + viewDir * dist;
            cam.transform.LookAt(target, Vector3.up);
        }

        static void SetLayerRecursive(Transform t, int layer)
        {
            if (t.gameObject.layer != layer) t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayerRecursive(t.GetChild(i), layer);
        }

        static Color32[] RenderFrame(StudioRig rig)
        {
            SetLayerRecursive(rig.Root.transform, PreviewLayer);
            var prev = RenderTexture.active;
            rig.Camera.Render();
            RenderTexture.active = rig.Rt;
            rig.Readback.ReadPixels(new Rect(0, 0, FrameSize, FrameSize), 0, 0, false);
            rig.Readback.Apply(false, false);
            RenderTexture.active = prev;
            return rig.Readback.GetPixels32();
        }

        static string ClassifyDominantColor(Color32[][] frames, Color32[] bg, out bool looksEmpty)
        {
            float[] hueBuckets = new float[8]; // red, orange, gold, green, cyan, blue, violet, magenta
            float whiteWeight = 0f, darkWeight = 0f, coloredWeight = 0f;
            int changedPixels = 0;

            for (int f = 0; f < frames.Length; f++)
            {
                var px = frames[f];
                for (int i = 0; i < px.Length; i += 2)
                {
                    Color32 c = px[i];
                    Color32 b = bg[i];
                    int dr = c.r - b.r, dg = c.g - b.g, db = c.b - b.b;
                    int diff = Mathf.Abs(dr) + Mathf.Abs(dg) + Mathf.Abs(db);
                    if (diff < 28) continue;
                    changedPixels++;

                    float r = c.r / 255f, g = c.g / 255f, bl = c.b / 255f;
                    Color.RGBToHSV(new Color(r, g, bl), out float h, out float s, out float v);
                    float lumDelta = (dr + dg + db) / 765f;
                    if (lumDelta < -0.04f && v < 0.16f)
                    {
                        darkWeight += -lumDelta * 1.4f;
                        continue;
                    }
                    float w = Mathf.Clamp01(diff / 255f) * (0.35f + v);
                    if (s < 0.20f)
                    {
                        if (v > 0.35f) whiteWeight += w;
                        else darkWeight += w * 0.5f;
                    }
                    else
                    {
                        coloredWeight += w * (0.4f + s);
                        int bucket = HueBucket(h * 360f);
                        hueBuckets[bucket] += w * s;
                    }
                }
            }

            looksEmpty = changedPixels < 18;
            if (looksEmpty) return "empty";
            if (darkWeight > coloredWeight * 1.4f && darkWeight > whiteWeight * 1.4f) return "dark";
            if (whiteWeight > coloredWeight * 1.8f) return "white";

            string[] names = { "red", "orange", "gold", "green", "cyan", "blue", "violet", "magenta" };
            int best = 0;
            for (int i = 1; i < hueBuckets.Length; i++)
                if (hueBuckets[i] > hueBuckets[best]) best = i;
            return hueBuckets[best] > 0.01f ? names[best] : "white";
        }

        static int HueBucket(float deg)
        {
            if (deg < 16f || deg >= 338f) return 0; // red
            if (deg < 40f) return 1;                // orange
            if (deg < 68f) return 2;                // gold
            if (deg < 162f) return 3;               // green
            if (deg < 204f) return 4;               // cyan
            if (deg < 252f) return 5;               // blue
            if (deg < 292f) return 6;               // violet
            return 7;                               // magenta
        }

        static string InferTags(CatalogEntry entry)
        {
            string p = entry.Path;
            var tags = new List<string>(6);
            void Add(string t) { if (!tags.Contains(t)) tags.Add(t); }

            if (ContainsAny(p, "slash", "cut", "cleave", "daoguang", "crescent", "blade", "sword")) Add("slash");
            if (ContainsAny(p, "hit", "impact", "spark", "blood", "wound", "bash")) Add("impact");
            if (ContainsAny(p, "burst", "boom", "blast", "explod", "explosion", "nova", "stomp", "shockwave", "dilie", "crack")) Add("burst");
            if (ContainsAny(p, "beam", "laser", "line", "ray", "chain", "tether", "wire", "link")) Add("beam");
            if (ContainsAny(p, "ring", "circle", "aoe", "area", "zone", "warning", "range", "ground", "floor", "seal")) Add("ring");
            if (ContainsAny(p, "aura", "buff", "shield", "charge", "gather", "glow", "power", "rage", "mode", "ambient")) Add("aura");
            if (ContainsAny(p, "trail", "dash", "blink", "wind", "airflow", "step", "speed", "afterimage", "ghost")) Add("trail");
            if (ContainsAny(p, "missile", "proj", "bullet", "arrow", "dagger", "knife", "orb", "ball", "shot")) Add("proj");
            if (ContainsAny(p, "lightn", "thunder", "electric", "zap", "bolt", "spark", "leidian", "zenitsu")) Add("lightning");
            if (ContainsAny(p, "fire", "flame", "burn", "ember", "smoke", "cigar", "ash", "inferno")) Add("fire");
            if (ContainsAny(p, "blood", "gore", "crimson")) Add("blood");
            if (ContainsAny(p, "smoke", "dust", "mist", "fog", "cloud")) Add("smoke");

            if (entry.IsWc3)
            {
                var def = VfxLibrary.Mdx(entry.Path);
                if (def != null)
                {
                    if (def.RibbonEmitterCount > 0) Add("ribbon");
                    if (def.GeosetCount > 0 && def.ParticleEmitter2Count == 0) Add("mesh");
                }
            }
            else
            {
                var def = VfxLibrary.Definition(entry.Path);
                if (def != null)
                {
                    if (def.HasProjectedRenderer) Add("decal");
                    if (def.HasModelRenderer) Add("model");
                    if (def.TreeWantsSceneColor) Add("refract");
                }
            }

            if (entry.Empty) Add("cp-dep");
            if (tags.Count == 0) Add("fx");
            return string.Join(", ", tags.Take(4));
        }

        static bool ContainsAny(string haystack, params string[] needles)
        {
            for (int i = 0; i < needles.Length; i++)
                if (haystack.IndexOf(needles[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
        }

        static string SizeBucket(float meters) =>
            meters < 1.3f ? "XS" : meters < 2.8f ? "S" : meters < 6.0f ? "M" : meters < 12.0f ? "L" : "XL";

        static void WriteMarkdownIndex(string indexPath, List<CatalogEntry> wc3, List<CatalogEntry> vpcf)
        {
            var sb = new StringBuilder(32768);
            sb.AppendLine("# VFX Catalog");
            sb.AppendLine();
            sb.AppendLine("Auto-generated by Unity menu `Fbt/VFX/Generate VFX Catalog` (`VfxCatalogGenerator`). Do not edit by hand.");
            sb.AppendLine($"Visual contact sheets live in `docs/vfx_catalog` ({EffectsPerSheet} effects per PNG, 3 frames per effect on a 1 m studio grid).");
            sb.AppendLine("Entries tagged `cp-dep` rendered blank with default control points (they typically need a bound hero model, bone attachment, or custom CP values).");
            sb.AppendLine();

            AppendSheetSummary(sb, "WC3 (.mdx) contact sheets", wc3);
            AppendSheetSummary(sb, "Dota (.vpcf) root contact sheets", vpcf);

            AppendTable(sb, $"WC3 Effects ({wc3.Count})", wc3);
            AppendTable(sb, $"Dota Root Effects ({vpcf.Count})", vpcf);

            File.WriteAllText(indexPath, sb.ToString(), new UTF8Encoding(false));
        }

        static void AppendSheetSummary(StringBuilder sb, string title, List<CatalogEntry> entries)
        {
            sb.AppendLine($"## {title}");
            sb.AppendLine();
            foreach (var grp in entries.GroupBy(e => e.SheetFile))
            {
                string groups = string.Join(", ", grp.Select(x => x.Group).Distinct().Take(4));
                sb.AppendLine($"- [{grp.Key}](vfx_catalog/{grp.Key}) — {grp.Count()} effects ({groups})");
            }
            sb.AppendLine();
        }

        static void AppendTable(StringBuilder sb, string title, List<CatalogEntry> entries)
        {
            sb.AppendLine($"## {title}");
            sb.AppendLine();
            sb.AppendLine("| Sheet | Path | Mode | Color | Size | Tags | Used by |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            foreach (var e in entries)
            {
                string mode = e.IsLoop
                    ? $"loop {e.Duration.ToString("0.0", CultureInfo.InvariantCulture)}s"
                    : $"{e.Duration.ToString("0.00", CultureInfo.InvariantCulture)}s";
                string size = $"{SizeBucket(e.SizeMeters)} ({e.SizeMeters.ToString("0.0", CultureInfo.InvariantCulture)}m)";
                string cell = $"[{Path.GetFileNameWithoutExtension(e.SheetFile)} #{e.CellIndex:00}](vfx_catalog/{e.SheetFile})";
                sb.AppendLine($"| {cell} | `{e.Path}` | {mode} | {e.ColorName} | {size} | {e.Tags} | {e.UsedBy} |");
            }
            sb.AppendLine();
        }
    }
}
