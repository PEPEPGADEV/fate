using Fbt.View;
using UnityEditor;
using UnityEngine;

namespace Fbt.Tools
{
    [CustomEditor(typeof(MapWorld))]
    sealed class MapWorldEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var map = (MapWorld)target;
            EditorGUILayout.Space(8);
            if (GUILayout.Button("Open Capture Zone Editor...", GUILayout.Height(26)))
            {
                CaptureZoneEditorWindow.Open(map.Metadata, map.NavAsset);
            }
            EditorGUILayout.Space(4);
            if (GUILayout.Button("Bake Nav & Heights from Scene", GUILayout.Height(28)))
            {
                FuyukiNavBaker.Bake(map);
            }
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Show Arena")) map.ShowZone(MapWorld.ArenaZone);
            if (GUILayout.Button("Show AOTK")) map.ShowZone("aotk");
            if (GUILayout.Button("Show UBW")) map.ShowZone("ubw");
            if (GUILayout.Button("Show Snow")) map.ShowZone(MapWorld.SnowZone);
            if (GUILayout.Button("Show Duel")) map.ShowZone(MapWorld.DuelZone);
            if (GUILayout.Button("Show Mansion")) map.ShowZone(MapWorld.MansionZone);
            EditorGUILayout.EndHorizontal();
        }
    }

    [CustomEditor(typeof(MapMetadata))]
    sealed class MapMetadataEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            var meta = (MapMetadata)target;
            if (GUILayout.Button("Open Capture Zone Editor...", GUILayout.Height(30)))
            {
                CaptureZoneEditorWindow.Open(meta);
            }
            EditorGUILayout.Space(6);
            DrawDefaultInspector();
        }
    }

    [CustomEditor(typeof(MapSky))]
    sealed class MapSkyEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var sky = (MapSky)target;
            if (sky.Presets == null || sky.Presets.Length == 0) return;
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Preview Time of Day", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            foreach (var p in sky.Presets)
            {
                if (p != null && GUILayout.Button(p.PresetName))
                {
                    sky.ApplyImmediate(p);
                    SceneView.RepaintAll();
                }
            }
            EditorGUILayout.EndHorizontal();
        }
    }
}
