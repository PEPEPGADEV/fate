using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// World visuals (route guide lines, dropped spinning Pepsi/Cola ground cans, burst explosion/hit FX &amp; SFX)
    /// plus UI Toolkit overlays:
    /// - Top race card with animated running-Pepsiman progress tracks;
    /// - Lobotomy Corporation style containment-breach alert on race start ("PEPSI MAN HAS BREACHED THE CONTAINMENT");
    /// - Bottom Big Pepsi Can vehicle status strip.
    /// </summary>
    public sealed class PepsimanRaceOverlayView
    {
        const string PepsiCanModelPath = "Events/Pepsiman/PepsiCan/pepsi_can";
        const string ColaCanModelPath = "Events/Pepsiman/PepsiCan/cola_can";
        const string BlueRunSheetPath = "Hud/pepsiman_run_blue";
        const string RedRunSheetPath = "Hud/pepsiman_run_red";

        const string SfxCanPickup = "Audio/Events/Pepsiman/Sfx/pepsiman_can_pickup";
        const string SfxCanOpen = "Audio/Events/Pepsiman/Sfx/pepsiman_can_open";
        const string SfxShout = "Audio/Events/Pepsiman/Sfx/pepsiman_shout";
        const string SfxShoutStinger = "Audio/Events/Pepsiman/Sfx/pepsiman_shout_stinger";
        const string SfxBreachAlarm = "Audio/Events/Pepsiman/Sfx/pepsiman_breach_alarm";
        const string SfxJingle = "Audio/Events/Pepsiman/Sfx/pepsiman_jingle";
        const string SfxHurt1 = "Audio/Events/Pepsiman/Sfx/pepsiman_hurt_1";
        const string SfxHurt2 = "Audio/Events/Pepsiman/Sfx/pepsiman_hurt_2";
        const string SfxBigCanDetonate = "Audio/Events/Pepsiman/Sfx/pepsiman_bigcan_q_detonate";
        const string SfxBigCanShrink = "Audio/Events/Pepsiman/Sfx/pepsiman_bigcan_w_shrink";
        const string SfxBigCanGrow = "Audio/Events/Pepsiman/Sfx/pepsiman_bigcan_e_grow";
        const string MusicClear = "Audio/Events/Pepsiman/Music/pepsiman_ps1_stage_clear";
        const string MusicGameOver = "Audio/Events/Pepsiman/Music/pepsiman_ps1_gameover";

        const float BreachTotalDuration = 4.4f;
        const float BreachOpenDuration = 0.22f;
        const float BreachCloseDuration = 0.30f;

        static GameObject cachedPepsiCanPrefab;
        static GameObject cachedColaCanPrefab;
        static readonly Dictionary<string, AudioClip> ClipCache = new Dictionary<string, AudioClip>(12);
        static bool pendingBreachAlertFromCue;

        // HUD top race panel with animated running-Pepsiman tracks
        readonly VisualElement raceCard;
        readonly Label raceTitle;
        readonly Label raceStatus;
        readonly PepsimanTrackBar blueTrack;
        readonly PepsimanTrackBar redTrack;
        readonly Label bluePctLabel;
        readonly Label redPctLabel;
        readonly Label personalThrownLabel;

        // Lobotomy Corporation style breach alert overlay
        readonly VisualElement breachVignette;
        readonly VisualElement breachBanner;
        readonly VisualElement breachBackdrop;
        readonly Label breachHeadline;
        readonly Label breachSubline;
        readonly HudMeshBuilder vignetteMesh = new HudMeshBuilder(64, 192);
        readonly HudMeshBuilder breachMesh = new HudMeshBuilder(512, 1536);
        float breachAge = -1f;
        bool breachShownThisRace;
        bool prevRaceRunning;

        // HUD bottom Big Pepsi Can banner
        readonly VisualElement bigCanCard;
        readonly Label bigCanStatsLabel;

        // Cinematic victory cutscene letterbox & winner headline ("cartoon finish")
        readonly VisualElement victoryTopBar;
        readonly VisualElement victoryBottomBar;
        readonly Label victoryEyebrow;
        readonly Label victoryHeadline;
        readonly Label victorySubline;
        float victoryShowElapsed;
        bool victoryWasActive;

        // World route lines, ground cans & flying spinning can projectiles
        GameObject worldHost;
        LineRenderer routeLine0;
        LineRenderer routeLine1;
        Material routeMat0;
        Material routeMat1;
        bool routesRendered;
        readonly Dictionary<int, GameObject> groundCanObjs = new Dictionary<int, GameObject>(16);
        readonly Dictionary<int, FlyingCanVisual> flyingCanObjs = new Dictionary<int, FlyingCanVisual>(16);
        readonly List<int> staleCanIds = new List<int>(16);

        struct FlyingCanVisual
        {
            public GameObject Root;
            public Material TrailMat;
            public float LaunchDist;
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
            // 1. Top-center Pepsiman Race progress panel with running-Pepsiman bars
            raceCard = new VisualElement { name = "pepsiman-race-hud", pickingMode = PickingMode.Ignore };
            raceCard.style.position = Position.Absolute;
            raceCard.style.top = 64;
            raceCard.style.left = Length.Percent(50);
            raceCard.style.marginLeft = -215;
            raceCard.style.width = 430;
            raceCard.style.paddingLeft = 10;
            raceCard.style.paddingRight = 10;
            raceCard.style.paddingTop = 5;
            raceCard.style.paddingBottom = 4;
            raceCard.style.backgroundColor = new Color(0.04f, 0.06f, 0.11f, 0.90f);
            raceCard.style.borderTopWidth = 2;
            raceCard.style.borderBottomWidth = 2;
            raceCard.style.borderLeftWidth = 2;
            raceCard.style.borderRightWidth = 2;
            var borderBlue = new Color(0.24f, 0.70f, 1f, 0.85f);
            raceCard.style.borderTopColor = borderBlue;
            raceCard.style.borderBottomColor = borderBlue;
            raceCard.style.borderLeftColor = borderBlue;
            raceCard.style.borderRightColor = borderBlue;
            raceCard.style.borderTopLeftRadius = 8;
            raceCard.style.borderTopRightRadius = 8;
            raceCard.style.borderBottomLeftRadius = 8;
            raceCard.style.borderBottomRightRadius = 8;
            raceCard.style.display = DisplayStyle.None;

            var headerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.justifyContent = Justify.SpaceBetween;
            headerRow.style.marginBottom = 3;

            raceTitle = new Label("ЗАБЕГ ПЕПСИМЕНОВ");
            raceTitle.style.color = new Color(0.45f, 0.86f, 1f, 1f);
            raceTitle.style.fontSize = 12;
            raceTitle.style.unityFontStyleAndWeight = FontStyle.Bold;

            raceStatus = new Label("");
            raceStatus.style.color = new Color(1f, 0.86f, 0.35f, 1f);
            raceStatus.style.fontSize = 11;
            raceStatus.style.unityFontStyleAndWeight = FontStyle.Bold;

            headerRow.Add(raceTitle);
            headerRow.Add(raceStatus);
            raceCard.Add(headerRow);

            raceCard.Add(BuildRunnerRow("СИНИЕ", BlueRunSheetPath, new Color(0.18f, 0.68f, 1f, 1f), out blueTrack, out bluePctLabel));
            raceCard.Add(BuildRunnerRow("КРАСНЫЕ", RedRunSheetPath, new Color(0.96f, 0.26f, 0.30f, 1f), out redTrack, out redPctLabel));

            personalThrownLabel = new Label("ВАШИ БРОСКИ БАНОК: 0");
            personalThrownLabel.style.color = new Color(0.76f, 0.84f, 0.94f, 0.92f);
            personalThrownLabel.style.fontSize = 10;
            personalThrownLabel.style.marginTop = 1;
            personalThrownLabel.style.unityTextAlign = TextAnchor.MiddleRight;
            raceCard.Add(personalThrownLabel);
            root.Add(raceCard);

            // 2. Lobotomy Corporation style containment breach overlay (non-blocking)
            breachVignette = new VisualElement { name = "pepsiman-breach-vignette", pickingMode = PickingMode.Ignore };
            breachVignette.style.position = Position.Absolute;
            breachVignette.style.left = 0;
            breachVignette.style.right = 0;
            breachVignette.style.top = 0;
            breachVignette.style.bottom = 0;
            breachVignette.style.display = DisplayStyle.None;
            breachVignette.generateVisualContent += DrawBreachVignette;
            root.Add(breachVignette);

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

            breachSubline = new Label("CODE: O-01-PEPSI   |   RISK LEVEL: HE   |   PROTOCOL: SECOND TRUMPET   |   ALL EMPLOYEES: INTERCEPT OR ESCORT")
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
            root.Add(breachBanner);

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
            root.Add(bigCanCard);

            // 4. Cinematic victory cutscene letterbox bars + big cartoon winner title
            victoryTopBar = new VisualElement { name = "pepsiman-victory-top", pickingMode = PickingMode.Ignore };
            victoryTopBar.style.position = Position.Absolute;
            victoryTopBar.style.left = 0;
            victoryTopBar.style.right = 0;
            victoryTopBar.style.top = 0;
            victoryTopBar.style.height = 104;
            victoryTopBar.style.backgroundColor = new Color(0.02f, 0.03f, 0.06f, 0.94f);
            victoryTopBar.style.borderBottomWidth = 3;
            victoryTopBar.style.justifyContent = Justify.Center;
            victoryTopBar.style.alignItems = Align.Center;
            victoryTopBar.style.display = DisplayStyle.None;

            victoryEyebrow = new Label("★  ФИНИШ ЗАБЕГА ПЕПСИМЕНОВ  ★") { pickingMode = PickingMode.Ignore };
            victoryEyebrow.style.fontSize = 12;
            victoryEyebrow.style.unityFontStyleAndWeight = FontStyle.Bold;
            victoryEyebrow.style.letterSpacing = 2.6f;
            victoryEyebrow.style.color = new Color(1f, 0.85f, 0.30f, 1f);
            victoryEyebrow.style.marginBottom = 2;

            victoryHeadline = new Label("ПОБЕДА СИНЕГО ПЕПСИМЕНА!") { pickingMode = PickingMode.Ignore };
            victoryHeadline.style.fontSize = 34;
            victoryHeadline.style.unityFontStyleAndWeight = FontStyle.Bold;
            victoryHeadline.style.letterSpacing = 2.2f;
            victoryHeadline.style.color = Color.white;
            victoryHeadline.style.unityTextAlign = TextAnchor.MiddleCenter;

            victoryTopBar.Add(victoryEyebrow);
            victoryTopBar.Add(victoryHeadline);
            root.Add(victoryTopBar);

            victoryBottomBar = new VisualElement { name = "pepsiman-victory-bottom", pickingMode = PickingMode.Ignore };
            victoryBottomBar.style.position = Position.Absolute;
            victoryBottomBar.style.left = 0;
            victoryBottomBar.style.right = 0;
            victoryBottomBar.style.bottom = 0;
            victoryBottomBar.style.height = 68;
            victoryBottomBar.style.backgroundColor = new Color(0.02f, 0.03f, 0.06f, 0.94f);
            victoryBottomBar.style.borderTopWidth = 3;
            victoryBottomBar.style.justifyContent = Justify.Center;
            victoryBottomBar.style.alignItems = Align.Center;
            victoryBottomBar.style.display = DisplayStyle.None;

            victorySubline = new Label("") { pickingMode = PickingMode.Ignore };
            victorySubline.style.fontSize = 14;
            victorySubline.style.unityFontStyleAndWeight = FontStyle.Bold;
            victorySubline.style.letterSpacing = 1.4f;
            victorySubline.style.color = new Color(0.88f, 0.94f, 1f, 0.96f);
            victorySubline.style.unityTextAlign = TextAnchor.MiddleCenter;
            victoryBottomBar.Add(victorySubline);
            root.Add(victoryBottomBar);
        }

        static VisualElement BuildRunnerRow(string label, string sheetResourcePath, Color mainCol, out PepsimanTrackBar trackBar, out Label pctEl)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 2;

            var nameLbl = new Label(label);
            nameLbl.style.width = 62;
            nameLbl.style.fontSize = 11;
            nameLbl.style.color = mainCol;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;

            trackBar = new PepsimanTrackBar(sheetResourcePath, mainCol);
            trackBar.style.flexGrow = 1;
            trackBar.style.height = 38;
            trackBar.style.overflow = Overflow.Visible;

            pctEl = new Label("0%");
            pctEl.style.width = 52;
            pctEl.style.fontSize = 11;
            pctEl.style.color = Color.white;
            pctEl.style.unityFontStyleAndWeight = FontStyle.Bold;
            pctEl.style.unityTextAlign = TextAnchor.MiddleRight;

            row.Add(nameLbl);
            row.Add(trackBar);
            row.Add(pctEl);
            return row;
        }

        public void Update(Simulation world, Unit own, bool suppressHud)
        {
            float dt = Time.deltaTime;
            StepShockwaves(dt);

            if (world == null)
            {
                raceCard.style.display = DisplayStyle.None;
                bigCanCard.style.display = DisplayStyle.None;
                HideVictoryCutsceneBanner();
                HideBreachAlert();
                prevRaceRunning = false;
                breachShownThisRace = false;
                pendingBreachAlertFromCue = false;
                CleanupWorldObjects();
                return;
            }

            var race = world.Rounds.PepsimanRace;
            bool raceActive = world.Rounds.Enabled && race.IsActive;
            if (!raceActive)
            {
                raceCard.style.display = DisplayStyle.None;
                HideVictoryCutsceneBanner();
                prevRaceRunning = false;
                breachShownThisRace = false;
                pendingBreachAlertFromCue = false;
                CleanupWorldObjects();
            }
            else
            {
                race.EnsureRoutes(world.Nav);
                UpdateRouteLines(race, own);
                UpdateGroundCans(race);
                UpdateFlyingCans(world);

                if (race.IsVictoryCelebration)
                {
                    raceCard.style.display = DisplayStyle.None;
                    HideBreachAlert();
                    UpdateVictoryCutsceneBanner(race, Time.unscaledDeltaTime);
                }
                else
                {
                    HideVictoryCutsceneBanner();
                    if (!race.HasStartedRunning)
                    {
                        breachShownThisRace = false;
                    }
                    else if (!breachShownThisRace && (!prevRaceRunning || pendingBreachAlertFromCue))
                    {
                        breachShownThisRace = true;
                        pendingBreachAlertFromCue = false;
                        TriggerBreachAlert();
                    }
                    prevRaceRunning = race.HasStartedRunning;

                    raceCard.style.display = suppressHud ? DisplayStyle.None : DisplayStyle.Flex;
                    if (!suppressHud)
                    {
                        raceStatus.text = !race.HasStartedRunning
                            ? $"СТАРТ ЧЕРЕЗ {Mathf.CeilToInt(race.StartDelayRemaining)} С"
                            : race.WipeFastForwardActive
                                ? "×3 УСКОРЕНИЕ (ВАЙП)"
                                : $"ГОНКА · {Mathf.FloorToInt(race.ElapsedRaceSeconds)} С";

                        float r0 = race.ProgressRatio(0);
                        float r1 = race.ProgressRatio(1);
                        blueTrack.SetState(r0, race.HasStartedRunning, race.EffectiveSpeedOf(0),
                            race.PepsiRemaining0 > 0.01f, race.ColaRemaining0 > 0.01f, race.WipeFastForwardActive, dt);
                        redTrack.SetState(r1, race.HasStartedRunning, race.EffectiveSpeedOf(1),
                            race.PepsiRemaining1 > 0.01f, race.ColaRemaining1 > 0.01f, race.WipeFastForwardActive, dt);

                        bluePctLabel.text = FormatRunnerLabel(r0 * 100f, race.PepsiRemaining0, race.ColaRemaining0);
                        redPctLabel.text = FormatRunnerLabel(r1 * 100f, race.PepsiRemaining1, race.ColaRemaining1);

                        int thrown = own != null ? race.GetCansThrown(own.Id) : 0;
                        personalThrownLabel.text = $"ВАШИ БРОСКИ БАНОК: {thrown}";
                    }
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

        void UpdateVictoryCutsceneBanner(PepsimanRaceState race, float dt)
        {
            if (!victoryWasActive)
            {
                victoryWasActive = true;
                victoryShowElapsed = 0f;
            }
            else
            {
                victoryShowElapsed += dt;
            }

            bool blueWon = race.VictoryTeam == 0;
            Color accent = blueWon ? new Color(0.20f, 0.72f, 1f, 1f) : new Color(0.98f, 0.24f, 0.28f, 1f);
            victoryTopBar.style.display = DisplayStyle.Flex;
            victoryBottomBar.style.display = DisplayStyle.Flex;
            victoryTopBar.style.borderBottomColor = accent;
            victoryBottomBar.style.borderTopColor = accent;

            float slideIn = EaseOutCubic(Mathf.Clamp01(victoryShowElapsed / 0.28f));
            float fadeOut = race.VictoryRemaining < 0.30f ? Mathf.Clamp01(race.VictoryRemaining / 0.30f) : 1f;
            float env = slideIn * fadeOut;

            victoryTopBar.style.height = Mathf.Lerp(4f, 104f, env);
            victoryBottomBar.style.height = Mathf.Lerp(4f, 68f, env);
            victoryTopBar.style.opacity = env;
            victoryBottomBar.style.opacity = env;

            victoryHeadline.text = blueWon ? "ПОБЕДА СИНЕГО ПЕПСИМЕНА!" : "ПОБЕДА КРАСНОГО ПЕПСИМЕНА!";
            victoryHeadline.style.textShadow = new TextShadow
            {
                offset = Vector2.zero,
                blurRadius = 12f,
                color = accent,
            };
            victorySubline.text = blueWon
                ? "СИНИЕ ВЫИГРЫВАЮТ РАУНД  ·  ЛУЧШИЙ БРОСАТЕЛЬ ПОЛУЧАЕТ «БОЛЬШУЮ БАНКУ ПЕПСИ»"
                : "КРАСНЫЕ ВЫИГРЫВАЮТ РАУНД  ·  ЛУЧШИЙ БРОСАТЕЛЬ ПОЛУЧАЕТ «БОЛЬШУЮ БАНКУ ПЕПСИ»";
        }

        void HideVictoryCutsceneBanner()
        {
            victoryWasActive = false;
            victoryShowElapsed = 0f;
            victoryTopBar.style.display = DisplayStyle.None;
            victoryBottomBar.style.display = DisplayStyle.None;
        }

        void TriggerBreachAlert()
        {
            breachAge = 0f;
            breachVignette.style.display = DisplayStyle.Flex;
            breachBanner.style.display = DisplayStyle.Flex;
            breachVignette.MarkDirtyRepaint();
            breachBackdrop.MarkDirtyRepaint();
            Play2D(SfxBreachAlarm, 0.95f);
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

            // Subtle emergency CRT glitch micro-jitter on the headline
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
            // Top gradient bar
            vignetteMesh.AddQuad(new Vector2(0, 0), new Vector2(rect.width, 0), new Vector2(rect.width, bh), new Vector2(0, bh), edge, edge, clear, clear);
            // Bottom gradient bar
            vignetteMesh.AddQuad(new Vector2(0, rect.height - bh), new Vector2(rect.width, rect.height - bh), new Vector2(rect.width, rect.height), new Vector2(0, rect.height), clear, clear, edge, edge);
            // Left gradient bar
            vignetteMesh.AddQuad(new Vector2(0, 0), new Vector2(bw, 0), new Vector2(bw, rect.height), new Vector2(0, rect.height), edge, clear, clear, edge);
            // Right gradient bar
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

            // Main dark crimson-black industrial body
            Color bgDark = new Color(0.06f, 0.01f, 0.02f, 0.93f);
            Color bgMid = new Color(0.18f + 0.08f * pulse, 0.02f, 0.04f, 0.95f);
            breachMesh.AddQuad(new Vector2(0, 0), new Vector2(w * 0.5f, 0), new Vector2(w * 0.5f, h), new Vector2(0, h), bgDark, bgMid, bgMid, bgDark);
            breachMesh.AddQuad(new Vector2(w * 0.5f, 0), new Vector2(w, 0), new Vector2(w, h), new Vector2(w * 0.5f, h), bgMid, bgDark, bgDark, bgMid);

            // Top & bottom animated Lobotomy Corp diagonal hazard stripes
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
                // Top tape (scrolling right)
                breachMesh.AddQuad(
                    new Vector2(x, 0f), new Vector2(x + barW, 0f),
                    new Vector2(x + barW - stripeH, stripeH), new Vector2(x - stripeH, stripeH),
                    hazardRed, hazardRed, hazardGold, hazardGold);
                // Bottom tape (scrolling left)
                float bx = w - x;
                breachMesh.AddQuad(
                    new Vector2(bx, h - stripeH), new Vector2(bx + barW, h - stripeH),
                    new Vector2(bx + barW + stripeH, h), new Vector2(bx + stripeH, h),
                    hazardGold, hazardGold, hazardRed, hazardRed);
            }

            // Crisp glowing red separator borders
            Color neonRed = new Color(1f, 0.16f, 0.20f, 0.75f + 0.25f * pulse);
            breachMesh.AddRectFilled(0f, stripeH, w, stripeH + 2.2f, neonRed);
            breachMesh.AddRectFilled(0f, h - stripeH - 2.2f, w, h - stripeH, neonRed);

            // Subtle CRT scanlines across the banner body
            Color scan = new Color(0f, 0f, 0f, 0.22f);
            for (float sy = stripeH + 4f; sy < h - stripeH - 3f; sy += 4f)
                breachMesh.AddRectFilled(0f, sy, w, sy + 1.2f, scan);

            // Left & right Lobotomy Corp warning triangles + ALEPH crimson diamonds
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
            // Exclamation mark inside triangle
            mesh.AddRectFilled(c.x - 2.2f, c.y - r * 0.42f, c.x + 2.2f, c.y + r * 0.22f, excl);
            mesh.AddDisc(new Vector2(c.x, c.y + r * 0.48f), 2.5f, excl, segments: 8);
        }

        static string FormatRunnerLabel(float pct, float pepsi, float cola)
        {
            string tag = pepsi > 0.01f && cola <= 0.01f ? " ▲"
                : cola > 0.01f && pepsi <= 0.01f ? " ▼"
                : "";
            return $"{pct:0}%{tag}";
        }

        void UpdateRouteLines(PepsimanRaceState race, Unit own)
        {
            if (worldHost == null)
                worldHost = new GameObject("PepsimanRaceWorldVisuals");

            if (!routesRendered)
            {
                routeLine0 = CreateRouteLine("PepsimanRoute0", race.GetRoute(0), new Color(0.18f, 0.66f, 1f, 0.65f), out routeMat0);
                routeLine1 = CreateRouteLine("PepsimanRoute1", race.GetRoute(1), new Color(0.96f, 0.28f, 0.28f, 0.65f), out routeMat1);
                routesRendered = true;
            }
        }

        LineRenderer CreateRouteLine(string name, IReadOnlyList<System.Numerics.Vector2> pts, Color color, out Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(worldHost.transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.startWidth = 0.22f;
            lr.endWidth = 0.22f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            mat = new Material(shader) { color = color };
            lr.sharedMaterial = mat;
            lr.positionCount = pts.Count;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 wp = WorldScale.ToWorld(pts[i]);
                wp.y += 0.16f;
                lr.SetPosition(i, wp);
            }
            return lr;
        }

        void UpdateGroundCans(PepsimanRaceState race)
        {
            if (worldHost == null)
                worldHost = new GameObject("PepsimanRaceWorldVisuals");

            staleCanIds.Clear();
            foreach (var kv in groundCanObjs)
            {
                bool found = false;
                for (int i = 0; i < race.GroundCans.Count; i++)
                    if (race.GroundCans[i].Id == kv.Key) { found = true; break; }
                if (!found) staleCanIds.Add(kv.Key);
            }
            for (int i = 0; i < staleCanIds.Count; i++)
            {
                int id = staleCanIds[i];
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
            staleCanIds.Clear();
            foreach (var kv in flyingCanObjs)
            {
                bool found = false;
                for (int i = 0; i < projs.Count; i++)
                {
                    var p = projs[i];
                    if (p.Id == kv.Key && (p.SourceItem == ItemId.PepsiCan || p.SourceItem == ItemId.ColaCan))
                    { found = true; break; }
                }
                if (!found) staleCanIds.Add(kv.Key);
            }
            for (int i = 0; i < staleCanIds.Count; i++)
            {
                int id = staleCanIds[i];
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

                // Parabolic arc height + energetic multi-axis spinning tumble in flight!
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
            if (routeMat0 != null) { Object.Destroy(routeMat0); routeMat0 = null; }
            if (routeMat1 != null) { Object.Destroy(routeMat1); routeMat1 = null; }
            foreach (var kv in flyingCanObjs)
                if (kv.Value.TrailMat != null) Object.Destroy(kv.Value.TrailMat);
            routeLine0 = routeLine1 = null;
            routesRendered = false;
            groundCanObjs.Clear();
            flyingCanObjs.Clear();
        }

        /// <summary>Static cue dispatcher invoked by <see cref="UnitViews"/> when <see cref="SimEventKind.PepsimanCue"/> arrives.</summary>
        internal static void OnPepsimanCue(UnitViews views, Unit unit, SimEvent ev, Unit ownUnit)
        {
            var cue = (PepsimanCueKind)ev.SecondaryId;
            Vector3 worldPos = WorldScale.ToWorld(ev.Position);
            switch (cue)
            {
                case PepsimanCueKind.RaceStart:
                    pendingBreachAlertFromCue = true;
                    break;
                case PepsimanCueKind.VendingDispense:
                    Play3D(SfxCanOpen, worldPos, 0.9f);
                    break;
                case PepsimanCueKind.CanPickup:
                    Play3D(SfxCanPickup, worldPos, 0.9f);
                    break;
                case PepsimanCueKind.PepsiHit:
                    Play3D(SfxCanPickup, worldPos, 1f);
                    Play3D(SfxShout, worldPos, 0.85f);
                    SpawnTransientRing(worldPos, 2.2f, 0.45f, new Color(0.18f, 0.72f, 1f, 0.95f));
                    break;
                case PepsimanCueKind.ColaHit:
                    Play3D(SfxCanOpen, worldPos, 1f);
                    Play3D((ev.Tick & 1) == 0 ? SfxHurt1 : SfxHurt2, worldPos, 0.95f);
                    SpawnTransientRing(worldPos, 2.2f, 0.45f, new Color(0.98f, 0.22f, 0.24f, 0.95f));
                    break;
                case PepsimanCueKind.WipeFastForward:
                    Play2D(SfxJingle, 0.8f);
                    break;
                case PepsimanCueKind.RaceWin:
                {
                    bool ownWon = ownUnit != null && unit != null && unit.Team == ownUnit.Team;
                    Play2D(ownWon ? MusicClear : MusicGameOver, 0.42f);
                    break;
                }
                case PepsimanCueKind.RaceDraw:
                    Play2D(SfxJingle, 0.85f);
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

        static void Play3D(string path, Vector3 worldPos, float vol)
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

        /// <summary>
        /// Custom UI Toolkit progress track featuring a sleek glowing lane, checkered finish ribbon,
        /// speedlines on boost, and a 3D-rendered 8-frame running Pepsiman sprite advancing in real time.
        /// </summary>
        sealed class PepsimanTrackBar : VisualElement
        {
            const int FrameCount = 8;
            static readonly Dictionary<string, Sprite[]> SpriteCache = new Dictionary<string, Sprite[]>(2);

            readonly string sheetPath;
            readonly Color mainColor;
            readonly HudMeshBuilder mesh = new HudMeshBuilder(256, 768);
            readonly VisualElement runnerSpriteEl;

            Sprite[] frames;
            bool spritesLoaded;
            int lastFrameIndex = -1;
            float progress;
            bool running;
            bool boosted;
            bool slowed;
            bool fastForward;
            float runPhase;

            public PepsimanTrackBar(string sheetPath, Color mainColor)
            {
                this.sheetPath = sheetPath;
                this.mainColor = mainColor;
                pickingMode = PickingMode.Ignore;
                generateVisualContent += OnGenerate;

                runnerSpriteEl = new VisualElement { pickingMode = PickingMode.Ignore };
                runnerSpriteEl.style.position = Position.Absolute;
                runnerSpriteEl.style.width = 40;
                runnerSpriteEl.style.height = 40;
                runnerSpriteEl.style.top = -2;
                runnerSpriteEl.style.left = 0;
                runnerSpriteEl.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                Add(runnerSpriteEl);
            }

            void EnsureSprites()
            {
                if (spritesLoaded) return;
                spritesLoaded = true;
                if (SpriteCache.TryGetValue(sheetPath, out var cached) && cached != null && cached.Length == FrameCount && cached[0] != null)
                {
                    frames = cached;
                    return;
                }
                var tex = Resources.Load<Texture2D>(sheetPath);
                if (tex == null || tex.width < FrameCount || tex.height < 8) return;
                tex.filterMode = FilterMode.Bilinear;
                int fw = tex.width / FrameCount;
                int fh = tex.height;
                frames = new Sprite[FrameCount];
                for (int i = 0; i < FrameCount; i++)
                {
                    frames[i] = Sprite.Create(
                        tex,
                        new Rect(i * fw, 0, fw, fh),
                        new Vector2(0.5f, 0.5f),
                        100f);
                }
                SpriteCache[sheetPath] = frames;
            }

            public void SetState(float progress01, bool isRunning, float liveSpeed, bool isBoosted, bool isSlowed, bool isFastForward, float dt)
            {
                EnsureSprites();
                progress = Mathf.Clamp01(progress01);
                running = isRunning;
                boosted = isBoosted;
                slowed = isSlowed;
                fastForward = isFastForward;
                if (running)
                {
                    float rate = Mathf.Clamp(liveSpeed / PepsimanRaceState.BaseSpeed, 0.35f, 3.2f);
                    runPhase = (runPhase + dt * rate * 14f) % FrameCount;
                }

                float w = contentRect.width;
                if (w > 24f)
                {
                    float finishW = 10f;
                    float trackStart = 4f;
                    float trackEnd = w - finishW - 4f;
                    float runnerX = Mathf.Lerp(trackStart + 16f, trackEnd - 12f, progress);
                    runnerSpriteEl.style.left = runnerX - 20f;
                    float tilt = !running ? 0f : (boosted || fastForward) ? 10f : slowed ? -4f : 4f;
                    runnerSpriteEl.style.rotate = new Rotate(Angle.Degrees(tilt));
                }

                if (frames != null)
                {
                    int idx = running ? ((int)runPhase % FrameCount) : 0;
                    if (idx != lastFrameIndex)
                    {
                        lastFrameIndex = idx;
                        runnerSpriteEl.style.backgroundImage = new StyleBackground(frames[idx]);
                    }
                }
                MarkDirtyRepaint();
            }

            void OnGenerate(MeshGenerationContext ctx)
            {
                var r = contentRect;
                float w = r.width;
                float h = r.height;
                if (w < 24f || h < 12f) return;

                mesh.Clear();

                float laneTop = 14f;
                float laneBot = h - 5f;
                float laneH = laneBot - laneTop;
                float finishW = 10f;
                float trackStart = 4f;
                float trackEnd = w - finishW - 4f;
                float runnerX = Mathf.Lerp(trackStart + 16f, trackEnd - 12f, progress);

                // Sleek dark metallic track bed with soft upper sheen
                mesh.AddRectFilled(trackStart, laneTop, w - 3f, laneBot, new Color(0.07f, 0.09f, 0.15f, 0.96f));
                mesh.AddRectFilled(trackStart + 1f, laneTop + 1f, w - 4f, laneTop + 3f, new Color(1f, 1f, 1f, 0.08f));
                mesh.AddRectOutline(new Vector2(trackStart, laneTop), w - trackStart - 3f, laneH, 1.0f, new Color(0.30f, 0.40f, 0.56f, 0.72f));

                // Dashed center lane markings
                float midY = (laneTop + laneBot) * 0.5f;
                Color dashCol = new Color(0.55f, 0.66f, 0.80f, 0.28f);
                for (float dx = trackStart + 8f; dx < trackEnd - 4f; dx += 15f)
                    mesh.AddRectFilled(dx, midY - 0.8f, Mathf.Min(dx + 8f, trackEnd - 2f), midY + 0.8f, dashCol);

                // Glowing progress trail behind Pepsiman
                Color trailBase = fastForward ? new Color(1f, 0.78f, 0.22f, 0.92f)
                    : boosted && !slowed ? new Color(0.22f, 0.90f, 1f, 0.94f)
                    : slowed && !boosted ? new Color(0.76f, 0.20f, 0.24f, 0.86f)
                    : mainColor;
                Color trailFade = new Color(trailBase.r, trailBase.g, trailBase.b, 0.22f);
                if (runnerX > trackStart + 2f)
                {
                    mesh.AddQuad(
                        new Vector2(trackStart + 1f, laneTop + 1.5f), new Vector2(runnerX, laneTop + 1.5f),
                        new Vector2(runnerX, laneBot - 1.5f), new Vector2(trackStart + 1f, laneBot - 1.5f),
                        trailFade, trailBase, trailBase, trailFade);
                    // Bright neon highlight strip along top of filled trail
                    mesh.AddRectFilled(trackStart + 1f, laneTop + 1.5f, runnerX, laneTop + 3.5f, new Color(1f, 1f, 1f, 0.32f));
                }

                // Soft glowing shadow oval right beneath Pepsiman's feet
                mesh.AddDisc(new Vector2(runnerX, laneBot - 2.5f), 9.5f, new Color(trailBase.r, trailBase.g, trailBase.b, 0.36f), segments: 12);

                // Speedlines trailing behind Pepsiman when running (extra intense on Pepsi boost / x3!)
                if (running)
                {
                    int streakCount = (boosted || fastForward) ? 4 : 2;
                    float streakLen = (boosted || fastForward) ? 24f : 13f;
                    Color streakCol = fastForward ? new Color(1f, 0.94f, 0.52f, 0.90f)
                        : boosted ? new Color(0.75f, 0.98f, 1f, 0.92f)
                        : new Color(1f, 1f, 1f, 0.48f);
                    for (int s = 0; s < streakCount; s++)
                    {
                        float phase = ((runPhase * 0.22f + s * 0.29f) % 1f);
                        float sx1 = runnerX - 11f - phase * 14f;
                        float sx0 = Mathf.Max(trackStart + 2f, sx1 - streakLen * (1f - phase * 0.5f));
                        if (sx1 <= sx0 + 1f) continue;
                        float sy = laneTop + 2.5f + (s + 0.5f) * (laneH - 5f) / streakCount;
                        mesh.AddLine(new Vector2(sx0, sy), new Vector2(sx1, sy), 1.4f, streakCol);
                    }
                }

                // Checkered finish ribbon on the right
                float fx = w - finishW - 3f;
                int rows = 4;
                int cols = 2;
                float cw = finishW / cols;
                float ch = laneH / rows;
                for (int ry = 0; ry < rows; ry++)
                {
                    for (int cx = 0; cx < cols; cx++)
                    {
                        bool whiteCell = ((ry + cx) & 1) == 0;
                        mesh.AddRectFilled(
                            fx + cx * cw, laneTop + ry * ch,
                            fx + (cx + 1) * cw, laneTop + (ry + 1) * ch,
                            whiteCell ? new Color(0.96f, 0.97f, 1f, 0.94f) : new Color(0.08f, 0.09f, 0.12f, 0.96f));
                    }
                }

                mesh.Flush(ctx);
            }
        }
    }
}
