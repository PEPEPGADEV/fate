using System;
using System.Reflection;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Fbt.Tools
{
    /// <summary>
    /// Automatically starts AnimationClip playback in the Inspector / Preview window
    /// whenever a new AnimationClip (or FBX Animation-tab clip) is opened, while still
    /// respecting manual Pause on the currently viewed clip.
    /// </summary>
    [InitializeOnLoad]
    internal static class AnimationPreviewAutoPlay
    {
        private const string PrefKey = "Fbt.AnimationPreviewAutoPlay";
        private const string MenuPath = "Fbt/Editor/Auto-Play Animation Preview";
        private const double PollIntervalSeconds = 0.05;

        private const BindingFlags InstanceFlags =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly Type s_AnimClipEditorType;
        private static readonly Type s_ModelImporterEditorType;
        private static readonly Type s_PreviewWindowType;
        private static readonly PropertyInfo s_ActiveTabProp;
        private static readonly FieldInfo s_TabClipEditorField;
        private static readonly FieldInfo s_TabClipListField;
        private static readonly FieldInfo s_AvatarPreviewField;
        private static readonly FieldInfo s_TimeControlField;
        private static readonly PropertyInfo s_PlayingProp;

        private static bool s_Enabled;
        private static double s_NextCheckTime;
        private static int s_LastEditorId;
        private static int s_LastTargetId;
        private static int s_LastClipIndex = -1;

        static AnimationPreviewAutoPlay()
        {
            s_Enabled = EditorPrefs.GetBool(PrefKey, true);

            var editorAsm = typeof(Editor).Assembly;
            s_AnimClipEditorType = editorAsm.GetType("UnityEditor.AnimationClipEditor");
            s_ModelImporterEditorType = editorAsm.GetType("UnityEditor.ModelImporterEditor");
            s_PreviewWindowType = editorAsm.GetType("UnityEditor.PreviewWindow");

            if (s_ModelImporterEditorType != null)
                s_ActiveTabProp = s_ModelImporterEditorType.GetProperty("activeTab", InstanceFlags);

            var clipTabType = editorAsm.GetType("UnityEditor.ModelImporterClipEditor");
            if (clipTabType != null)
            {
                s_TabClipEditorField = clipTabType.GetField("m_AnimationClipEditor", InstanceFlags);
                s_TabClipListField = clipTabType.GetField("m_ClipList", InstanceFlags);
            }

            if (s_AnimClipEditorType != null)
                s_AvatarPreviewField = s_AnimClipEditorType.GetField("m_AvatarPreview", InstanceFlags);

            if (s_AvatarPreviewField != null)
                s_TimeControlField = s_AvatarPreviewField.FieldType.GetField("timeControl", InstanceFlags);

            if (s_TimeControlField != null)
                s_PlayingProp = s_TimeControlField.FieldType.GetProperty("playing", InstanceFlags);

            Selection.selectionChanged += OnSelectionChanged;
            EditorApplication.update += OnUpdate;
        }

        [MenuItem(MenuPath)]
        private static void ToggleEnabled()
        {
            s_Enabled = !s_Enabled;
            EditorPrefs.SetBool(PrefKey, s_Enabled);
            ResetTracking();
        }

        [MenuItem(MenuPath, true)]
        private static bool ToggleEnabledValidate()
        {
            Menu.SetChecked(MenuPath, s_Enabled);
            return true;
        }

        private static void OnSelectionChanged()
        {
            ResetTracking();
            s_NextCheckTime = 0;
        }

        private static void ResetTracking()
        {
            s_LastEditorId = 0;
            s_LastTargetId = 0;
            s_LastClipIndex = -1;
        }

        private static void OnUpdate()
        {
            if (!s_Enabled || s_PlayingProp == null || EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            double now = EditorApplication.timeSinceStartup;
            if (now < s_NextCheckTime)
                return;
            s_NextCheckTime = now + PollIntervalSeconds;

            var editors = ActiveEditorTracker.sharedTracker.activeEditors;
            if (editors == null || editors.Length == 0)
            {
                ResetTracking();
                return;
            }

            Editor animClipEditor = null;
            int clipIndex = -1;

            for (int i = 0; i < editors.Length; i++)
            {
                var ed = editors[i];
                if (ed == null) continue;

                var type = ed.GetType();
                if (type == s_AnimClipEditorType)
                {
                    animClipEditor = ed;
                    break;
                }

                if (type == s_ModelImporterEditorType && s_ActiveTabProp != null && s_TabClipEditorField != null)
                {
                    var tab = s_ActiveTabProp.GetValue(ed);
                    if (tab != null && tab.GetType() == s_TabClipEditorField.DeclaringType)
                    {
                        animClipEditor = s_TabClipEditorField.GetValue(tab) as Editor;
                        if (s_TabClipListField != null && s_TabClipListField.GetValue(tab) is ReorderableList list)
                            clipIndex = list.index;
                        break;
                    }
                }
            }

            if (animClipEditor == null)
            {
                ResetTracking();
                return;
            }

            int editorId = animClipEditor.GetInstanceID();
            int targetId = animClipEditor.target != null ? animClipEditor.target.GetInstanceID() : 0;

            if (editorId == s_LastEditorId && targetId == s_LastTargetId && clipIndex == s_LastClipIndex)
                return;

            var avatarPreview = s_AvatarPreviewField.GetValue(animClipEditor);
            if (avatarPreview == null)
                return;

            var timeControl = s_TimeControlField.GetValue(avatarPreview);
            if (timeControl == null)
                return;

            s_LastEditorId = editorId;
            s_LastTargetId = targetId;
            s_LastClipIndex = clipIndex;

            if (!(bool)s_PlayingProp.GetValue(timeControl))
            {
                s_PlayingProp.SetValue(timeControl, true);
                animClipEditor.Repaint();
                RepaintPreviewWindows();
            }
        }

        private static void RepaintPreviewWindows()
        {
            if (s_PreviewWindowType == null) return;
            var windows = Resources.FindObjectsOfTypeAll(s_PreviewWindowType);
            for (int i = 0; i < windows.Length; i++)
            {
                if (windows[i] is EditorWindow w)
                    w.Repaint();
            }
        }
    }
}
