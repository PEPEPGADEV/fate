using Fbt.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fbt.View
{
    /// <summary>Warp once per application and vary which of the four identical pointers is live.</summary>
    internal sealed class CursorIllusions
    {
        internal const int Count = 4;
        internal readonly CursorState[] States = new CursorState[Count];
        internal int LiveIndex { get; private set; } = -1;
        internal bool Active => LiveIndex >= 0;
        int? warpedSeed;

        // The texture and hotspot count from the top left. InputSystem counts from the bottom left.
        internal static Vector2 Corner(int i) => new Vector2(i & 1, i >> 1) * GameCursor.CopySpacing;

        internal Vector2 ScreenPoint(Vector2 mousePos, int i)
        {
            var delta = Corner(i) - Corner(LiveIndex);
            return mousePos + new Vector2(delta.x, -delta.y);
        }

        internal void Clear()
        {
            warpedSeed = null;
            Hide();
        }

        void Hide()
        {
            if (!Active) return;
            LiveIndex = -1;
            GameCursor.Apply(CursorState.Default);
        }

        internal void Update(Unit viewer, bool blocked)
        {
            var effect = Perception.Find(viewer, PerceptionEffect.Cursors);
            if (effect == null)
            {
                if (warpedSeed.HasValue) Clear();
                return;
            }

            var mouse = Mouse.current;
            if (blocked || !Application.isFocused || mouse == null || !Cursor.visible
                || Cursor.lockState == CursorLockMode.Locked)
            {
                Hide();
                return;
            }

            if (warpedSeed != effect.Seed)
            {
                warpedSeed = effect.Seed;
                var rng = new System.Random(effect.Seed);
                var pos = new Vector2(Screen.width * (0.12f + 0.76f * (float)rng.NextDouble()),
                    Screen.height * (0.12f + 0.76f * (float)rng.NextDouble()));
                mouse.WarpCursorPosition(pos);
            }

            // Keep one fixed 2x2 quadrant per seed; never flip at screen edges so copies naturally clip.
            LiveIndex = (int)((uint)effect.Seed & 3u);
        }
    }
}
