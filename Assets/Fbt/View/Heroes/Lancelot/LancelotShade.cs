using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>The shadow of the move stolen from Ikki: a dark copy of Lancelot himself with the stolen blade, which runs ahead and waits for him.</summary>
    sealed class LancelotShade
    {
        const string RunClip = "spell_one", WaitClip = "atk_q02";
        const float RunRate = 1.4f, WaitPose = 0.25f, HazeGap = 0.02f;

        readonly LancelotDouble shape = new LancelotDouble();
        readonly LancelotHands hands = new LancelotHands();
        readonly LancelotHeld blade = new LancelotHeld();
        Vector3 position;
        float age, hazeWait;
        bool isOut;

        public bool IsOut => isOut;

        public void Prepare(UnitViews owner, UnitViews.Entry e, Unit unit, GameObject stolen)
        {
            shape.Prepare(owner.GetUnitModelPrefab(unit.Id), owner.transform, e.Transform.gameObject.layer, ownShape: true);
            blade.SyncTrophy(stolen);
        }

        public void Hide()
        {
            isOut = false;
            shape.TakeOff();
        }

        public void Clear()
        {
            isOut = false;
            shape.Clear();
            hands.Clear();
            blade.Clear();
        }

        /// <param name="speed">Metres a second from <paramref name="start"/> to <paramref name="goal"/>.</param>
        public void Step(bool waits, Vector3 start, Vector3 goal, Quaternion rotation, float speed, float dt, bool visible, LancelotFx fx)
        {
            if (!waits)
            {
                if (isOut) Hide();
                return;
            }
            if (!isOut)
            {
                isOut = true;
                position = start;
                age = hazeWait = 0f;
            }
            age += dt;
            // The simulation moves it once a tick; between ticks it glides.
            position = Vector3.MoveTowards(position, goal, Mathf.Max(speed * 1.1f, Vector3.Distance(position, goal) * 4f) * dt);
            bool runs = (goal - position).sqrMagnitude > 0.01f || (age < 0.1f && start != goal);
            shape.Stand(runs ? RunClip : WaitClip, runs ? Mathf.Repeat(age * RunRate, 0.45f) : WaitPose, position, rotation, visible);
            if (shape.Body == null) return;
            hands.Bind(shape.Body);
            hands.Show(false, !blade.IsKnown);
            if (visible && blade.TryPose(hands.Pole, planted: false, out var center, out var turn)) blade.Draw(center, turn);
            if (!visible) return;
            for (hazeWait -= dt; hazeWait <= 0f; hazeWait += HazeGap)
            {
                fx.Haze(shape.RandomPoint(), Random.Range(0.16f, 0.3f));
                if (Random.value < 0.35f) fx.Veins(shape.RandomPoint(), 1);
            }
        }
    }
}