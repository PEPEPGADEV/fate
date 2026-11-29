using Fbt.View;
using UnityEditor;
using UnityEngine;
using ParticleSystem = Fbt.Vfx.ParticleSystem;

namespace Fbt.Tools
{
    /// <summary>
    /// Particle-editor conveniences for <see cref="VfxPreview"/>: playback (pause, frame step, speed,
    /// restart, end cap), the effect's child tree with on/off toggles and live counts, and Scene
    /// view handles for position control points.
    /// </summary>
    [CustomEditor(typeof(VfxPreview))]
    sealed class VfxPreviewEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var preview = (VfxPreview)target;
            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Enter Play Mode for playback controls and the effect tree. Position control points have handles in the Scene view.", MessageType.Info);
                return;
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Playback", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(VfxPlayer.Paused ? "Play" : "Pause")) VfxPlayer.Paused = !VfxPlayer.Paused;
                using (new EditorGUI.DisabledScope(!VfxPlayer.Paused))
                    if (GUILayout.Button("Step")) VfxPlayer.StepFrame();
                if (GUILayout.Button("Restart")) preview.Restart();
                if (GUILayout.Button("End Cap")) preview.EndCap();
            }
            VfxPlayer.TimeScale = EditorGUILayout.Slider("Speed", VfxPlayer.TimeScale, 0.05f, 2f);

            var effect = preview.Playing;
            EditorGUILayout.Space();
            if (effect == null)
            {
                EditorGUILayout.LabelField("Not playing (finished, or loop is off: press Restart).");
            }
            else if (effect.Mdx != null)
            {
                var mdx = effect.Mdx;
                EditorGUILayout.LabelField("Effect", $"age {mdx.Age:0.00} s{(mdx.InEndCap ? ", end cap" : "")}", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Sequence", mdx.ActiveSequenceName ?? "-");
                EditorGUILayout.LabelField("Live Particles", mdx.LiveParticleCount.ToString());
                if (mdx.Definition.UnsupportedChunks.Count > 0)
                    EditorGUILayout.LabelField("skips: " + string.Join(", ", mdx.Definition.UnsupportedChunks), EditorStyles.miniLabel);
            }
            else
            {
                var root = effect.System;
                EditorGUILayout.LabelField("Effect", $"age {root.Age:0.00} s{(root.InEndCap ? ", end cap" : "")}", EditorStyles.boldLabel);
                DrawSystem(preview, root, "", 0);
            }
        }

        public override bool RequiresConstantRepaint() => Application.isPlaying; // counts change every frame

        static void DrawSystem(VfxPreview preview, ParticleSystem s, string path, int depth)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(depth * 14f);
                string name = System.IO.Path.GetFileNameWithoutExtension(s.Definition.Path);
                string label = $"{name}  ({s.Particles.Count}){(s.IsEndCapChild ? "  [end cap]" : "")}";
                if (depth == 0) EditorGUILayout.LabelField(label);
                else
                {
                    bool on = EditorGUILayout.ToggleLeft(label, !s.Disabled);
                    if (on == s.Disabled) preview.SetChildDisabled(path, s, !on);
                }
            }
            if (s.Definition.Unsupported.Count > 0)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(depth * 14f + 18f);
                    EditorGUILayout.LabelField("skips: " + string.Join(", ", s.Definition.Unsupported), EditorStyles.miniLabel);
                }
            }
            string prefix = path.Length == 0 && depth == 0 ? "" : path + "/";
            for (int i = 0; i < s.Children.Count; i++) DrawSystem(preview, s.Children[i], prefix + i, depth + 1);
        }

        void OnSceneGUI()
        {
            var preview = (VfxPreview)target;
            Handles.Label(preview.transform.position, "  CP0");
            var cps = serializedObject.FindProperty("controlPoints");
            serializedObject.Update();
            for (int i = 0; i < cps.arraySize; i++)
            {
                var cp = cps.GetArrayElementAtIndex(i);
                if (cp.FindPropertyRelative("mode").enumValueIndex != (int)VfxPreview.ControlPointMode.Position) continue;
                var value = cp.FindPropertyRelative("value");
                var rotation = cp.FindPropertyRelative("rotation");
                var q = Quaternion.Euler(rotation.vector3Value);
                Handles.Label(value.vector3Value, "  CP" + cp.FindPropertyRelative("index").intValue);
                if (UnityEditor.Tools.current == Tool.Rotate)
                {
                    var r = Handles.RotationHandle(q, value.vector3Value);
                    if (r != q) rotation.vector3Value = r.eulerAngles;
                }
                else
                {
                    var p = Handles.PositionHandle(value.vector3Value, UnityEditor.Tools.pivotRotation == PivotRotation.Local ? q : Quaternion.identity);
                    if (p != value.vector3Value) value.vector3Value = p;
                }
            }
            serializedObject.ApplyModifiedProperties();
        }
    }
}
