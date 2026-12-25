using Fbt.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fbt.View
{
    /// <summary>
    /// Stateless input-sampling helpers for QTE trials, Standoff duels, Local Illusion
    /// field QTE / magnetic cursor pull, and First-Person aim detection.
    /// </summary>
    internal static class PlayerInputTrials
    {
        public static bool TryFindActiveQteTrial(Unit unit, out IQteTrialAbility qte)
        {
            if (unit != null)
            {
                for (int i = 0; i < unit.Abilities.Count; i++)
                {
                    if (unit.Abilities[i] is IQteTrialAbility cand && cand.IsQteTrialActive(unit))
                    {
                        qte = cand;
                        return true;
                    }
                }
            }
            qte = null;
            return false;
        }

        public static QteKey ReadPressedStandoffKey(GameSettings settings, Keyboard keyboard, Mouse mouse, bool isCaster, bool isFlashPhase)
        {
            bool lmb = mouse != null && mouse.leftButton.wasPressedThisFrame;
            bool rmb = mouse != null && mouse.rightButton.wasPressedThisFrame;
            bool space = keyboard != null && keyboard.spaceKey.wasPressedThisFrame;

            if (isCaster)
            {
                // Caster bluff: RMB, W (slot 1), or E (slot 2)
                if (rmb
                    || (settings != null && (settings.GetSlotBind(1).WasPressedThisFrame(keyboard, mouse) || settings.GetSlotBind(2).WasPressedThisFrame(keyboard, mouse)))
                    || (keyboard != null && (keyboard.wKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame)))
                    return QteKey.W;

                // Caster draw/strike: LMB, Space, G (slot 6), Q (slot 0), D/F/R/T
                if (lmb || space) return QteKey.Space;
                if (settings != null)
                {
                    for (int s = 0; s < 7; s++)
                    {
                        if (s == 1 || s == 2) continue;
                        if (settings.GetSlotBind(s).WasPressedThisFrame(keyboard, mouse))
                            return QteKey.Space;
                    }
                }
                else if (keyboard != null && (keyboard.gKey.wasPressedThisFrame || keyboard.qKey.wasPressedThisFrame
                    || keyboard.rKey.wasPressedThisFrame || keyboard.fKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame))
                {
                    return QteKey.Space;
                }
                return QteKey.None;
            }

            // Victim: Space is ALWAYS the valid deflect key (during Waiting -> false start, during Flash -> deflect).
            if (space) return QteKey.Space;

            // During Waiting: ignore stray LMB/RMB and combat skill keys so mid-fight clicks never cause random false starts.
            if (!isFlashPhase) return QteKey.None;

            // During Flash: smashing a WRONG combat button (LMB or Q/W/E/R/D/F/G instead of Space) sends QteKey.Q -> wrong-key punish!
            if (lmb) return QteKey.Q;
            if (settings != null)
            {
                for (int s = 0; s < 7; s++)
                {
                    if (settings.GetSlotBind(s).WasPressedThisFrame(keyboard, mouse))
                        return QteKey.Q;
                }
            }
            else if (keyboard != null && (keyboard.qKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame
                || keyboard.eKey.wasPressedThisFrame || keyboard.rKey.wasPressedThisFrame
                || keyboard.dKey.wasPressedThisFrame || keyboard.fKey.wasPressedThisFrame || keyboard.gKey.wasPressedThisFrame))
            {
                return QteKey.Q;
            }
            return QteKey.None;
        }

        public static QteKey ReadPressedQteKey(GameSettings settings, Keyboard keyboard, Mouse mouse, QteKey expectedKey = QteKey.None)
        {
            if (expectedKey == QteKey.Space)
                return keyboard != null && keyboard.spaceKey.wasPressedThisFrame ? QteKey.Space : QteKey.None;

            // Favor the expected key first so same-frame key chords never unfairly register as WrongKey.
            if (expectedKey != QteKey.None && IsQteTimingKeyPressed(settings, keyboard, mouse, expectedKey))
                return expectedKey;

            if (IsQteTimingKeyPressed(settings, keyboard, mouse, QteKey.Q)) return QteKey.Q;
            if (IsQteTimingKeyPressed(settings, keyboard, mouse, QteKey.W)) return QteKey.W;
            if (IsQteTimingKeyPressed(settings, keyboard, mouse, QteKey.E)) return QteKey.E;
            if (IsQteTimingKeyPressed(settings, keyboard, mouse, QteKey.R)) return QteKey.R;
            return QteKey.None;
        }

        public static bool IsQteTimingKeyPressed(GameSettings settings, Keyboard keyboard, Mouse mouse, QteKey key)
        {
            int slot = key switch
            {
                QteKey.Q => 0,
                QteKey.W => 1,
                QteKey.E => 2,
                QteKey.R => 5,
                _ => -1,
            };
            if (slot < 0) return false;
            if (settings != null)
                return settings.GetSlotBind(slot).WasPressedThisFrame(keyboard, mouse);
            if (keyboard == null) return false;
            return key switch
            {
                QteKey.Q => keyboard.qKey.wasPressedThisFrame,
                QteKey.W => keyboard.wKey.wasPressedThisFrame,
                QteKey.E => keyboard.eKey.wasPressedThisFrame,
                QteKey.R => keyboard.rKey.wasPressedThisFrame,
                _ => false,
            };
        }

        public static QteKey ReadPressedFieldQteKey(GameSettings settings, Keyboard keyboard, Mouse mouse, QteKey expectedKey)
        {
            // Favor expected key first so same-frame chords never falsely register as WrongKey.
            if (expectedKey != QteKey.None && IsFieldQteKeyPressed(settings, keyboard, mouse, expectedKey))
                return expectedKey;

            if (IsFieldQteKeyPressed(settings, keyboard, mouse, QteKey.Q)) return QteKey.Q;
            if (IsFieldQteKeyPressed(settings, keyboard, mouse, QteKey.W)) return QteKey.W;
            if (IsFieldQteKeyPressed(settings, keyboard, mouse, QteKey.E)) return QteKey.E;
            if (IsFieldQteKeyPressed(settings, keyboard, mouse, QteKey.D)) return QteKey.D;
            if (IsFieldQteKeyPressed(settings, keyboard, mouse, QteKey.F)) return QteKey.F;
            if (IsFieldQteKeyPressed(settings, keyboard, mouse, QteKey.R)) return QteKey.R;
            if (IsFieldQteKeyPressed(settings, keyboard, mouse, QteKey.T)) return QteKey.T;
            return QteKey.None;
        }

        public static bool TryFindLocalIllusionState(Simulation world, Unit unit, out LocalIllusionState state)
        {
            if (world != null && unit != null && unit.IsAlive
                && world.TryGetLocalIllusionState(unit, out state)
                && state.Active)
                return true;
            state = default;
            return false;
        }

        public static Vector2 ApplyIllusionCursorPull(Mouse mouse, Vector2 mousePos, in LocalIllusionState ill)
        {
            var cam = Camera.main;
            if (cam == null) return mousePos;
            var worldTarget = WorldScale.ToWorld(ill.CursorPullTargetPos) + Vector3.up * 1.10f;
            var sp = cam.WorldToScreenPoint(worldTarget);
            if (sp.z <= 0.1f) return mousePos;

            var targetScreen = new Vector2(sp.x, sp.y);
            var delta = targetScreen - mousePos;
            float dist = delta.magnitude;
            if (dist < 10f || dist > 1800f) return mousePos;

            // Strong visceral magnetic pull toward the "17 pieces" ally across the whole screen,
            // with periodic involuntary knife-hand jerks (still fightable if actively dragging away).
            float t = Time.unscaledTime;
            float jerkWave = Mathf.Sin(t * 10.5f) * Mathf.Sin(t * 5.1f);
            float twitch = jerkWave > 0.45f ? 2.25f : (0.92f + 0.16f * Mathf.Sin(t * 7.4f));
            float proximityBoost = Mathf.Lerp(1.38f, 0.85f, Mathf.Clamp01(dist / 780f));
            float strength = Mathf.Clamp01(ill.CursorPullStrength01);
            float speedPx = (245f + 295f * strength) * proximityBoost * twitch;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float step = Mathf.Min(dist - 8f, speedPx * dt);
            if (step <= 0.05f) return mousePos;

            var next = mousePos + (delta / dist) * step;
            next.x = Mathf.Clamp(next.x, 4f, Mathf.Max(4f, Screen.width - 4f));
            next.y = Mathf.Clamp(next.y, 4f, Mathf.Max(4f, Screen.height - 4f));
            mouse.WarpCursorPosition(next);
            return next;
        }

        public static bool TryFindActiveFieldQte(Simulation world, Unit unit, out LocalIllusionState state)
        {
            if (TryFindLocalIllusionState(world, unit, out state)
                && state.FieldQteActive
                && (state.FieldQteExpectedKey != QteKey.None || state.FieldQteExpectedKey2 != QteKey.None))
                return true;
            state = default;
            return false;
        }

        public static bool IsFieldQteKeyPressed(GameSettings settings, Keyboard keyboard, Mouse mouse, QteKey key)
        {
            if (key == QteKey.Q || key == QteKey.W || key == QteKey.E || key == QteKey.R)
                return IsQteTimingKeyPressed(settings, keyboard, mouse, key);
            if (settings != null)
            {
                return key switch
                {
                    QteKey.Space => settings.GetActionBind(ActionBinding.CameraCenter).WasPressedThisFrame(keyboard, mouse)
                        || (keyboard != null && keyboard.spaceKey.wasPressedThisFrame),
                    QteKey.D => settings.GetSlotBind(3).WasPressedThisFrame(keyboard, mouse),
                    QteKey.F => settings.GetSlotBind(4).WasPressedThisFrame(keyboard, mouse),
                    QteKey.T => settings.GetSlotBind(6).WasPressedThisFrame(keyboard, mouse),
                    QteKey.C => settings.GetActionBind(ActionBinding.RemovePortal).WasPressedThisFrame(keyboard, mouse)
                        || (keyboard != null && keyboard.cKey.wasPressedThisFrame),
                    _ => false,
                };
            }
            if (keyboard == null) return false;
            return key switch
            {
                QteKey.Space => keyboard.spaceKey.wasPressedThisFrame,
                QteKey.D => keyboard.dKey.wasPressedThisFrame,
                QteKey.F => keyboard.fKey.wasPressedThisFrame,
                QteKey.T => keyboard.tKey.wasPressedThisFrame,
                QteKey.C => keyboard.cKey.wasPressedThisFrame,
                _ => false,
            };
        }

        public static bool TryFindFirstPersonAim(Unit unit, out IFirstPersonAimAbility fpAim)
        {
            if (unit != null)
            {
                for (int i = 0; i < unit.Abilities.Count; i++)
                {
                    if (unit.Abilities[i] is IFirstPersonAimAbility fp && fp.IsFirstPersonActive(unit))
                    {
                        fpAim = fp;
                        return true;
                    }
                }
            }
            fpAim = null;
            return false;
        }
    }
}
