using System;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public sealed partial class UnitBars
    {
        const int AmmoDrumChambers = 6;
        const float AmmoDrumBoxSize = 48f;
        const float AmmoDrumDiameter = 32f;
        const float AmmoChamberSize = 16f;
        const float AmmoChamberRadius = 10.5f;
        const float AmmoTurnSeconds = 0.16f;
        const float AmmoReloadEjectTime = 0.08f;
        const float AmmoReloadLoadFrom = 0.44f;
        const float AmmoReloadLoadTo = 0.80f;
        const float AmmoReloadSpinAt = 0.88f;
        const float AmmoReloadSpinDuration = 0.40f;

        static bool ammoDrumTexturesLoaded;
        static Texture2D texDrumSteel, texDrumOrange, texDrumRed;
        static Texture2D texChamberLoaded, texChamberLoadedDim, texChamberEmpty, texChamberEmptyRed;
        static Texture2D texGlowOrange, texGlowRed;

        static readonly Color AmmoLabelArmed = new Color(1f, 0.941f, 0.816f, 1f);
        static readonly Color AmmoLabelOff = new Color(0.784f, 0.784f, 0.784f, 1f);
        static readonly Color AmmoLabelEmpty = new Color(1f, 0.690f, 0.643f, 1f);

        sealed partial class Bar
        {
            public VisualElement AmmoRoot;
            public VisualElement AmmoGlow;
            public VisualElement AmmoDrum;
            public VisualElement[] AmmoChambers;
            public Label AmmoLabel;

            public bool AmmoInitialized;
            public int AmmoUnitId = -1;
            public int AmmoLastCount = -1;
            public int AmmoLastSpentSeq = -1;
            public int AmmoLastReloadSeq = -1;
            public int AmmoShownCount = -1;
            public int AmmoShownState = -1; // 0 = Off, 1 = Armed, 2 = Empty
            public int AmmoTurnSteps;

            public float AmmoAngleCurrent;
            public float AmmoAngleStart;
            public float AmmoAngleTarget;
            public float AmmoSpinElapsed;
            public float AmmoSpinDuration;

            public bool AmmoReloadActive;
            public float AmmoReloadElapsed;
            public int AmmoReloadTarget;
            public bool AmmoReloadSpinStarted;

            public float AmmoPopElapsed = 1f;
            public float AmmoPopDuration = 0.2f;
            public float AmmoPopPeakScale = 1f;
            public float AmmoPulsePhase;
        }

        static void EnsureAmmoDrumTextures()
        {
            if (ammoDrumTexturesLoaded) return;
            ammoDrumTexturesLoaded = true;
            texDrumSteel = Resources.Load<Texture2D>("Hud/BillyDrum/drum_steel");
            texDrumOrange = Resources.Load<Texture2D>("Hud/BillyDrum/drum_orange");
            texDrumRed = Resources.Load<Texture2D>("Hud/BillyDrum/drum_red");
            texChamberLoaded = Resources.Load<Texture2D>("Hud/BillyDrum/chamber_loaded");
            texChamberLoadedDim = Resources.Load<Texture2D>("Hud/BillyDrum/chamber_loaded_dim");
            texChamberEmpty = Resources.Load<Texture2D>("Hud/BillyDrum/chamber_empty");
            texChamberEmptyRed = Resources.Load<Texture2D>("Hud/BillyDrum/chamber_empty_red");
            texGlowOrange = Resources.Load<Texture2D>("Hud/BillyDrum/drum_glow_orange");
            texGlowRed = Resources.Load<Texture2D>("Hud/BillyDrum/drum_glow_red");
        }

        static void InitAmmoDrum(Bar bar)
        {
            var root = new VisualElement { pickingMode = PickingMode.Ignore };
            root.style.position = Position.Absolute;
            root.style.left = 62f;
            root.style.top = -40f;
            root.style.width = AmmoDrumBoxSize;
            root.style.height = AmmoDrumBoxSize;
            root.style.overflow = Overflow.Visible;
            root.style.display = DisplayStyle.None;

            var glow = new VisualElement { pickingMode = PickingMode.Ignore };
            glow.usageHints |= UsageHints.DynamicColor;
            glow.style.position = Position.Absolute;
            glow.style.left = 0f;
            glow.style.top = 0f;
            glow.style.width = AmmoDrumBoxSize;
            glow.style.height = AmmoDrumBoxSize;
            glow.style.opacity = 0f;
            root.Add(glow);

            float drumOffset = (AmmoDrumBoxSize - AmmoDrumDiameter) * 0.5f;
            var drum = new VisualElement { pickingMode = PickingMode.Ignore };
            drum.usageHints |= UsageHints.DynamicTransform;
            drum.style.position = Position.Absolute;
            drum.style.left = drumOffset;
            drum.style.top = drumOffset;
            drum.style.width = AmmoDrumDiameter;
            drum.style.height = AmmoDrumDiameter;
            drum.style.overflow = Overflow.Visible;
            drum.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(50f));
            root.Add(drum);

            var chambers = new VisualElement[AmmoDrumChambers];
            float step = 360f / AmmoDrumChambers;
            for (int i = 0; i < AmmoDrumChambers; i++)
            {
                float rad = (i * step - 90f) * Mathf.Deg2Rad;
                float cx = AmmoDrumDiameter * 0.5f + AmmoChamberRadius * Mathf.Cos(rad) - AmmoChamberSize * 0.5f;
                float cy = AmmoDrumDiameter * 0.5f + AmmoChamberRadius * Mathf.Sin(rad) - AmmoChamberSize * 0.5f;
                var slot = new VisualElement { pickingMode = PickingMode.Ignore };
                slot.style.position = Position.Absolute;
                slot.style.left = cx;
                slot.style.top = cy;
                slot.style.width = AmmoChamberSize;
                slot.style.height = AmmoChamberSize;
                drum.Add(slot);
                chambers[i] = slot;
            }

            var label = new Label { pickingMode = PickingMode.Ignore };
            label.usageHints |= UsageHints.DynamicTransform;
            label.style.position = Position.Absolute;
            label.style.left = 0f;
            label.style.right = 0f;
            label.style.top = 0f;
            label.style.bottom = 0f;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.fontSize = 12;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.color = Color.white;
            label.style.textShadow = new TextShadow { offset = new Vector2(0f, 1f), blurRadius = 2.5f, color = Color.black };
            label.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(50f));
            root.Add(label);

            bar.Anchor.Add(root);
            bar.AmmoRoot = root;
            bar.AmmoGlow = glow;
            bar.AmmoDrum = drum;
            bar.AmmoChambers = chambers;
            bar.AmmoLabel = label;
        }

        static void HideAmmoDrum(Bar bar)
        {
            if (bar.AmmoRoot == null) return;
            SetDisplay(bar.AmmoRoot, DisplayStyle.None);
            bar.AmmoReloadActive = false;
            bar.AmmoInitialized = false;
            bar.AmmoUnitId = -1;
        }

        static IAmmoDrumAbility FindAmmoDrum(Unit unit)
        {
            if (unit == null) return null;
            var list = unit.Abilities;
            for (int i = 0; i < list.Count; i++)
                if (list[i] is IAmmoDrumAbility drum) return drum;
            return null;
        }

        static void UpdateAmmoDrum(Bar bar, Unit unit, bool localOwned, float dt)
        {
            if (bar.AmmoRoot == null) return;
            var drumAb = localOwned && unit != null && unit.Kind == UnitKind.Hero ? FindAmmoDrum(unit) : null;
            if (drumAb == null)
            {
                if (bar.AmmoRoot.style.display != DisplayStyle.None)
                    HideAmmoDrum(bar);
                return;
            }

            EnsureAmmoDrumTextures();
            SetDisplay(bar.AmmoRoot, DisplayStyle.Flex);

            int bullets = Mathf.Clamp(drumAb.Ammo, 0, AmmoDrumChambers);
            int state = !drumAb.IsArmed ? 0 : (bullets > 0 ? 1 : 2);

            if (!bar.AmmoInitialized || bar.AmmoUnitId != unit.Id)
            {
                bar.AmmoInitialized = true;
                bar.AmmoUnitId = unit.Id;
                bar.AmmoLastCount = bullets;
                bar.AmmoLastSpentSeq = drumAb.SpentSeq;
                bar.AmmoLastReloadSeq = drumAb.ReloadSeq;
                bar.AmmoShownCount = -1;
                bar.AmmoShownState = -1;
                bar.AmmoTurnSteps = 0;
                bar.AmmoAngleCurrent = bar.AmmoAngleStart = bar.AmmoAngleTarget = 0f;
                bar.AmmoSpinDuration = 0f;
                bar.AmmoReloadActive = false;
                bar.AmmoPopElapsed = 1f;
                bar.AmmoDrum.style.rotate = new Rotate(0f);
            }

            bool reloadTriggered = drumAb.ReloadSeq != bar.AmmoLastReloadSeq && drumAb.ReloadSeq > bar.AmmoLastReloadSeq;
            bool spentTriggered = drumAb.SpentSeq != bar.AmmoLastSpentSeq && drumAb.SpentSeq > bar.AmmoLastSpentSeq;

            if (spentTriggered)
            {
                int delta = drumAb.SpentStep > 0 ? drumAb.SpentStep : Math.Max(1, bar.AmmoLastCount - bullets);
                bar.AmmoReloadActive = false;
                bar.AmmoTurnSteps += delta;
                StartAmmoSpin(bar, -bar.AmmoTurnSteps * (360f / AmmoDrumChambers), AmmoTurnSeconds);
                TriggerAmmoLabelPop(bar, peakScale: 1.5f, duration: 0.2f);
            }
            else if (reloadTriggered)
            {
                bar.AmmoReloadActive = true;
                bar.AmmoReloadElapsed = 0f;
                bar.AmmoReloadTarget = bullets;
                bar.AmmoReloadSpinStarted = false;
            }
            else if (bullets != bar.AmmoLastCount)
            {
                if (bullets < bar.AmmoLastCount)
                {
                    bar.AmmoReloadActive = false;
                    bar.AmmoTurnSteps += bar.AmmoLastCount - bullets;
                    StartAmmoSpin(bar, -bar.AmmoTurnSteps * (360f / AmmoDrumChambers), AmmoTurnSeconds);
                    TriggerAmmoLabelPop(bar, peakScale: 1.5f, duration: 0.2f);
                }
                else
                {
                    bar.AmmoReloadActive = false;
                }
            }

            bar.AmmoLastCount = bullets;
            bar.AmmoLastSpentSeq = drumAb.SpentSeq;
            bar.AmmoLastReloadSeq = drumAb.ReloadSeq;

            int displayedBullets = bullets;
            if (bar.AmmoReloadActive)
            {
                bar.AmmoReloadElapsed += dt;
                int target = bar.AmmoReloadTarget;
                if (bar.AmmoReloadElapsed < AmmoReloadEjectTime)
                {
                    displayedBullets = Math.Min(bar.AmmoShownCount >= 0 ? bar.AmmoShownCount : 0, target);
                }
                else if (bar.AmmoReloadElapsed < AmmoReloadLoadFrom)
                {
                    displayedBullets = 0;
                }
                else if (bar.AmmoReloadElapsed < AmmoReloadSpinAt)
                {
                    float frac = Mathf.Clamp01((bar.AmmoReloadElapsed - AmmoReloadLoadFrom) / Mathf.Max(0.01f, AmmoReloadLoadTo - AmmoReloadLoadFrom));
                    int loaded = target > 0 ? Mathf.Clamp(1 + Mathf.FloorToInt(frac * (target - 1) + 0.0001f), 1, target) : 0;
                    if (loaded > bar.AmmoShownCount)
                        TriggerAmmoLabelPop(bar, peakScale: 1.25f, duration: 0.12f);
                    displayedBullets = loaded;
                }
                else
                {
                    displayedBullets = target;
                    if (!bar.AmmoReloadSpinStarted)
                    {
                        bar.AmmoReloadSpinStarted = true;
                        bar.AmmoTurnSteps += AmmoDrumChambers;
                        StartAmmoSpin(bar, -bar.AmmoTurnSteps * (360f / AmmoDrumChambers), AmmoReloadSpinDuration);
                    }
                    if (bar.AmmoReloadElapsed >= AmmoReloadSpinAt + AmmoReloadSpinDuration)
                        bar.AmmoReloadActive = false;
                }
            }

            // Smooth ease-out cylinder spin
            if (bar.AmmoSpinDuration > 0f)
            {
                bar.AmmoSpinElapsed += dt;
                float u = Mathf.Clamp01(bar.AmmoSpinElapsed / bar.AmmoSpinDuration);
                float eased = 1f - (1f - u) * (1f - u) * (1f - u);
                bar.AmmoAngleCurrent = Mathf.Lerp(bar.AmmoAngleStart, bar.AmmoAngleTarget, eased);
                if (u >= 1f) bar.AmmoSpinDuration = 0f;
                bar.AmmoDrum.style.rotate = new Rotate(Angle.Degrees(bar.AmmoAngleCurrent));
            }

            // Label pop animation
            if (bar.AmmoPopElapsed < bar.AmmoPopDuration)
            {
                bar.AmmoPopElapsed += dt;
                float u = Mathf.Clamp01(bar.AmmoPopElapsed / Mathf.Max(0.01f, bar.AmmoPopDuration));
                float s = Mathf.Lerp(bar.AmmoPopPeakScale, 1f, 1f - (1f - u) * (1f - u));
                bar.AmmoLabel.style.scale = new Scale(new Vector2(s, s));
            }
            else if (bar.AmmoPopPeakScale > 1.001f)
            {
                bar.AmmoPopPeakScale = 1f;
                bar.AmmoLabel.style.scale = new Scale(Vector2.one);
            }

            // State & chamber visuals
            bool stateChanged = bar.AmmoShownState != state;
            bool countChanged = bar.AmmoShownCount != displayedBullets;
            if (stateChanged)
            {
                bar.AmmoShownState = state;
                var drumTex = state == 1 ? texDrumOrange : state == 2 ? texDrumRed : texDrumSteel;
                bar.AmmoDrum.style.backgroundImage = drumTex != null ? new StyleBackground(drumTex) : new StyleBackground(StyleKeyword.None);
                var glowTex = state == 1 ? texGlowOrange : state == 2 ? texGlowRed : null;
                bar.AmmoGlow.style.backgroundImage = glowTex != null ? new StyleBackground(glowTex) : new StyleBackground(StyleKeyword.None);
                bar.AmmoLabel.style.color = state == 1 ? AmmoLabelArmed : state == 2 ? AmmoLabelEmpty : AmmoLabelOff;
                if (state == 0) bar.AmmoGlow.style.opacity = 0f;
            }

            if (stateChanged || countChanged || spentTriggered || reloadTriggered)
            {
                bar.AmmoShownCount = displayedBullets;
                bar.AmmoLabel.text = displayedBullets.ToString();
                var loadedTex = state == 0 ? texChamberLoadedDim : texChamberLoaded;
                var emptyTex = state == 2 ? texChamberEmptyRed : texChamberEmpty;
                int turnMod = ((bar.AmmoTurnSteps % AmmoDrumChambers) + AmmoDrumChambers) % AmmoDrumChambers;
                for (int i = 0; i < AmmoDrumChambers; i++)
                {
                    int k = ((i - turnMod) % AmmoDrumChambers + AmmoDrumChambers) % AmmoDrumChambers;
                    var tex = k < displayedBullets ? loadedTex : emptyTex;
                    bar.AmmoChambers[i].style.backgroundImage = tex != null ? new StyleBackground(tex) : new StyleBackground(StyleKeyword.None);
                }
            }

            // Glow pulse: Armed breathes 0.35..0.85 (0.9 s half-cycle), Empty blinks 0.2..1.0 (0.5 s half-cycle)
            if (state != 0)
            {
                bar.AmmoPulsePhase += dt;
                float period = state == 1 ? 0.9f : 0.5f;
                float wave = 0.5f - 0.5f * Mathf.Cos(bar.AmmoPulsePhase * Mathf.PI / period);
                bar.AmmoGlow.style.opacity = state == 1 ? Mathf.Lerp(0.35f, 0.85f, wave) : Mathf.Lerp(1.0f, 0.2f, wave);
            }
        }

        static void StartAmmoSpin(Bar bar, float targetAngle, float duration)
        {
            bar.AmmoAngleStart = bar.AmmoAngleCurrent;
            bar.AmmoAngleTarget = targetAngle;
            bar.AmmoSpinElapsed = 0f;
            bar.AmmoSpinDuration = Mathf.Max(0.01f, duration);
        }

        static void TriggerAmmoLabelPop(Bar bar, float peakScale, float duration)
        {
            bar.AmmoPopPeakScale = peakScale;
            bar.AmmoPopDuration = duration;
            bar.AmmoPopElapsed = 0f;
            bar.AmmoLabel.style.scale = new Scale(new Vector2(peakScale, peakScale));
        }
    }
}
