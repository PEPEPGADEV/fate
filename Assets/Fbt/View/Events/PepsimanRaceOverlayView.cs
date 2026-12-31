using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// World visuals (dropped spinning Pepsi/Cola cans, flying can projectiles, Cola-mark danger ring, burst FX &amp; SFX)
    /// plus UI Toolkit overlays for Round 12 Pepsiman Containment Breach:
    /// - Compact top anomaly status strip (countdown, hunting, Cola rage target, drinking Pepsi, friendly team);
    /// - Lobotomy Corporation style containment-breach alert ("PEPSI MAN HAS BREACHED THE CONTAINMENT");
    /// - Bottom Big Pepsi Can vehicle status strip.
    /// </summary>
    public sealed class PepsimanRaceOverlayView
    {
        const string PepsiCanModelPath = "Events/Pepsiman/PepsiCan/pepsi_can";
        const string ColaCanModelPath = "Events/Pepsiman/PepsiCan/cola_can";

        const string SfxCanPickup = "Audio/Events/Pepsiman/Sfx/pepsiman_can_pickup";
        const string SfxCanOpen = "Audio/Events/Pepsiman/Sfx/pepsiman_can_open";
        const string SfxShout = "Audio/Events/Pepsiman/Sfx/pepsiman_shout";
        const string SfxShoutStinger = "Audio/Events/Pepsiman/Sfx/pepsiman_shout_stinger";
        const string SfxBreachAlarm = "Audio/Events/Pepsiman/Sfx/pepsiman_breach_alarm";
        const string SfxHurt1 = "Audio/Events/Pepsiman/Sfx/pepsiman_hurt_1";
        const string SfxHurt2 = "Audio/Events/Pepsiman/Sfx/pepsiman_hurt_2";
        const string SfxBigCanDetonate = "Audio/Events/Pepsiman/Sfx/pepsiman_bigcan_q_detonate";
        const string SfxBigCanShrink = "Audio/Events/Pepsiman/Sfx/pepsiman_bigcan_w_shrink";
        const string SfxBigCanGrow = "Audio/Events/Pepsiman/Sfx/pepsiman_bigcan_e_grow";

        const float BreachTotalDuration = 4.4f;
        const float BreachOpenDuration = 0.22f;
        const float BreachCloseDuration = 0.30f;
        const float DefaultStatusTop = 124f;
        const float StatusBannerGap = 6f;

        static GameObject cachedPepsiCanPrefab;
        static GameObject cachedColaCanPrefab;
        static readonly Dictionary<string, AudioClip> ClipCache = new Dictionary<string, AudioClip>(12);
        static bool pendingBreachAlertFromCue;

        // HUD top anomaly status strip & layout anchors
        readonly VisualElement hostRoot;
        readonly VisualElement duelHeaderEl;
        readonly VisualElement roundCountdownEl;
        readonly VisualElement matchBannersEl;
        readonly VisualElement statusCard;
        readonly Label statusTitle;
        readonly Label statusState;
        readonly Label statusHint;
        float shownStatusTop = DefaultStatusTop;

        // Lobotomy Corporation style containment breach overlay
        readonly VisualElement breachVignette;
        readonly VisualElement breachBanner;
        readonly VisualElement breachBackdrop;
        readonly Label breachHeadline;
        readonly Label breachSubline;
        readonly HudMeshBuilder vignetteMesh = new HudMeshBuilder(64, 192);
        readonly HudMeshBuilder breachMesh = new HudMeshBuilder(512, 1536);
        float breachAge = -1f;
        bool breachShownThisRound;
        bool prevBreached;

        // HUD bottom Big Pepsi Can banner
        readonly VisualElement bigCanCard;
        readonly Label bigCanStatsLabel;

        // World ground cans, flying cans & Cola-marked target rings
        GameObject worldHost;
        readonly Dictionary<int, GameObject> groundCanObjs = new Dictionary<int, GameObject>(16);
        readonly Dictionary<int, FlyingCanVisual> flyingCanObjs = new Dictionary<int, FlyingCanVisual>(16);
        readonly Dictionary<int, ColaMarkRingVisual> colaRingObjs = new Dictionary<int, ColaMarkRingVisual>(8);
        readonly List<int> staleIds = new List<int>(16);

        struct FlyingCanVisual
        {
            public GameObject Root;
            public Material TrailMat;
            public float LaunchDist;
        }

        struct ColaMarkRingVisual
        {
            public GameObject Root;
            public LineRenderer Ring;
            public Material Mat;
        }

        struct ShockwaveRing
        {
            public GameObject Obj;
            public LineRenderer Line;
            public Material Mat;
            public float MaxRadius;
            public float Age;
            public float Duration;
        }

        public PepsimanRaceOverlayView(VisualElement root)
        {
            hostRoot = root.Q("hud-root") ?? root;
            duelHeaderEl = root.Q("duel-header");
            roundCountdownEl = root.Q("round-countdown");
            matchBannersEl = root.Q("match-banners");

            void AttachLayer(VisualElement el)
            {
                var lobbyEl = hostRoot.Q("lobby");
                int idx = lobbyEl != null ? hostRoot.IndexOf(lobbyEl) : -1;
                if (idx >= 0) hostRoot.Insert(idx, el); else hostRoot.Add(el);
            }

            // 1. Compact top-center Containment Breach status strip (positioned below capture-zone & round banners)
            statusCard = new VisualElement { name = "pepsiman-race-hud", pickingMode = PickingMode.Ignore };
            statusCard.style.position = Position.Absolute;
            statusCard.style.top = DefaultStatusTop;
            statusCard.style.left = Length.Percent(50);
            statusCard.style.marginLeft = -215;
            statusCard.style.width = 430;
            statusCard.style.paddingLeft = 12;
            statusCard.style.paddingRight = 12;
            statusCard.style.paddingTop = 6;
            statusCard.style.paddingBottom = 6;
            statusCard.style.backgroundColor = new Color(0.05f, 0.05f, 0.09f, 0.90f);
            statusCard.style.borderTopWidth = 2;
            statusCard.style.borderBottomWidth = 2;
            statusCard.style.borderLeftWidth = 2;
            statusCard.style.borderRightWidth = 2;
            var borderCol = new Color(0.96f, 0.34f, 0.24f, 0.88f);
            statusCard.style.borderTopColor = borderCol;
            statusCard.style.borderBottomColor = borderCol;
            statusCard.style.borderLeftColor = borderCol;
            statusCard.style.borderRightColor = borderCol;
            statusCard.style.borderTopLeftRadius = 8;
            statusCard.style.borderTopRightRadius = 8;
            statusCard.style.borderBottomLeftRadius = 8;
            statusCard.style.borderBottomRightRadius = 8;
            statusCard.style.display = DisplayStyle.None;

            var headerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.justifyContent = Justify.SpaceBetween;
            headerRow.style.alignItems = Align.Center;

            statusTitle = new Label("ПРОРЫВ СОДЕРЖАНИЯ: ПЕПСИМЕН");
            statusTitle.style.color = new Color(1f, 0.78f, 0.30f, 1f);
            statusTitle.style.fontSize = 11;
            statusTitle.style.unityFontStyleAndWeight = FontStyle.Bold;

            statusState = new Label("");
            statusState.style.color = Color.white;
            statusState.style.fontSize = 11;
            statusState.style.unityFontStyleAndWeight = FontStyle.Bold;

            headerRow.Add(statusTitle);
            headerRow.Add(statusState);
            statusCard.Add(headerRow);

            statusHint = new Label("КОЛА → НАТРАВИТЬ НА ВРАГА  ·  ПЕПСИ → УГОСТИТЬ ПЕПСИМЕНА");
            statusHint.style.color = new Color(0.76f, 0.84f, 0.94f, 0.90f);
            statusHint.style.fontSize = 10;
            statusHint.style.marginTop = 2;
            statusHint.style.unityTextAlign = TextAnchor.MiddleCenter;
            statusCard.Add(statusHint);
            AttachLayer(statusCard);

            // 2. Lobotomy Corporation style containment breach overlay (non-blocking)
            breachVignette = new VisualElement { name = "pepsiman-breach-vignette", pickingMode = PickingMode.Ignore };
            breachVignette.style.position = Position.Absolute;
            breachVignette.style.left = 0;
            breachVignette.style.right = 0;
            breachVignette.style.top = 0;
            breachVignette.style.bottom = 0;
            breachVignette.style.display = DisplayStyle.None;
            breachVignette.generateVisualContent += DrawBreachVignette;
            AttachLayer(breachVignette);

            breachBanner = new VisualElement { name = "pepsiman-breach-banner", pickingMode = PickingMode.Ignore };
            breachBanner.style.position = Position.Absolute;
            breachBanner.style.left = 0;
            breachBanner.style.right = 0;
            breachBanner.style.top = Length.Percent(20);
            breachBanner.style.height = 128;
            breachBanner.style.justifyContent = Justify.Center;
            breachBanner.style.alignItems = Align.Center;
            breachBanner.style.overflow = Overflow.Hidden;
            breachBanner.style.display = DisplayStyle.None;

            breachBackdrop = new VisualElement { pickingMode = PickingMode.Ignore };
            breachBackdrop.style.position = Position.Absolute;
            breachBackdrop.style.left = 0;
            breachBackdrop.style.right = 0;
            breachBackdrop.style.top = 0;
            breachBackdrop.style.bottom = 0;
            breachBackdrop.generateVisualContent += DrawBreachBannerBackground;
            breachBanner.Add(breachBackdrop);

            var topAlertTag = new Label("// SECOND WARNING  ·  CONTAINMENT BREACH DETECTED  ·  RISK LEVEL: HE //")
            {
                pickingMode = PickingMode.Ignore,
            };
            topAlertTag.style.color = new Color(1f, 0.80f, 0.20f, 0.98f);
            topAlertTag.style.fontSize = 11;
            topAlertTag.style.unityFontStyleAndWeight = FontStyle.Bold;
            topAlertTag.style.letterSpacing = 2.5f;
            topAlertTag.style.unityTextAlign = TextAnchor.MiddleCenter;
            topAlertTag.style.marginBottom = 2;

            breachHeadline = new Label("PEPSI MAN HAS BREACHED THE CONTAINMENT")
            {
                pickingMode = PickingMode.Ignore,
            };
            breachHeadline.style.color = new Color(1f, 0.94f, 0.94f, 1f);
            breachHeadline.style.fontSize = 28;
            breachHeadline.style.unityFontStyleAndWeight = FontStyle.Bold;
            breachHeadline.style.letterSpacing = 2.0f;
            breachHeadline.style.unityTextAlign = TextAnchor.MiddleCenter;
            breachHeadline.style.textShadow = new TextShadow
            {
                offset = new Vector2(0f, 0f),
                blurRadius = 10f,
                color = new Color(1f, 0.08f, 0.12f, 0.98f),
            };

            breachSubline = new Label("CODE: O-01-PEPSI   |   RISK LEVEL: HE   |   PROTOCOL: SECOND TRUMPET   |   REDIRECT WITH COLA OR APPEASE WITH PEPSI")
            {
                pickingMode = PickingMode.Ignore,
            };
            breachSubline.style.color = new Color(1f, 0.56f, 0.56f, 0.95f);
            breachSubline.style.fontSize = 11;
            breachSubline.style.unityFontStyleAndWeight = FontStyle.Bold;
            breachSubline.style.letterSpacing = 1.6f;
            breachSubline.style.unityTextAlign = TextAnchor.MiddleCenter;
            breachSubline.style.marginTop = 3;

            breachBanner.Add(topAlertTag);
            breachBanner.Add(breachHeadline);
            breachBanner.Add(breachSubline);
            AttachLayer(breachBanner);

            // 3. Bottom-center Big Pepsi Can riding banner
            bigCanCard = new VisualElement { name = "big-pepsi-can-hud", pickingMode = PickingMode.Ignore };
            bigCanCard.style.position = Position.Absolute;
            bigCanCard.style.bottom = 176;
            bigCanCard.style.left = Length.Percent(50);
            bigCanCard.style.marginLeft = -260;
            bigCanCard.style.width = 520;
            bigCanCard.style.paddingLeft = 14;
            bigCanCard.style.paddingRight = 14;
            bigCanCard.style.paddingTop = 8;
            bigCanCard.style.paddingBottom = 8;
            bigCanCard.style.backgroundColor = new Color(0.05f, 0.08f, 0.16f, 0.92f);
            bigCanCard.style.borderTopWidth = 2;
            bigCanCard.style.borderBottomWidth = 2;
            bigCanCard.style.borderLeftWidth = 2;
            bigCanCard.style.borderRightWidth = 2;
            var gold = new Color(0.96f, 0.78f, 0.28f, 0.95f);
            bigCanCard.style.borderTopColor = gold;
            bigCanCard.style.borderBottomColor = gold;
            bigCanCard.style.borderLeftColor = gold;
            bigCanCard.style.borderRightColor = gold;
            bigCanCard.style.borderTopLeftRadius = 8;
            bigCanCard.style.borderTopRightRadius = 8;
            bigCanCard.style.borderBottomLeftRadius = 8;
            bigCanCard.style.borderBottomRightRadius = 8;
            bigCanCard.style.display = DisplayStyle.None;

            var bigTitle = new Label("БОЛЬШАЯ БАНКА ПЕПСИ · ПКМ — КАТИТЬСЯ · СКИЛЫ В НИЖНЕЙ ПАНЕЛИ");
            bigTitle.style.color = gold;
            bigTitle.style.fontSize = 12;
            bigTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            bigTitle.style.unityTextAlign = TextAnchor.MiddleCenter;

            bigCanStatsLabel = new Label("");
            bigCanStatsLabel.style.color = new Color(0.86f, 0.94f, 1f, 1f);
            bigCanStatsLabel.style.fontSize = 12;
            bigCanStatsLabel.style.marginTop = 3;
            bigCanStatsLabel.style.unityTextAlign = TextAnchor.MiddleCenter;

            bigCanCard.Add(bigTitle);
            bigCanCard.Add(bigCanStatsLabel);
            AttachLayer(bigCanCard);
        }

        public void Update(Simulation world, Unit own, bool suppressHud)
        {
            float dt = Time.deltaTime;
            StepShockwaves(dt);

            if (world == null)
            {
                statusCard.style.display = DisplayStyle.None;
                bigCanCard.style.display = DisplayStyle.None;
                HideBreachAlert();
                prevBreached = false;
                breachShownThisRound = false;
                pendingBreachAlertFromCue = false;
                CleanupWorldObjects();
                return;
            }

            var race = world.Rounds.PepsimanRace;
            bool eventActive = world.Rounds.Enabled && race.IsActive;
            if (!eventActive)
            {
                statusCard.style.display = DisplayStyle.None;
                prevBreached = false;
                breachShownThisRound = false;
                pendingBreachAlertFromCue = false;
                CleanupWorldObjects();
            }
            else
            {
                UpdateGroundCans(race);
                UpdateFlyingCans(world);
                UpdateColaMarkRings(world);

                if (!race.HasBreached)
                {
                    breachShownThisRound = false;
                }
                else if (!breachShownThisRound && (!prevBreached || pendingBreachAlertFromCue))
                {
                    breachShownThisRound = true;
                    pendingBreachAlertFromCue = false;
                    TriggerBreachAlert();
                }
                prevBreached = race.HasBreached;

                bool showStatus = !suppressHud && !world.IsEventBriefingPaused;
                statusCard.style.display = showStatus ? DisplayStyle.Flex : DisplayStyle.None;
                if (showStatus)
                {
                    UpdateStatusCardPosition();
                    UpdateStatusCard(world, race, own);
                }
            }

            StepBreachAlert(Time.unscaledDeltaTime, suppressHud);

            // Big Pepsi Can HUD when local hero is driving
            var driverMod = own != null ? BigPepsiCanDriverModifier.Of(own) : null;
            var vehicle = driverMod != null ? world.GetUnit(driverMod.VehicleUnitId) : null;
            var vm = BigPepsiCanVehicleModifier.Of(vehicle);
            if (!suppressHud && driverMod != null && vehicle != null && vehicle.IsAlive && vm != null)
            {
                bigCanCard.style.display = DisplayStyle.Flex;
                string modeTag = vm.IsSmall ? "МАЛАЯ (×0,5 УРОН)" : "ГИГАНТСКАЯ";
                bigCanStatsLabel.text =
                    $"{modeTag}  ·  " +
                    $"ПЕРЕЕЗД {Mathf.RoundToInt(vm.CurrentRunOverDamage)} ЧИСТ.  ·  " +
                    $"ВЗРЫВ {Mathf.RoundToInt(vm.CurrentExplodeDamage)}  ·  " +
                    $"ОСТАЛОСЬ {vm.Remaining:0.0} С";
            }
            else
            {
                bigCanCard.style.display = DisplayStyle.None;
            }
        }

        void UpdateStatusCardPosition()
        {
            float rootY = hostRoot != null && !float.IsNaN(hostRoot.worldBound.y) ? hostRoot.worldBound.y : 0f;
            float desiredTop = DefaultStatusTop;
            desiredTop = Mathf.Max(desiredTop, BottomOf(duelHeaderEl, rootY, StatusBannerGap));
            desiredTop = Mathf.Max(desiredTop, BottomOf(roundCountdownEl, rootY, StatusBannerGap));
            desiredTop = Mathf.Max(desiredTop, BottomOf(matchBannersEl, rootY, StatusBannerGap));
            desiredTop = Mathf.Round(desiredTop);
            if (Mathf.Abs(desiredTop - shownStatusTop) > 0.5f)
            {
                shownStatusTop = desiredTop;
                statusCard.style.top = desiredTop;
            }
        }

        static float BottomOf(VisualElement el, float rootY, float gap)
        {
            if (el == null || el.panel == null) return 0f;
            if (el.style.display == DisplayStyle.None || el.resolvedStyle.display == DisplayStyle.None) return 0f;
            var rect = el.worldBound;
            if (rect.height <= 1f || float.IsNaN(rect.yMax)) return 0f;
            return rect.yMax - rootY + gap;
        }

        void UpdateStatusCard(Simulation world, PepsimanRaceState race, Unit own)
        {
            Color border;
            float ownIgnoreRem = own != null ? race.GetHeroIgnoreRemaining(own.Id) : 0f;
            if (!race.HasBreached)
            {
                border = new Color(0.24f, 0.78f, 1f, 0.92f);
                statusState.text = $"ВЫЛЕЗЕТ ЧЕРЕЗ {Mathf.CeilToInt(Mathf.Max(0f, race.StartDelayRemaining))} С";
                statusState.style.color = new Color(0.42f, 0.88f, 1f, 1f);
                statusHint.text = "АВТОМАТЫ УЖЕ ДОСТУПНЫ — ЗАПАСАЙТЕ БАНКИ ПЕПСИ И КОЛЫ";
            }
            else if (race.IsDrinking)
            {
                border = new Color(0.24f, 0.86f, 1f, 0.92f);
                statusState.text = $"ПЬЁТ ПЕПСИ · {race.DrinkRemaining:0.0} С";
                statusState.style.color = new Color(0.35f, 0.92f, 1f, 1f);
                statusHint.text = ownIgnoreRem > 0.05f
                    ? $"ПЕПСИМЕН БУДЕТ ИГНОРИРОВАТЬ ВАС {ownIgnoreRem:0.0} С ПОСЛЕ ГЛОТКА"
                    : $"КТО УГОСТИЛ ПЕПСИ — ИГНОРИРУЕТСЯ ПЕПСИМЕНОМ {PepsimanRaceState.PepsiIgnoreDuration:0} С";
            }
            else if (race.IsEnraged)
            {
                border = new Color(1f, 0.16f, 0.20f, 0.96f);
                var prey = world.GetUnit(race.ChaseTargetUnitId);
                var mark = PepsimanColaMarkModifier.Of(prey);
                string preyName = prey != null ? (HeroVisual.For(prey)?.Name ?? "ЦЕЛЬ").ToUpperInvariant() : "ЦЕЛЬ";
                float rem = mark != null ? mark.Remaining : 0f;
                statusState.text = $"ЯРОСТЬ КОЛЫ · {rem:0.0} С";
                statusState.style.color = new Color(1f, 0.34f, 0.36f, 1f);
                statusHint.text = own != null && prey != null && prey.Id == own.Id
                    ? "ПЕПСИМЕН ОХОТИТСЯ НА ВАС! КИНЬТЕ В НЕГО ПЕПСИ (ИГНОР 5 С)!"
                    : $"ЦЕЛЬ ЯРОСТИ: {preyName} ({PepsimanRaceState.EnragedSpeed:0} СКОРОСТЬ · {PepsimanRaceState.EnragedTackleDamage:0} ЧИСТ. УРОНА)";
            }
            else if (ownIgnoreRem > 0.05f)
            {
                border = new Color(0.20f, 0.78f, 1f, 0.92f);
                statusState.text = $"ИГНОРИРУЕТ ВАС · {ownIgnoreRem:0.0} С";
                statusState.style.color = new Color(0.36f, 0.90f, 1f, 1f);
                statusHint.text = "ВЫ УГОСТИЛИ ПЕПСИМЕНА — ОН НЕ БЕРЁТ ВАС В ЦЕЛЬ";
            }
            else
            {
                border = new Color(1f, 0.45f, 0.18f, 0.90f);
                statusState.text = $"ОХОТА · {Mathf.RoundToInt(PepsimanRaceState.BaseSpeed)}";
                statusState.style.color = new Color(1f, 0.68f, 0.36f, 1f);
                statusHint.text = "КОЛА → НАТРАВИТЬ НА ВРАГА  ·  ПЕПСИ → ИГНОР ВАС НА 5 С";
            }

            statusCard.style.borderTopColor = border;
            statusCard.style.borderBottomColor = border;
            statusCard.style.borderLeftColor = border;
            statusCard.style.borderRightColor = border;
        }

        void TriggerBreachAlert()
        {
            breachAge = 0f;
            breachVignette.style.display = DisplayStyle.Flex;
            breachBanner.style.display = DisplayStyle.Flex;
            breachVignette.MarkDirtyRepaint();
            breachBackdrop.MarkDirtyRepaint();
            Play2D(SfxBreachAlarm, 0.95f);
            Play2D(SfxShoutStinger, 0.85f);
        }

        void HideBreachAlert()
        {
            breachAge = -1f;
            breachVignette.style.display = DisplayStyle.None;
            breachBanner.style.display = DisplayStyle.None;
        }

        void StepBreachAlert(float dt, bool suppressHud)
        {
            if (breachAge < 0f) return;
            breachAge += dt;
            if (breachAge >= BreachTotalDuration || suppressHud)
            {
                HideBreachAlert();
                return;
            }

            float openFrac = breachAge < BreachOpenDuration
                ? EaseOutCubic(breachAge / BreachOpenDuration)
                : breachAge > BreachTotalDuration - BreachCloseDuration
                    ? 1f - EaseOutCubic((breachAge - (BreachTotalDuration - BreachCloseDuration)) / BreachCloseDuration)
                    : 1f;

            breachBanner.style.height = Mathf.Max(2f, 128f * openFrac);
            breachBanner.style.opacity = Mathf.Clamp01(openFrac * 1.4f);

            float pulse = 0.5f + 0.5f * Mathf.Sin(breachAge * 13f);
            float jitter = (Mathf.Sin(breachAge * 57f) > 0.92f) ? Mathf.Sin(breachAge * 193f) * 3.5f : 0f;
            breachHeadline.style.translate = new Translate(jitter, 0f);
            breachHeadline.style.color = Color.Lerp(new Color(1f, 0.88f, 0.88f, 1f), Color.white, pulse);

            breachVignette.MarkDirtyRepaint();
            breachBackdrop.MarkDirtyRepaint();
        }

        static float EaseOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        void DrawBreachVignette(MeshGenerationContext ctx)
        {
            if (breachAge < 0f) return;
            var rect = breachVignette.contentRect;
            if (rect.width < 10f || rect.height < 10f) return;

            float env = breachAge < 0.25f ? breachAge / 0.25f
                : breachAge > BreachTotalDuration - 0.35f ? (BreachTotalDuration - breachAge) / 0.35f
                : 1f;
            float alarm = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(breachAge * 9.5f));
            float a = Mathf.Clamp01(env) * alarm * 0.42f;
            Color edge = new Color(0.88f, 0.04f, 0.08f, a);
            Color clear = new Color(0.88f, 0.04f, 0.08f, 0f);

            float bw = Mathf.Min(90f, rect.width * 0.08f);
            float bh = Mathf.Min(70f, rect.height * 0.09f);
            vignetteMesh.Clear();
            vignetteMesh.AddQuad(new Vector2(0, 0), new Vector2(rect.width, 0), new Vector2(rect.width, bh), new Vector2(0, bh), edge, edge, clear, clear);
            vignetteMesh.AddQuad(new Vector2(0, rect.height - bh), new Vector2(rect.width, rect.height - bh), new Vector2(rect.width, rect.height), new Vector2(0, rect.height), clear, clear, edge, edge);
            vignetteMesh.AddQuad(new Vector2(0, 0), new Vector2(bw, 0), new Vector2(bw, rect.height), new Vector2(0, rect.height), edge, clear, clear, edge);
            vignetteMesh.AddQuad(new Vector2(rect.width - bw, 0), new Vector2(rect.width, 0), new Vector2(rect.width, rect.height), new Vector2(rect.width - bw, rect.height), clear, edge, edge, clear);
            vignetteMesh.Flush(ctx);
        }

        void DrawBreachBannerBackground(MeshGenerationContext ctx)
        {
            if (breachAge < 0f) return;
            var rect = breachBackdrop.contentRect;
            float w = rect.width;
            float h = rect.height;
            if (w < 10f || h < 6f) return;

            float pulse = 0.5f + 0.5f * Mathf.Sin(breachAge * 10f);
            breachMesh.Clear();

            Color bgDark = new Color(0.06f, 0.01f, 0.02f, 0.93f);
            Color bgMid = new Color(0.18f + 0.08f * pulse, 0.02f, 0.04f, 0.95f);
            breachMesh.AddQuad(new Vector2(0, 0), new Vector2(w * 0.5f, 0), new Vector2(w * 0.5f, h), new Vector2(0, h), bgDark, bgMid, bgMid, bgDark);
            breachMesh.AddQuad(new Vector2(w * 0.5f, 0), new Vector2(w, 0), new Vector2(w, h), new Vector2(w * 0.5f, h), bgMid, bgDark, bgDark, bgMid);

            float stripeH = Mathf.Min(16f, h * 0.14f);
            Color stripeBg = new Color(0.05f, 0.03f, 0.03f, 0.98f);
            breachMesh.AddRectFilled(0f, 0f, w, stripeH, stripeBg);
            breachMesh.AddRectFilled(0f, h - stripeH, w, h, stripeBg);

            Color hazardGold = new Color(0.98f, 0.72f, 0.12f, 0.95f);
            Color hazardRed = new Color(0.95f, 0.14f, 0.18f, 0.96f);
            float pitch = 34f;
            float barW = 16f;
            float scroll = (breachAge * 85f) % pitch;
            for (float x = -pitch * 2f + scroll; x < w + pitch; x += pitch)
            {
                breachMesh.AddQuad(
                    new Vector2(x, 0f), new Vector2(x + barW, 0f),
                    new Vector2(x + barW - stripeH, stripeH), new Vector2(x - stripeH, stripeH),
                    hazardRed, hazardRed, hazardGold, hazardGold);
                float bx = w - x;
                breachMesh.AddQuad(
                    new Vector2(bx, h - stripeH), new Vector2(bx + barW, h - stripeH),
                    new Vector2(bx + barW + stripeH, h), new Vector2(bx + stripeH, h),
                    hazardGold, hazardGold, hazardRed, hazardRed);
            }

            Color neonRed = new Color(1f, 0.16f, 0.20f, 0.75f + 0.25f * pulse);
            breachMesh.AddRectFilled(0f, stripeH, w, stripeH + 2.2f, neonRed);
            breachMesh.AddRectFilled(0f, h - stripeH - 2.2f, w, h - stripeH, neonRed);

            Color scan = new Color(0f, 0f, 0f, 0.22f);
            for (float sy = stripeH + 4f; sy < h - stripeH - 3f; sy += 4f)
                breachMesh.AddRectFilled(0f, sy, w, sy + 1.2f, scan);

            if (h > 56f && w > 540f)
            {
                float cy = h * 0.5f;
                float sideX = Mathf.Max(64f, w * 0.5f - 410f);
                DrawWarningTriangle(breachMesh, new Vector2(sideX, cy), 22f, pulse);
                DrawWarningTriangle(breachMesh, new Vector2(w - sideX, cy), 22f, pulse);
            }

            breachMesh.Flush(ctx);
        }

        static void DrawWarningTriangle(HudMeshBuilder mesh, Vector2 c, float r, float pulse)
        {
            Color rim = new Color(1f, 0.18f + 0.18f * pulse, 0.16f, 0.96f);
            Color fill = new Color(0.14f, 0.02f, 0.03f, 0.92f);
            Color excl = new Color(1f, 0.84f, 0.22f, 0.98f);

            Vector2 top = new Vector2(c.x, c.y - r);
            Vector2 bl = new Vector2(c.x - r * 1.08f, c.y + r * 0.82f);
            Vector2 br = new Vector2(c.x + r * 1.08f, c.y + r * 0.82f);
            mesh.AddTriangle(top, bl, br, fill, fill, fill);
            mesh.AddLine(top, bl, 2.8f, rim);
            mesh.AddLine(bl, br, 2.8f, rim);
            mesh.AddLine(br, top, 2.8f, rim);
            mesh.AddRectFilled(c.x - 2.2f, c.y - r * 0.42f, c.x + 2.2f, c.y + r * 0.22f, excl);
            mesh.AddDisc(new Vector2(c.x, c.y + r * 0.48f), 2.5f, excl, segments: 8);
        }

        void UpdateColaMarkRings(Simulation world)
        {
            if (worldHost == null)
                worldHost = new GameObject("PepsimanRaceWorldVisuals");

            staleIds.Clear();
            foreach (var kv in colaRingObjs)
            {
                var u = world.GetUnit(kv.Key);
                if (u == null || !u.IsAlive || u.IsHiddenFromMap || PepsimanColaMarkModifier.Of(u) == null)
                    staleIds.Add(kv.Key);
            }
            for (int i = 0; i < staleIds.Count; i++)
            {
                int id = staleIds[i];
                if (colaRingObjs.TryGetValue(id, out var rv))
                {
                    if (rv.Root != null) Object.Destroy(rv.Root);
                    if (rv.Mat != null) Object.Destroy(rv.Mat);
                }
                colaRingObjs.Remove(id);
            }

            float t = Time.time;
            var allUnits = world.Units;
            for (int i = 0; i < allUnits.Count; i++)
            {
                var u = allUnits[i];
                if (!u.IsAlive || u.IsHiddenFromMap || u.Kind != UnitKind.Hero) continue;
                var mark = PepsimanColaMarkModifier.Of(u);
                if (mark == null) continue;

                if (!colaRingObjs.TryGetValue(u.Id, out var rv) || rv.Root == null)
                {
                    var go = new GameObject($"ColaMarkRing_{u.Id}");
                    go.transform.SetParent(worldHost.transform, false);
                    var lr = go.AddComponent<LineRenderer>();
                    lr.useWorldSpace = false;
                    lr.loop = true;
                    lr.positionCount = 32;
                    lr.startWidth = 0.20f;
                    lr.endWidth = 0.20f;
                    lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                    var mat = new Material(shader) { color = new Color(1f, 0.14f, 0.18f, 0.92f) };
                    lr.sharedMaterial = mat;
                    rv = new ColaMarkRingVisual { Root = go, Ring = lr, Mat = mat };
                    colaRingObjs[u.Id] = rv;
                }

                Vector3 wp = WorldScale.ToWorld(u.Position);
                wp.y += 0.24f;
                rv.Root.transform.position = wp;
                float rad = 1.15f + 0.14f * Mathf.Sin(t * 11f);
                for (int k = 0; k < 32; k++)
                {
                    float a = k / 32f * Mathf.PI * 2f + t * 2.5f;
                    rv.Ring.SetPosition(k, new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad));
                }
                float alpha = 0.72f + 0.26f * (0.5f + 0.5f * Mathf.Sin(t * 12f));
                rv.Mat.color = new Color(1f, 0.14f, 0.18f, alpha);
            }
        }

        void UpdateGroundCans(PepsimanRaceState race)
        {
            if (worldHost == null)
                worldHost = new GameObject("PepsimanRaceWorldVisuals");

            staleIds.Clear();
            foreach (var kv in groundCanObjs)
            {
                bool found = false;
                for (int i = 0; i < race.GroundCans.Count; i++)
                    if (race.GroundCans[i].Id == kv.Key) { found = true; break; }
                if (!found) staleIds.Add(kv.Key);
            }
            for (int i = 0; i < staleIds.Count; i++)
            {
                int id = staleIds[i];
                if (groundCanObjs.TryGetValue(id, out var go) && go != null) Object.Destroy(go);
                groundCanObjs.Remove(id);
            }

            float t = Time.time;
            for (int i = 0; i < race.GroundCans.Count; i++)
            {
                var gc = race.GroundCans[i];
                if (!groundCanObjs.TryGetValue(gc.Id, out var go) || go == null)
                {
                    var prefab = gc.ItemId == ItemId.ColaCan
                        ? (cachedColaCanPrefab ??= Resources.Load<GameObject>(ColaCanModelPath))
                        : (cachedPepsiCanPrefab ??= Resources.Load<GameObject>(PepsiCanModelPath));
                    go = prefab != null ? Object.Instantiate(prefab, worldHost.transform) : GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    go.name = $"GroundCan_{gc.Id}";
                    go.transform.localScale = Vector3.one * 2.1f;
                    groundCanObjs[gc.Id] = go;
                }
                Vector3 wp = WorldScale.ToWorld(gc.Position);
                wp.y += 0.35f + 0.12f * Mathf.Sin(t * 4f + gc.Id);
                go.transform.position = wp;
                go.transform.rotation = Quaternion.Euler(14f, (t * 140f + gc.Id * 47f) % 360f, 0f);
            }
        }

        void UpdateFlyingCans(Simulation world)
        {
            if (worldHost == null)
                worldHost = new GameObject("PepsimanRaceWorldVisuals");

            var projs = world.Projectiles;
            staleIds.Clear();
            foreach (var kv in flyingCanObjs)
            {
                bool found = false;
                for (int i = 0; i < projs.Count; i++)
                {
                    var p = projs[i];
                    if (p.Id == kv.Key && (p.SourceItem == ItemId.PepsiCan || p.SourceItem == ItemId.ColaCan))
                    { found = true; break; }
                }
                if (!found) staleIds.Add(kv.Key);
            }
            for (int i = 0; i < staleIds.Count; i++)
            {
                int id = staleIds[i];
                if (flyingCanObjs.TryGetValue(id, out var fv))
                {
                    if (fv.Root != null) Object.Destroy(fv.Root);
                    if (fv.TrailMat != null) Object.Destroy(fv.TrailMat);
                }
                flyingCanObjs.Remove(id);
            }

            for (int i = 0; i < projs.Count; i++)
            {
                var p = projs[i];
                if (p.SourceItem != ItemId.PepsiCan && p.SourceItem != ItemId.ColaCan) continue;

                if (!flyingCanObjs.TryGetValue(p.Id, out var fv) || fv.Root == null)
                {
                    var rootGo = new GameObject($"FlyingCan_{p.Id}");
                    rootGo.transform.SetParent(worldHost.transform, false);

                    bool isCola = p.SourceItem == ItemId.ColaCan;
                    var prefab = isCola
                        ? (cachedColaCanPrefab ??= Resources.Load<GameObject>(ColaCanModelPath))
                        : (cachedPepsiCanPrefab ??= Resources.Load<GameObject>(PepsiCanModelPath));
                    var modelGo = prefab != null
                        ? Object.Instantiate(prefab, rootGo.transform)
                        : GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    modelGo.transform.localPosition = new Vector3(0f, -0.45f, 0f);
                    modelGo.transform.localScale = Vector3.one * 2.65f;

                    var trail = rootGo.AddComponent<TrailRenderer>();
                    trail.time = 0.24f;
                    trail.minVertexDistance = 0.08f;
                    trail.startWidth = 0.42f;
                    trail.endWidth = 0.04f;
                    trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                    Color trailCol = isCola ? new Color(1f, 0.22f, 0.25f, 0.92f) : new Color(0.18f, 0.78f, 1f, 0.92f);
                    var trailMat = new Material(shader) { color = trailCol };
                    trail.sharedMaterial = trailMat;
                    trail.startColor = trailCol;
                    trail.endColor = new Color(trailCol.r, trailCol.g, trailCol.b, 0f);

                    var tgt = world.GetUnit(p.TargetUnitId);
                    float initialDist = tgt != null ? System.Numerics.Vector2.Distance(p.Position, tgt.Position) : 500f;
                    fv = new FlyingCanVisual { Root = rootGo, TrailMat = trailMat, LaunchDist = Mathf.Max(160f, initialDist) };
                    flyingCanObjs[p.Id] = fv;
                }

                var target = world.GetUnit(p.TargetUnitId);
                float remDist = target != null ? System.Numerics.Vector2.Distance(p.Position, target.Position) : 0f;
                float totalDist = Mathf.Max(fv.LaunchDist, p.Traveled + remDist);
                float frac = totalDist > 1f ? Mathf.Clamp01(p.Traveled / totalDist) : 0.5f;
                float peakArc = Mathf.Clamp(totalDist * 0.0024f, 0.85f, 2.15f);
                float arcY = 1.18f + Mathf.Sin(frac * Mathf.PI) * peakArc;

                Vector3 wp = WorldScale.ToWorld(p.Position);
                wp.y += arcY;
                fv.Root.transform.position = wp;

                Vector3 fwd = new Vector3(p.Direction.X, 0f, p.Direction.Y);
                Quaternion baseRot = fwd.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(fwd) : Quaternion.identity;
                float spinT = p.Elapsed;
                fv.Root.transform.rotation = baseRot * Quaternion.Euler(spinT * 960f, spinT * 420f, spinT * 680f);
            }
        }

        void CleanupWorldObjects()
        {
            if (worldHost != null) { Object.Destroy(worldHost); worldHost = null; }
            foreach (var kv in flyingCanObjs)
                if (kv.Value.TrailMat != null) Object.Destroy(kv.Value.TrailMat);
            foreach (var kv in colaRingObjs)
                if (kv.Value.Mat != null) Object.Destroy(kv.Value.Mat);
            groundCanObjs.Clear();
            flyingCanObjs.Clear();
            colaRingObjs.Clear();
        }

        /// <summary>Static cue dispatcher invoked by <see cref="UnitViews"/> when <see cref="SimEventKind.PepsimanCue"/> arrives.</summary>
        internal static void OnPepsimanCue(UnitViews views, Unit unit, SimEvent ev, Unit ownUnit)
        {
            var cue = (PepsimanCueKind)ev.SecondaryId;
            Vector3 worldPos = WorldScale.ToWorld(ev.Position);
            switch (cue)
            {
                case PepsimanCueKind.BreachStart:
                    pendingBreachAlertFromCue = true;
                    SpawnTransientRing(worldPos, 5.4f, 0.75f, new Color(0.20f, 0.80f, 1f, 0.96f));
                    SpawnTransientRing(worldPos, 4.2f, 0.58f, new Color(1f, 0.18f, 0.22f, 0.96f));
                    SpawnFizzyBurst(worldPos + Vector3.up * 0.6f, new Color(0.20f, 0.80f, 1f, 0.98f), new Color(1f, 0.22f, 0.24f, 0.98f),
                        count: 58, minSpeed: 4.5f, maxSpeed: 12.0f, minSize: 0.35f, maxSize: 1.05f, lifetime: 0.72f, radius: 1.2f);
                    break;
                case PepsimanCueKind.VendingDispense:
                    Play3D(SfxCanOpen, worldPos, 0.9f);
                    break;
                case PepsimanCueKind.CanPickup:
                    Play3D(SfxCanPickup, worldPos, 0.9f);
                    break;
                case PepsimanCueKind.PepsiDrink:
                    Play3D(SfxCanPickup, worldPos, 1f);
                    Play3D(SfxShout, worldPos, 0.85f);
                    SpawnTransientRing(worldPos, 2.8f, 0.50f, new Color(0.18f, 0.82f, 1f, 0.95f));
                    SpawnFizzyBurst(worldPos + Vector3.up * 1.0f, new Color(0.20f, 0.82f, 1f, 0.95f), new Color(0.95f, 0.99f, 1f, 0.95f),
                        count: 26, minSpeed: 2.8f, maxSpeed: 6.5f, minSize: 0.24f, maxSize: 0.62f, lifetime: 0.45f, radius: 0.65f);
                    break;
                case PepsimanCueKind.ColaMark:
                    Play3D(SfxCanOpen, worldPos, 1f);
                    Play3D((ev.Tick & 1) == 0 ? SfxHurt1 : SfxHurt2, worldPos, 1f);
                    SpawnTransientRing(worldPos, 2.8f, 0.48f, new Color(1f, 0.16f, 0.20f, 0.98f));
                    SpawnFizzyBurst(worldPos + Vector3.up * 0.9f, new Color(0.98f, 0.16f, 0.18f, 0.98f), new Color(0.32f, 0.08f, 0.06f, 0.95f),
                        count: 30, minSpeed: 3.0f, maxSpeed: 7.5f, minSize: 0.26f, maxSize: 0.68f, lifetime: 0.48f, radius: 0.65f);
                    break;
                case PepsimanCueKind.AnomalyTackle:
                    Play3D(SfxShout, worldPos, 0.90f);
                    Play3D(SfxCanPickup, worldPos, 0.95f);
                    SpawnTransientRing(worldPos, 2.6f, 0.38f, new Color(1f, 0.48f, 0.18f, 0.98f));
                    SpawnFizzyBurst(worldPos + Vector3.up * 0.8f, new Color(1f, 0.36f, 0.18f, 1f), new Color(1f, 0.88f, 0.34f, 0.95f),
                        count: 32, minSpeed: 4.0f, maxSpeed: 9.8f, minSize: 0.28f, maxSize: 0.72f, lifetime: 0.45f, radius: 0.55f);
                    if (ownUnit != null && System.Numerics.Vector2.DistanceSquared(ownUnit.Position, ev.Position) <= 550f * 550f)
                        FollowCamera.Shake(20f, 0.20f);
                    break;
                case PepsimanCueKind.BigCanMount:
                    Play3D(SfxShoutStinger, worldPos, 1f);
                    SpawnTransientRing(worldPos, 3.6f, 0.5f, new Color(0.25f, 0.78f, 1f, 0.95f));
                    SpawnFizzyBurst(worldPos + Vector3.up * 0.9f, new Color(0.25f, 0.80f, 1f, 0.95f), new Color(0.95f, 0.98f, 1f, 0.95f),
                        count: 34, minSpeed: 3.5f, maxSpeed: 8.5f, minSize: 0.35f, maxSize: 0.85f, lifetime: 0.55f, radius: 0.9f);
                    if (ownUnit != null && unit != null && unit.Id == ownUnit.Id)
                        FollowCamera.Shake(22f, 0.22f);
                    break;
                case PepsimanCueKind.BigCanRunOver:
                    Play3D(SfxCanPickup, worldPos, 1f);
                    SpawnTransientRing(worldPos, 2.4f, 0.35f, new Color(1f, 0.85f, 0.25f, 0.95f));
                    SpawnFizzyBurst(worldPos + Vector3.up * 0.8f, new Color(0.35f, 0.88f, 1f, 1f), new Color(1f, 0.86f, 0.30f, 0.95f),
                        count: 28, minSpeed: 4.0f, maxSpeed: 9.5f, minSize: 0.28f, maxSize: 0.70f, lifetime: 0.45f, radius: 0.5f);
                    if (ownUnit != null && (unit == null || unit.OwnerUnitId == ownUnit.Id || System.Numerics.Vector2.DistanceSquared(ownUnit.Position, ev.Position) <= 500f * 500f))
                        FollowCamera.Shake(18f, 0.18f);
                    break;
                case PepsimanCueKind.BigCanExplode:
                    Play3D(SfxBigCanDetonate, worldPos, 1f);
                    Play3D(SfxShoutStinger, worldPos, 0.85f);
                    Play3D(SfxCanOpen, worldPos, 0.9f);
                    SpawnTransientRing(worldPos, BigPepsiCanVehicleModifier.ExplodeRadius * WorldScale.MetersPerUnit, 0.65f,
                        new Color(0.25f, 0.80f, 1f, 1f));
                    SpawnTransientRing(worldPos, BigPepsiCanVehicleModifier.ExplodeRadius * WorldScale.MetersPerUnit * 0.7f, 0.45f,
                        new Color(1f, 0.95f, 0.85f, 1f));
                    SpawnFizzyBurst(worldPos + Vector3.up * 1.1f, new Color(0.18f, 0.74f, 1f, 1f), new Color(1f, 0.96f, 0.92f, 1f),
                        count: 90, minSpeed: 5.5f, maxSpeed: 16.0f, minSize: 0.55f, maxSize: 1.55f, lifetime: 0.85f, radius: 1.4f);
                    SpawnFizzyBurst(worldPos + Vector3.up * 0.7f, new Color(1f, 0.32f, 0.26f, 0.95f), new Color(1f, 0.90f, 0.45f, 0.95f),
                        count: 42, minSpeed: 4.5f, maxSpeed: 12.5f, minSize: 0.45f, maxSize: 1.25f, lifetime: 0.65f, radius: 1.0f);
                    if (ownUnit != null && System.Numerics.Vector2.DistanceSquared(ownUnit.Position, ev.Position) <= 1600f * 1600f)
                        FollowCamera.Shake(42f, 0.38f);
                    break;
                case PepsimanCueKind.BigCanShrink:
                    Play3D(SfxBigCanShrink, worldPos, 1f);
                    SpawnTransientRing(worldPos, 2.2f, 0.32f, new Color(0.32f, 0.88f, 1f, 0.95f));
                    SpawnFizzyBurst(worldPos + Vector3.up * 0.75f, new Color(0.32f, 0.88f, 1f, 0.95f), new Color(0.92f, 0.98f, 1f, 0.95f),
                        count: 24, minSpeed: 2.5f, maxSpeed: 6.5f, minSize: 0.24f, maxSize: 0.58f, lifetime: 0.38f, radius: 0.75f);
                    break;
                case PepsimanCueKind.BigCanGrow:
                    Play3D(SfxBigCanGrow, worldPos, 1f);
                    SpawnTransientRing(worldPos, 3.4f, 0.40f, new Color(1f, 0.82f, 0.28f, 0.95f));
                    SpawnFizzyBurst(worldPos + Vector3.up * 0.95f, new Color(0.24f, 0.78f, 1f, 0.95f), new Color(1f, 0.84f, 0.32f, 0.95f),
                        count: 34, minSpeed: 3.5f, maxSpeed: 8.5f, minSize: 0.32f, maxSize: 0.78f, lifetime: 0.48f, radius: 0.95f);
                    if (ownUnit != null && unit != null && unit.OwnerUnitId == ownUnit.Id)
                        FollowCamera.Shake(16f, 0.16f);
                    break;
                case PepsimanCueKind.CanDrop:
                    Play3D(SfxCanOpen, worldPos, 0.95f);
                    SpawnTransientRing(worldPos, 1.8f, 0.35f, new Color(1f, 0.78f, 0.22f, 0.95f));
                    SpawnFizzyBurst(worldPos + Vector3.up * 0.6f, new Color(1f, 0.80f, 0.24f, 0.95f), new Color(0.95f, 0.98f, 1f, 0.95f),
                        count: 16, minSpeed: 2.2f, maxSpeed: 5.5f, minSize: 0.20f, maxSize: 0.45f, lifetime: 0.35f, radius: 0.45f);
                    break;
            }
        }

        static readonly List<ShockwaveRing> GlobalRings = new List<ShockwaveRing>(8);
        static Material sharedBurstMat;

        static void SpawnFizzyBurst(Vector3 worldPos, Color colorA, Color colorB,
            int count, float minSpeed, float maxSpeed, float minSize, float maxSize, float lifetime, float radius)
        {
            var go = new GameObject("PepsimanFizzyBurst");
            go.transform.position = worldPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.duration = lifetime;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.65f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.gravityModifier = 0.85f;
            main.maxParticles = count + 4;
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(colorA, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.85f, 1f, 0.15f));

            if (sharedBurstMat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Particles/Standard Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Sprites/Default");
                sharedBurstMat = BigPepsiCanView.CreateParticleMaterial(shader, BigPepsiCanView.GetSoftDiscTexture(), additive: true, Color.white);
            }
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = sharedBurstMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            Object.Destroy(go, lifetime + 0.35f);
        }

        internal static void SpawnTransientRing(Vector3 worldPos, float maxRadius, float duration, Color color)
        {
            var go = new GameObject("PepsimanShockwave");
            go.transform.position = worldPos + Vector3.up * 0.22f;
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 40;
            lr.startWidth = 0.28f;
            lr.endWidth = 0.28f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { color = color };
            lr.sharedMaterial = mat;
            GlobalRings.Add(new ShockwaveRing { Obj = go, Line = lr, Mat = mat, MaxRadius = maxRadius, Age = 0f, Duration = duration });
        }

        void StepShockwaves(float dt)
        {
            for (int i = GlobalRings.Count - 1; i >= 0; i--)
            {
                var r = GlobalRings[i];
                r.Age += dt;
                if (r.Age >= r.Duration || r.Obj == null)
                {
                    if (r.Obj != null) Object.Destroy(r.Obj);
                    if (r.Mat != null) Object.Destroy(r.Mat);
                    GlobalRings.RemoveAt(i);
                    continue;
                }
                float t = r.Age / r.Duration;
                float rad = Mathf.Lerp(0.35f, r.MaxRadius, 1f - (1f - t) * (1f - t));
                for (int k = 0; k < 40; k++)
                {
                    float a = k / 40f * Mathf.PI * 2f;
                    r.Line.SetPosition(k, new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad));
                }
                var c = r.Mat.color;
                c.a = 1f - t;
                r.Mat.color = c;
                r.Line.startWidth = Mathf.Lerp(0.32f, 0.05f, t);
                r.Line.endWidth = r.Line.startWidth;
                GlobalRings[i] = r;
            }
        }

        static AudioClip LoadClip(string path)
        {
            if (ClipCache.TryGetValue(path, out var clip)) return clip;
            clip = Resources.Load<AudioClip>(path);
            ClipCache[path] = clip;
            return clip;
        }

        internal static void Play2D(string path, float vol)
        {
            var clip = LoadClip(path);
            if (clip == null) return;
            var go = new GameObject("PepsimanCue2D");
            var src = go.AddComponent<AudioSource>();
            src.spatialBlend = 0f;
            src.volume = vol * GameSettings.Current.SfxVolume;
            src.PlayOneShot(clip);
            Object.Destroy(go, clip.length + 0.15f);
        }

        internal static void Play3D(string path, Vector3 worldPos, float vol)
        {
            var clip = LoadClip(path);
            if (clip == null) return;
            var go = new GameObject("PepsimanCue3D");
            go.transform.position = worldPos;
            var src = UnitViews.AddAudioSource(go, spatial: true, minDist: 10f, maxDist: 55f, priority: 64);
            src.volume = vol * GameSettings.Current.SfxVolume;
            src.PlayOneShot(clip);
            Object.Destroy(go, clip.length + 0.15f);
        }

        public void Dispose()
        {
            CleanupWorldObjects();
            for (int i = 0; i < GlobalRings.Count; i++)
            {
                if (GlobalRings[i].Obj != null) Object.Destroy(GlobalRings[i].Obj);
                if (GlobalRings[i].Mat != null) Object.Destroy(GlobalRings[i].Mat);
            }
            GlobalRings.Clear();
        }
    }
}
