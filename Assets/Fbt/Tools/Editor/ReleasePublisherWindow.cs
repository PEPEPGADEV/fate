using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Fbt.Tools
{
    public sealed class ReleasePublisherWindow : EditorWindow
    {
        const string BuildDirRel = "Build/Windows";
        const string ExeName = "fbt_unity.exe";
        const string ScriptRel = "Tools/Launcher/publish-release.ps1";
        static readonly Regex SafeVersionRegex = new Regex(@"^[0-9A-Za-z._-]+$");

        string version = "";
        string notes = "";
        bool buildBeforePublish = true;
        bool skipLauncherBuild;

        [MenuItem("Fbt/Release/Build & Publish Windows...")]
        static void Open()
        {
            var win = GetWindow<ReleasePublisherWindow>(true, "Publish Windows Release", true);
            win.minSize = new Vector2(420, 195);
            win.maxSize = new Vector2(420, 195);
            win.version = string.IsNullOrWhiteSpace(PlayerSettings.bundleVersion) ? "0.1.0" : PlayerSettings.bundleVersion.Trim();
            win.ShowUtility();
        }

        void OnGUI()
        {
            EditorGUILayout.Space(8);

            EditorGUILayout.BeginHorizontal();
            version = EditorGUILayout.TextField("Version", version);
            if (GUILayout.Button("+0.0.1", GUILayout.Width(60)))
                version = BumpPatch(version);
            EditorGUILayout.EndHorizontal();

            notes = EditorGUILayout.TextField("Release Notes", notes);
            EditorGUILayout.Space(6);

            buildBeforePublish = EditorGUILayout.ToggleLeft("Build Windows x64 first (Build/Windows)", buildBeforePublish);
            skipLauncherBuild = EditorGUILayout.ToggleLeft("Skip launcher rebuild (reuse previous FbtLauncher.exe)", skipLauncherBuild);

            EditorGUILayout.Space(12);
            EditorGUILayout.HelpBox(
                "Публикует только изменившиеся файлы в GitHub Releases через Tools/Launcher/publish-release.ps1.",
                MessageType.Info);

            EditorGUILayout.Space(8);
            string label = buildBeforePublish ? "Build & Publish" : "Publish Existing Build";
            if (GUILayout.Button(label, GUILayout.Height(30)))
                RunPublish();
        }

        void RunPublish()
        {
            var cleanVer = (version ?? "").Trim().TrimStart('v', 'V');
            if (string.IsNullOrEmpty(cleanVer) || !SafeVersionRegex.IsMatch(cleanVer))
            {
                EditorUtility.DisplayDialog("Publish Release", "Некорректная версия. Пример: 0.1.0", "OK");
                return;
            }

            var repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var scriptPath = Path.Combine(repoRoot, ScriptRel);
            if (!File.Exists(scriptPath))
            {
                EditorUtility.DisplayDialog("Publish Release", $"Скрипт не найден:\n{scriptPath}", "OK");
                return;
            }

            if (buildBeforePublish)
            {
                var scenes = EditorBuildSettings.scenes
                    .Where(s => s.enabled && !string.IsNullOrEmpty(s.path))
                    .Select(s => s.path)
                    .ToArray();
                if (scenes.Length == 0)
                {
                    EditorUtility.DisplayDialog("Publish Release", "Нет включённых сцен в Build Settings.", "OK");
                    return;
                }

                PlayerSettings.bundleVersion = cleanVer;
                var exePath = Path.Combine(repoRoot, BuildDirRel, ExeName);
                var outDir = Path.GetDirectoryName(exePath);
                if (!string.IsNullOrEmpty(outDir))
                    Directory.CreateDirectory(outDir);

                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = exePath,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                });

                if (report.summary.result != BuildResult.Succeeded)
                {
                    EditorUtility.DisplayDialog("Publish Release", $"Сборка не удалась: {report.summary.result}", "OK");
                    return;
                }
            }

            var args = $"-NoExit -ExecutionPolicy Bypass -File \"{scriptPath}\" -Version \"{cleanVer}\"";
            if (!string.IsNullOrWhiteSpace(notes))
            {
                var safeNotes = notes.Trim().Replace("\"", "'");
                args += $" -Notes \"{safeNotes}\"";
            }
            if (skipLauncherBuild)
                args += " -SkipLauncherBuild";

            Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = args,
                WorkingDirectory = repoRoot,
                UseShellExecute = true
            });
            Close();
        }

        static string BumpPatch(string current)
        {
            var raw = (current ?? "").Trim().TrimStart('v', 'V');
            var parts = raw.Split('.');
            if (parts.Length >= 3 && int.TryParse(parts[2], out int patch))
            {
                parts[2] = (patch + 1).ToString();
                return string.Join(".", parts);
            }
            return string.IsNullOrEmpty(raw) ? "0.1.0" : raw + ".1";
        }
    }
}
