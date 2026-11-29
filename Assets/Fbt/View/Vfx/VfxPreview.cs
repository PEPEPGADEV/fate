using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using ParticleSystem = Fbt.Vfx.ParticleSystem;

namespace Fbt.View
{
    /// <summary>
    /// Plays one imported effect at this object (CP0 follows this object live), again every
    /// <see cref="interval"/> seconds of effect time when looping. Other control points are either
    /// positions (dragged with handles in the Scene view) or raw numbers as the addon's Lua sets
    /// them. For looking at effects in the VfxPreview scene; the inspector adds playback controls.
    /// </summary>
    public sealed class VfxPreview : MonoBehaviour
    {
        public enum ControlPointMode { Value, Position }

        [Serializable]
        public struct ControlPointValue
        {
            public int index;
            [Tooltip("Value: raw Source numbers, as Lua SetParticleControl(i, Vector(x, y, z)). Position: a point in the scene, moved with its handle.")]
            public ControlPointMode mode;
            [Tooltip("Value mode: raw numbers. Position mode: world position (Unity units).")]
            public Vector3 value;
            [Tooltip("Position mode: rotation (Euler degrees).")]
            public Vector3 rotation;
        }

        [SerializeField] string effect = "particles/main/heroes/ikki/ikki_q/ikki_slash.vpcf";
        [Tooltip("Model bound to CP0, as Dota binds the caster's model (afterimages and clones draw it).")]
        [SerializeField] GameObject cp0Model;
        [Tooltip("Optional scene instance of cp0Model (the caster): its scale and playing clip feed RadiusFromCPObject and InitialSequenceFromModel.")]
        [SerializeField] GameObject cp0Instance;
        [SerializeField] bool loop = true;
        [SerializeField] float interval = 2f;
        // ikki_q.lua: CP2 = (facing angle in degrees, 0, start delay); this object faces Source +Y = 90°.
        [SerializeField] ControlPointValue[] controlPoints = { new ControlPointValue { index = 2, value = new Vector3(90f, 0f, 0f) } };
        // Children switched off in the inspector, as tree paths ("0", "1/2"); cleared when the effect changes.
        [SerializeField, HideInInspector] List<string> disabledChildren = new List<string>();

        VfxPlayer.Effect playing;
        string playingPath;
        float elapsed;

        public VfxPlayer.Effect Playing => playing != null && playing.IsAlive ? playing : null;
        public ControlPointValue[] ControlPoints => controlPoints;

        // Dragged in the Game view: -1 none, 0 this object (CP0), k > 0 controlPoints[k - 1].
        int dragging = -1;
        Vector3 dragGrab;

        /// <summary>
        /// Control points as handles in the Game view: left-drag moves one over the ground plane at
        /// its height, with Shift held it moves up and down instead. CP0 is this object.
        /// </summary>
        void DragControlPoints()
        {
            var cam = Camera.main;
            var mouse = Mouse.current;
            if (cam == null || mouse == null) return;
            Vector2 m = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame)
            {
                dragging = -1;
                float best = 14f; // pick radius, pixels
                for (int k = 0; k <= controlPoints.Length; k++)
                {
                    if (!Draggable(k, out var at)) continue;
                    var s = cam.WorldToScreenPoint(at);
                    float d = Vector2.Distance(m, s);
                    if (s.z > 0f && d < best) { best = d; dragging = k; }
                }
            }
            if (!mouse.leftButton.isPressed || dragging < 0) { dragging = -1; return; }

            bool vertical = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
            var p = PointOf(dragging);
            if (!Hit(cam, m, p, vertical, out var hit)) return;
            // Re-grab on press and when Shift switches the plane, so the point does not jump.
            if (mouse.leftButton.wasPressedThisFrame || vertical != dragVertical) { dragGrab = p - hit; dragVertical = vertical; }
            var target = hit + dragGrab;
            // Shift moves height only; otherwise height stays.
            if (vertical) { target.x = p.x; target.z = p.z; } else target.y = p.y;
            SetPoint(dragging, target);
        }

        bool dragVertical;

        static bool Hit(Camera cam, Vector2 m, Vector3 p, bool vertical, out Vector3 hit)
        {
            var ray = cam.ScreenPointToRay(m);
            var flat = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            var plane = vertical && flat.sqrMagnitude > 1e-6f ? new Plane(flat.normalized, p) : new Plane(Vector3.up, p);
            hit = default;
            if (!plane.Raycast(ray, out float t)) return false;
            hit = ray.GetPoint(t);
            return true;
        }

        bool Draggable(int k, out Vector3 p)
        {
            p = PointOf(k);
            return k == 0 || controlPoints[k - 1].mode == ControlPointMode.Position;
        }

        Vector3 PointOf(int k) => k == 0 ? transform.position : controlPoints[k - 1].value;

        void SetPoint(int k, Vector3 p)
        {
            if (k == 0) transform.position = p;
            else controlPoints[k - 1].value = p;
        }

        void OnGUI()
        {
            var cam = Camera.main;
            if (cam == null) return;
            for (int k = 0; k <= controlPoints.Length; k++)
            {
                if (!Draggable(k, out var p)) continue;
                var s = cam.WorldToScreenPoint(p);
                if (s.z <= 0f) continue;
                float y = Screen.height - s.y;
                GUI.color = k == dragging ? Color.yellow : Color.white;
                GUI.Box(new Rect(s.x - 6f, y - 6f, 12f, 12f), GUIContent.none);
                GUI.Label(new Rect(s.x + 8f, y - 10f, 60f, 20f), "CP" + (k == 0 ? 0 : controlPoints[k - 1].index));
            }
            GUI.color = Color.white;
        }

        void Update()
        {
            DragControlPoints();
            if (!VfxPlayer.Paused) elapsed += Time.deltaTime * VfxPlayer.TimeScale;
            if (effect != playingPath)
            {
                if (playingPath != null) disabledChildren.Clear();
                Restart();
            }
            else if (loop && elapsed >= interval) Restart();
            if (Playing != null) PushControlPoints();
        }

        public void Restart()
        {
            playing?.Stop();
            elapsed = 0f;
            playingPath = effect;
            playing = VfxPlayer.Play(effect, transform.position, transform.rotation);
            if (playing == null) return;
            if (cp0Model != null) playing.SetControlPointModel(0, cp0Model, cp0Instance);
            if (playing.System != null) ApplyDisabled(playing.System, "");
            PushControlPoints();
        }

        public void EndCap() => Playing?.Stop();

        public bool IsChildDisabled(string path) => disabledChildren.Contains(path);

        public void SetChildDisabled(string path, ParticleSystem system, bool disabled)
        {
            disabledChildren.Remove(path);
            if (disabled) disabledChildren.Add(path);
            system.Disabled = disabled;
        }

        void ApplyDisabled(ParticleSystem s, string prefix)
        {
            for (int i = 0; i < s.Children.Count; i++)
            {
                string path = prefix + i;
                s.Children[i].Disabled = disabledChildren.Contains(path);
                ApplyDisabled(s.Children[i], path + "/");
            }
        }

        void PushControlPoints()
        {
            playing.SetControlPoint(0, transform.position, transform.rotation);
            foreach (var cp in controlPoints)
            {
                if (cp.mode == ControlPointMode.Position) playing.SetControlPoint(cp.index, cp.value, Quaternion.Euler(cp.rotation));
                else VfxPlayer.SetControlPointValue(playing, cp.index, cp.value);
            }
        }
    }
}
