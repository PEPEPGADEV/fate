using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Fbt.View
{
    public enum HudVisualStyle : byte
    {
        Grimoire = 0,
        Nocturne = 1,
        Chaldea = 2,
        NocturneCrimson = 3,
        NocturneSakura = 4,
    }

    public enum HealthBarTeam : byte
    {
        Own = 0,
        Ally = 1,
        Enemy = 2,
    }

    public enum FirstPersonReticleStyle : byte
    {
        Dot = 0,
        Cross = 1,
        CrossDot = 2,
        CircleDot = 3,
        TShape = 4,
        None = 5,
    }

    public enum FirstPersonKnifeStyle : byte
    {
        Butterfly = 0,
        Karambit = 1,
        M9Bayonet = 2,
        Talon = 3,
        Skeleton = 4,
        Bowie = 5,
        ShadowDaggers = 6,
    }

    public enum FirstPersonKnifeSkin : byte
    {
        Vanilla = 0,
        DopplerRuby = 1,
        DopplerSapphire = 2,
        GammaDoppler = 3,
        CrimsonWeb = 4,
        Lore = 5,
        Fade = 6,
        MarbleFade = 7,
        TigerTooth = 8,
    }

    public enum FirstPersonGloveSkin : byte
    {
        CrimsonWeave = 0,
        BlackTie = 1,
        KingSnake = 2,
        ImperialPlaid = 3,
        Vice = 4,
        EmeraldWeb = 5,
        Fade = 6,
        MotoSpearmint = 7,
        HandWrapsSlaughter = 8,
    }

    /// <summary>
    /// Local player settings (controls, rich keybinds, camera, selection, graphics, audio, music, interface),
    /// persisted via PlayerPrefs. Single source of truth shared across input, camera, audio, HUD and SettingsMenu.
    /// </summary>
    public sealed partial class GameSettings
    {
        public const int SlotCount = 8;
        public const int ItemSlotCount = 6;
        public const int MinCameraDistance = 15;
        public const int MaxCameraDistance = 200;
        public const int MinEdgeWidth = 2;
        public const int MaxEdgeWidth = 40;
        public const int DefaultEdgePanWidth = 20;
        public const int MinFreeCameraSpeed = 1000;
        public const int MaxFreeCameraSpeed = 6000;
        public const int MinFirstPersonSensitivity = 20;
        public const int MaxFirstPersonSensitivity = 300;
        public const int DefaultFirstPersonSensitivity = 100;
        public const float BaseFirstPersonSensitivity = 0.145f;
        public const int MinRenderScale = 50;
        public const int MaxRenderScale = 100;
        public const int MinUiScale = 70;
        public const int MaxUiScale = 150;
        public const int ThemeDefaultColorRgb = -1;

        public static readonly Key[] DefaultSlotKeys =
        {
            Key.Q, Key.W, Key.E, Key.D, Key.F, Key.R, Key.T, Key.G
        };

        public static readonly InputBind[] DefaultSlotBinds =
        {
            InputBind.FromKey(Key.Q),
            InputBind.FromKey(Key.W),
            InputBind.FromKey(Key.E),
            InputBind.FromKey(Key.D),
            InputBind.FromKey(Key.F),
            InputBind.FromKey(Key.R),
            InputBind.FromKey(Key.T),
            InputBind.FromKey(Key.G),
        };

        public static readonly InputBind[] DefaultItemBinds =
        {
            InputBind.FromKey(Key.Digit1),
            InputBind.FromKey(Key.Digit2),
            InputBind.FromKey(Key.Digit3),
            InputBind.FromKey(Key.Digit4),
            InputBind.FromKey(Key.Digit5),
            InputBind.FromKey(Key.Digit6),
        };

        public static readonly InputBind DefaultAttackMoveBind = InputBind.FromKey(Key.A);
        public static readonly InputBind DefaultStopBind = InputBind.FromKey(Key.S);
        public static readonly InputBind DefaultCameraCenterBind = InputBind.FromKey(Key.Space);
        public static readonly InputBind DefaultCameraToggleBind = InputBind.FromKey(Key.Y);
        public static readonly InputBind DefaultMatchMenuBind = InputBind.FromKey(Key.F10);
        public static readonly InputBind DefaultSwitchControlBind = InputBind.FromKey(Key.Tab);
        public static readonly InputBind DefaultSelectHeroBind = InputBind.FromKey(Key.F1);
        public static readonly InputBind DefaultSelectMasterBind = InputBind.FromKey(Key.F2);
        public static readonly InputBind DefaultScoreboardBind = InputBind.FromKey(Key.Backquote);
        public static readonly InputBind DefaultPauseMatchBind = InputBind.FromKey(Key.F9);
        public static readonly InputBind DefaultPingBind = InputBind.FromKey(Key.V);
        public static readonly InputBind DefaultDrawStoryBind = InputBind.FromKey(Key.X);
        public static readonly InputBind DefaultRemovePortalBind = InputBind.FromKey(Key.C);
        public static readonly InputBind DefaultSeveredHandBind = InputBind.FromKey(Key.Z);
        public static readonly InputBind DefaultSelfCastBind = InputBind.FromSelfCastKey(Key.LeftAlt);
        public static readonly InputBind DefaultShopBind = InputBind.FromKey(Key.B);
        public static readonly InputBind DefaultQuickBuyBind = InputBind.FromKey(Key.F5);
        public static readonly InputBind DefaultStickyBuyBind = InputBind.FromKey(Key.F6);
        public static readonly InputBind DefaultStickyBuy2Bind = InputBind.FromKey(Key.F7);
        public static readonly InputBind DefaultStickyBuy3Bind = InputBind.FromKey(Key.F8);
        public const int ShopPinnedSlotCount = 3;

        public static ActionBinding GetStickyBuyAction(int slot) => slot switch
        {
            0 => ActionBinding.StickyBuy,
            1 => ActionBinding.StickyBuy2,
            2 => ActionBinding.StickyBuy3,
            _ => ActionBinding.StickyBuy,
        };

        public static readonly int FirstPersonBindCount = Enum.GetValues(typeof(FirstPersonBinding)).Length;
        public static readonly InputBind[] DefaultFirstPersonBinds =
        {
            InputBind.FromFirstPersonKey(Key.W),          // MoveForward
            InputBind.FromFirstPersonKey(Key.S),          // MoveBack
            InputBind.FromFirstPersonKey(Key.A),          // MoveLeft
            InputBind.FromFirstPersonKey(Key.D),          // MoveRight
            InputBind.FromMouse(BindMouseButton.Left),    // Fire (Q)
            InputBind.FromMouse(BindMouseButton.Right),   // AltFire (W)
            InputBind.FromFirstPersonKey(Key.LeftShift),  // Dash (E)
            InputBind.FromFirstPersonKey(Key.R),          // Reload (F)
            InputBind.FromFirstPersonKey(Key.E),          // Highnoon (R)
            InputBind.FromFirstPersonKey(Key.T),          // Thunderer (T)
            InputBind.FromFirstPersonKey(Key.G),          // Combo (G)
            InputBind.FromFirstPersonKey(Key.LeftAlt),    // FreeCursor
            InputBind.FromFirstPersonKey(Key.Space),      // Jump
            InputBind.FromFirstPersonKey(Key.Q),          // SwitchWeapon
            InputBind.FromFirstPersonKey(Key.F),          // InspectWeapon
        };

        public static readonly int[] FpsLimitChoices = { 0, 60, 120, 144, 240 };

        // Preserve existing preference keys so previously saved user settings carry over.
        const string KeyMasterVolume = "Fbt.MasterVolumePercent";
        const string KeyCameraDistance = "Fbt.CameraDistancePercent";

        const string KeySlotPrefix = "Fbt.Bind.Slot";
        const string KeySlotOrderDotaV1 = "Fbt.Bind.SlotOrderDotaV1";
        const string KeyAttackMove = "Fbt.Bind.AttackMove";
        const string KeyMatchMenu = "Fbt.Bind.MatchMenu";
        const string KeySwitchControl = "Fbt.Bind.SwitchControl";

        const string KeySlotBindStrPrefix = "Fbt.BindStr.Slot";
        const string KeySlotCastPrefix = "Fbt.CastMode.Slot";
        const string KeyAttackMoveStr = "Fbt.BindStr.AttackMove";
        const string KeyStopStr = "Fbt.Bind.Stop";
        const string KeyCameraCenterStr = "Fbt.BindStr.CameraCenter";
        const string KeyCameraToggleStr = "Fbt.BindStr.CameraToggle";
        const string KeyMatchMenuStr = "Fbt.BindStr.MatchMenu";
        const string KeySwitchControlStr = "Fbt.BindStr.SwitchControl";
        const string KeySelectHeroStr = "Fbt.BindStr.SelectHero";
        const string KeySelectMasterStr = "Fbt.BindStr.SelectMaster";
        const string KeyScoreboardStr = "Fbt.BindStr.Scoreboard";
        const string KeyPauseMatchStr = "Fbt.BindStr.PauseMatch";
        const string KeyPingStr = "Fbt.BindStr.Ping";
        const string KeyDrawStoryStr = "Fbt.BindStr.DrawStory";
        const string KeyRemovePortalStr = "Fbt.BindStr.RemovePortal";
        const string KeySeveredHandStr = "Fbt.BindStr.SeveredHand";
        const string KeySelfCastStr = "Fbt.BindStr.SelfCast";
        const string KeyShopStr = "Fbt.BindStr.Shop";
        const string KeyQuickBuyStr = "Fbt.BindStr.QuickBuy";
        const string KeyStickyBuyStr = "Fbt.BindStr.StickyBuy";
        const string KeyStickyBuy2Str = "Fbt.BindStr.StickyBuy2";
        const string KeyStickyBuy3Str = "Fbt.BindStr.StickyBuy3";
        const string KeyShopPinnedItems = "Fbt.Shop.PinnedItems";
        const string KeyItemBindStrPrefix = "Fbt.BindStr.Item";
        const string KeyItemCastPrefix = "Fbt.CastMode.Item";
        const string KeyAttackMoveCastMode = "Fbt.CastMode.AttackMove";
        const string KeyFirstPersonBindStrPrefix = "Fbt.BindStr.Fp.";

        const string KeyDefaultCastMode = "Fbt.Input.DefaultCastMode";
        const string KeyHoldChargeRelease = "Fbt.Input.HoldChargeRelease";
        const string KeyRightClickCancelsAim = "Fbt.Input.RightClickCancelsAim";
        const string KeyCancelActionOnlyWithStop = "Fbt.Input.CancelActionOnlyWithStop";
        const string KeyAutoRepeatRmb = "Fbt.Input.AutoRepeatRmb";
        const string KeyGroundZoneInteractByAttackClick = "Fbt.Input.GroundZoneInteractByAttackClick";
        const string KeyGroundTrackInteractByAttackClick = "Fbt.Input.GroundTrackInteractByAttackClick";
        const string KeyLockCommandBookWhenFull = "Fbt.Input.LockCommandBookWhenFull";
        const string KeyWheelZoom = "Fbt.Camera.WheelZoom";

        const string KeyCameraLock = "Fbt.Camera.Lock";
        const string KeyCameraMobaV1 = "Fbt.Camera.MobaDefaultsV1";
        const string KeyEdgePan = "Fbt.Camera.EdgePan";
        const string KeyEdgePanWidth = "Fbt.Camera.EdgeWidth";
        const string KeyFreeCameraSpeed = "Fbt.Camera.FreeSpeed";
        const string KeyCameraSmooth = "Fbt.Camera.SmoothPercent";
        const string KeyCameraShake = "Fbt.Camera.Shake";
        const string KeyFirstPersonSensitivity = "Fbt.Camera.FirstPersonSensitivityPercent";
        const string KeyFirstPersonReticle = "Fbt.Camera.FirstPersonReticleStyle";
        const string KeyFirstPersonKnife = "Fbt.Camera.FirstPersonKnifeStyle";
        const string KeyFirstPersonKnifeSkin = "Fbt.Camera.FirstPersonKnifeSkin";
        const string KeyFirstPersonGloveSkin = "Fbt.Camera.FirstPersonGloveSkin";
        const string KeyFirstPersonJumpSound = "Fbt.Camera.FirstPersonJumpSound";
        const string KeyFirstPersonReticleTelemetry = "Fbt.Camera.FirstPersonReticleTelemetry";
        const string KeyFirstPersonMaster = "Fbt.Camera.FirstPersonMaster";
        const string KeyFirstPersonMinimapBottom = "Fbt.Camera.FirstPersonMinimapBottom";

        const string KeyHoverHighlight = "Fbt.Sel.HoverHighlight";
        const string KeyRangeOnHover = "Fbt.Sel.RangeOnHover";
        const string KeyRangeOnAim = "Fbt.Sel.RangeOnAim";
        const string KeyAoeOnAim = "Fbt.Sel.AoeOnAim";
        const string KeySelectionRings = "Fbt.Sel.Rings";
        const string KeyBarNumbers = "Fbt.Sel.BarNumbers";

        const string KeyHealthBars = "Fbt.Hud.HealthBars";
        const string KeyOwnHealthBarColor = "Fbt.Hud.OwnHealthBarColor";
        const string KeyAllyHealthBarColor = "Fbt.Hud.AllyHealthBarColor";
        const string KeyEnemyHealthBarColor = "Fbt.Hud.EnemyHealthBarColor";
        const string KeyAllyHealthBarMatchesOwn = "Fbt.Hud.AllyHealthBarMatchesOwn";
        const string KeyCombatText = "Fbt.Hud.CombatText";
        const string KeyControlsHint = "Fbt.Hud.ControlsHint";
        const string KeyPerfStats = "Fbt.Hud.PerfStats";
        const string KeyShowShopQuickBuy = "Fbt.Hud.ShowShopQuickBuy";
        const string KeyShowShopPinned = "Fbt.Hud.ShowShopPinned";
        const string KeyShopQuickBuyCollapsed = "Fbt.Hud.ShopQuickBuyCollapsed";
        const string KeyUiScale = "Fbt.Hud.UiScalePercent";
        const string KeyUiStyle = "Fbt.Hud.UiStyle";

        const string KeySfxVolume = "Fbt.Audio.SfxVolumePercent";
        const string KeyMusicVolume = "Fbt.Audio.MusicVolumePercent";
        const string KeyInterfaceVolume = "Fbt.Audio.InterfaceVolumePercent";
        const string KeyUiClicks = "Fbt.Audio.UiClicks";
        const string KeyAudioBg = "Fbt.Audio.InBackground";

        const string KeyMusicEnabled = "Fbt.Music.Enabled";
        const string KeyMusicShuffle = "Fbt.Music.Shuffle";
        const string KeyMusicRepeat = "Fbt.Music.Repeat";

        const string KeyDisplayMode = "Fbt.Video.DisplayMode";
        const string KeyResWidth = "Fbt.Video.ResWidth";
        const string KeyResHeight = "Fbt.Video.ResHeight";
        const string KeyVSync = "Fbt.Video.VSync";
        const string KeyFpsLimit = "Fbt.Video.FpsLimit";
        const string KeyRenderScale = "Fbt.Video.RenderScalePercent";
        const string KeyTextureQuality = "Fbt.Video.TextureQuality";
        const string KeyAntiAliasing = "Fbt.Video.AntiAliasing";
        const string KeyShadows = "Fbt.Video.Shadows";
        const string KeyShadowQuality = "Fbt.Video.ShadowQuality";
        const string KeySsao = "Fbt.Video.Ssao";
        const string KeyPostProcessing = "Fbt.Video.PostProcessing";
        const string KeyVfxLightingQuality = "Fbt.Video.VfxLightingQuality";

        static GameSettings current;
        public static GameSettings Current => current ??= new GameSettings(
            PlayerPrefs.GetInt,
            PlayerPrefs.SetInt,
            (k, d) => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k, d) : d,
            PlayerPrefs.SetString,
            PlayerPrefs.Save);

        readonly Func<string, int, int> getInt;
        readonly Action<string, int> setInt;
        readonly Func<string, string, string> getString;
        readonly Action<string, string> setString;
        readonly Action saveStore;

        readonly InputBind[] slotBinds = new InputBind[SlotCount];
        readonly CastMode[] slotCastModes = new CastMode[SlotCount];
        readonly InputBind[] itemBinds = new InputBind[ItemSlotCount];
        readonly CastMode[] itemCastModes = new CastMode[ItemSlotCount];
        readonly InputBind[] firstPersonBinds = new InputBind[Enum.GetValues(typeof(FirstPersonBinding)).Length];
        readonly Key[] slotKeys = new Key[SlotCount];

        public event Action Changed;

        public Key[] SlotKeys => slotKeys;
        public Key AttackMoveKey { get; private set; }

        CastMode defaultCastMode;
        public CastMode DefaultCastMode
        {
            get => defaultCastMode;
            set
            {
                var clamped = ClampGlobalCastMode(value);
                if (defaultCastMode == clamped) return;
                defaultCastMode = clamped;
                setInt(KeyDefaultCastMode, (int)clamped);
                Changed?.Invoke();
            }
        }

        bool holdChargeRelease;
        public bool HoldChargeRelease
        {
            get => holdChargeRelease;
            set => SetBool(ref holdChargeRelease, value, KeyHoldChargeRelease);
        }

        bool rightClickCancelsAim;
        public bool RightClickCancelsAim
        {
            get => rightClickCancelsAim;
            set => SetBool(ref rightClickCancelsAim, value, KeyRightClickCancelsAim);
        }

        bool cancelActionOnlyWithStop;
        public bool CancelActionOnlyWithStop
        {
            get => cancelActionOnlyWithStop;
            set => SetBool(ref cancelActionOnlyWithStop, value, KeyCancelActionOnlyWithStop);
        }

        bool autoRepeatRightMouse;
        public bool AutoRepeatRightMouse
        {
            get => autoRepeatRightMouse;
            set => SetBool(ref autoRepeatRightMouse, value, KeyAutoRepeatRmb);
        }

        bool groundZoneInteractByAttackClick;
        public bool GroundZoneInteractByAttackClick
        {
            get => groundZoneInteractByAttackClick;
            set => SetBool(ref groundZoneInteractByAttackClick, value, KeyGroundZoneInteractByAttackClick);
        }

        bool groundTrackInteractByAttackClick;
        public bool GroundTrackInteractByAttackClick
        {
            get => groundTrackInteractByAttackClick;
            set => SetBool(ref groundTrackInteractByAttackClick, value, KeyGroundTrackInteractByAttackClick);
        }

        bool lockCommandBookWhenFull;
        public bool LockCommandBookWhenFull
        {
            get => lockCommandBookWhenFull;
            set => SetBool(ref lockCommandBookWhenFull, value, KeyLockCommandBookWhenFull);
        }

        bool wheelCameraZoom;
        public bool WheelCameraZoom
        {
            get => wheelCameraZoom;
            set => SetBool(ref wheelCameraZoom, value, KeyWheelZoom);
        }

        bool cameraLock;
        public bool CameraLock
        {
            get => cameraLock;
            set => SetBool(ref cameraLock, value, KeyCameraLock);
        }

        bool edgePan;
        public bool EdgePan
        {
            get => edgePan;
            set => SetBool(ref edgePan, value, KeyEdgePan);
        }

        int edgePanWidth;
        public int EdgePanWidth
        {
            get => edgePanWidth;
            set => SetInt(ref edgePanWidth, SnapStep(Mathf.Clamp(value, MinEdgeWidth, MaxEdgeWidth), 2), KeyEdgePanWidth);
        }

        int freeCameraSpeed;
        public int FreeCameraSpeed
        {
            get => freeCameraSpeed;
            set => SetInt(ref freeCameraSpeed, SnapStep(Mathf.Clamp(value, MinFreeCameraSpeed, MaxFreeCameraSpeed), 250), KeyFreeCameraSpeed);
        }

        int cameraDistancePercent;
        public int CameraDistancePercent
        {
            get => cameraDistancePercent;
            set => SetInt(ref cameraDistancePercent, Mathf.Clamp(value, MinCameraDistance, MaxCameraDistance), KeyCameraDistance);
        }

        int cameraSmoothPercent;
        public int CameraSmoothPercent
        {
            get => cameraSmoothPercent;
            set => SetInt(ref cameraSmoothPercent, Mathf.Clamp(value, 0, 100), KeyCameraSmooth);
        }

        // 40% maps to the original 0.08 s FollowCamera smoothTime.
        public float CameraSmoothTime => cameraSmoothPercent * 0.002f;

        bool cameraShake;
        public bool CameraShake
        {
            get => cameraShake;
            set => SetBool(ref cameraShake, value, KeyCameraShake);
        }

        int firstPersonSensitivityPercent;
        public int FirstPersonSensitivityPercent
        {
            get => firstPersonSensitivityPercent;
            set => SetInt(ref firstPersonSensitivityPercent,
                SnapStep(Mathf.Clamp(value, MinFirstPersonSensitivity, MaxFirstPersonSensitivity), 5),
                KeyFirstPersonSensitivity);
        }

        public float FirstPersonMouseSensitivity => BaseFirstPersonSensitivity * (firstPersonSensitivityPercent * 0.01f);

        FirstPersonReticleStyle firstPersonReticle;
        public FirstPersonReticleStyle FirstPersonReticle
        {
            get => firstPersonReticle;
            set
            {
                var clamped = ClampFirstPersonReticle(value);
                if (firstPersonReticle == clamped) return;
                firstPersonReticle = clamped;
                setInt(KeyFirstPersonReticle, (int)clamped);
                saveStore();
                Changed?.Invoke();
            }
        }

        static FirstPersonReticleStyle ClampFirstPersonReticle(FirstPersonReticleStyle style) =>
            style >= FirstPersonReticleStyle.Dot && style <= FirstPersonReticleStyle.None
                ? style
                : FirstPersonReticleStyle.Dot;

        FirstPersonKnifeStyle firstPersonKnife;
        public FirstPersonKnifeStyle FirstPersonKnife
        {
            get => firstPersonKnife;
            set
            {
                var clamped = ClampFirstPersonKnife(value);
                if (firstPersonKnife == clamped) return;
                firstPersonKnife = clamped;
                setInt(KeyFirstPersonKnife, (int)clamped);
                saveStore();
                Changed?.Invoke();
            }
        }

        static FirstPersonKnifeStyle ClampFirstPersonKnife(FirstPersonKnifeStyle style) =>
            style >= FirstPersonKnifeStyle.Butterfly && style <= FirstPersonKnifeStyle.ShadowDaggers
                ? style
                : FirstPersonKnifeStyle.Butterfly;

        FirstPersonKnifeSkin firstPersonKnifeSkin;
        public FirstPersonKnifeSkin FirstPersonKnifeSkin
        {
            get => firstPersonKnifeSkin;
            set
            {
                var clamped = ClampFirstPersonKnifeSkin(value);
                if (firstPersonKnifeSkin == clamped) return;
                firstPersonKnifeSkin = clamped;
                setInt(KeyFirstPersonKnifeSkin, (int)clamped);
                saveStore();
                Changed?.Invoke();
            }
        }

        static FirstPersonKnifeSkin ClampFirstPersonKnifeSkin(FirstPersonKnifeSkin skin) =>
            skin >= FirstPersonKnifeSkin.Vanilla && skin <= FirstPersonKnifeSkin.TigerTooth
                ? skin
                : FirstPersonKnifeSkin.Vanilla;

        FirstPersonGloveSkin firstPersonGloveSkin;
        public FirstPersonGloveSkin FirstPersonGloveSkin
        {
            get => firstPersonGloveSkin;
            set
            {
                var clamped = ClampFirstPersonGloveSkin(value);
                if (firstPersonGloveSkin == clamped) return;
                firstPersonGloveSkin = clamped;
                setInt(KeyFirstPersonGloveSkin, (int)clamped);
                saveStore();
                Changed?.Invoke();
            }
        }

        static FirstPersonGloveSkin ClampFirstPersonGloveSkin(FirstPersonGloveSkin skin) =>
            skin >= FirstPersonGloveSkin.CrimsonWeave && skin <= FirstPersonGloveSkin.HandWrapsSlaughter
                ? skin
                : FirstPersonGloveSkin.CrimsonWeave;

        bool firstPersonJumpSound;
        public bool FirstPersonJumpSound
        {
            get => firstPersonJumpSound;
            set => SetBool(ref firstPersonJumpSound, value, KeyFirstPersonJumpSound);
        }

        bool firstPersonReticleTelemetry;
        public bool FirstPersonReticleTelemetry
        {
            get => firstPersonReticleTelemetry;
            set => SetBool(ref firstPersonReticleTelemetry, value, KeyFirstPersonReticleTelemetry);
        }

        bool firstPersonMaster;
        public bool FirstPersonMaster
        {
            get => firstPersonMaster;
            set => SetBool(ref firstPersonMaster, value, KeyFirstPersonMaster);
        }

        bool firstPersonMinimapBottom;
        public bool FirstPersonMinimapBottom
        {
            get => firstPersonMinimapBottom;
            set => SetBool(ref firstPersonMinimapBottom, value, KeyFirstPersonMinimapBottom);
        }

        bool hoverHighlight;
        public bool HoverHighlight
        {
            get => hoverHighlight;
            set => SetBool(ref hoverHighlight, value, KeyHoverHighlight);
        }

        bool rangeOnHover;
        public bool RangeOnHover
        {
            get => rangeOnHover;
            set => SetBool(ref rangeOnHover, value, KeyRangeOnHover);
        }

        bool rangeOnAim;
        public bool RangeOnAim
        {
            get => rangeOnAim;
            set => SetBool(ref rangeOnAim, value, KeyRangeOnAim);
        }

        bool aoeOnAim;
        public bool AoeOnAim
        {
            get => aoeOnAim;
            set => SetBool(ref aoeOnAim, value, KeyAoeOnAim);
        }

        bool selectionRings;
        public bool SelectionRings
        {
            get => selectionRings;
            set => SetBool(ref selectionRings, value, KeySelectionRings);
        }

        bool showBarNumbers;
        public bool ShowBarNumbers
        {
            get => showBarNumbers;
            set => SetBool(ref showBarNumbers, value, KeyBarNumbers);
        }

        bool showHealthBars;
        public bool ShowHealthBars
        {
            get => showHealthBars;
            set => SetBool(ref showHealthBars, value, KeyHealthBars);
        }

        int ownHealthBarColorRgb = ThemeDefaultColorRgb;
        public int OwnHealthBarColorRgb
        {
            get => ownHealthBarColorRgb;
            set => SetHealthBarColor(ref ownHealthBarColorRgb, value, KeyOwnHealthBarColor);
        }

        int allyHealthBarColorRgb = ThemeDefaultColorRgb;
        public int AllyHealthBarColorRgb
        {
            get => allyHealthBarColorRgb;
            set => SetHealthBarColor(ref allyHealthBarColorRgb, value, KeyAllyHealthBarColor);
        }

        int enemyHealthBarColorRgb = ThemeDefaultColorRgb;
        public int EnemyHealthBarColorRgb
        {
            get => enemyHealthBarColorRgb;
            set => SetHealthBarColor(ref enemyHealthBarColorRgb, value, KeyEnemyHealthBarColor);
        }

        bool allyHealthBarMatchesOwn;
        public bool AllyHealthBarMatchesOwn
        {
            get => allyHealthBarMatchesOwn;
            set
            {
                if (allyHealthBarMatchesOwn == value) return;
                allyHealthBarMatchesOwn = value;
                healthBarPaletteVersion++;
                setInt(KeyAllyHealthBarMatchesOwn, value ? 1 : 0);
                Changed?.Invoke();
            }
        }

        int healthBarPaletteVersion;
        public int HealthBarPaletteVersion => healthBarPaletteVersion;

        public int GetHealthBarColorRgb(HealthBarTeam team) => team switch
        {
            HealthBarTeam.Own => ownHealthBarColorRgb,
            HealthBarTeam.Ally => allyHealthBarColorRgb,
            _ => enemyHealthBarColorRgb,
        };

        public void SetHealthBarColorRgb(HealthBarTeam team, int rgb)
        {
            switch (team)
            {
                case HealthBarTeam.Own: OwnHealthBarColorRgb = rgb; break;
                case HealthBarTeam.Ally: AllyHealthBarColorRgb = rgb; break;
                default: EnemyHealthBarColorRgb = rgb; break;
            }
        }

        public int GetEffectiveHealthBarColorRgb(HealthBarTeam team)
        {
            var effective = team == HealthBarTeam.Ally && allyHealthBarMatchesOwn
                ? HealthBarTeam.Own
                : team;
            return GetHealthBarColorRgb(effective);
        }

        public Color ResolveHealthBarColor(HealthBarTeam team) =>
            ResolveHealthBarColor(team, in HudStyleEngine.Current, out _);

        internal Color ResolveHealthBarColor(HealthBarTeam team, in HudStyleSpec spec, out bool isCustom)
        {
            var effective = team == HealthBarTeam.Ally && allyHealthBarMatchesOwn
                ? HealthBarTeam.Own
                : team;
            int rgb = GetHealthBarColorRgb(effective);
            if (rgb >= 0)
            {
                isCustom = true;
                return HudTheme.Hex(rgb);
            }
            isCustom = false;
            return effective switch
            {
                HealthBarTeam.Own => spec.HealthFill,
                HealthBarTeam.Ally => spec.ManaFill,
                _ => spec.EnemyFill,
            };
        }

        public static int ColorToRgb(Color c)
        {
            int r = Mathf.Clamp(Mathf.RoundToInt(c.r * 255f), 0, 255);
            int g = Mathf.Clamp(Mathf.RoundToInt(c.g * 255f), 0, 255);
            int b = Mathf.Clamp(Mathf.RoundToInt(c.b * 255f), 0, 255);
            return (r << 16) | (g << 8) | b;
        }

        public static string FormatHexRgb(int rgb) => $"#{(rgb & 0xFFFFFF):X6}";

        public static bool TryParseHexRgb(string text, out int rgb)
        {
            rgb = ThemeDefaultColorRgb;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string s = text.Trim();
            if (s.StartsWith("#", StringComparison.Ordinal)) s = s.Substring(1);
            if (s.Length != 6) return false;
            int val = 0;
            for (int i = 0; i < 6; i++)
            {
                char ch = s[i];
                int d;
                if (ch >= '0' && ch <= '9') d = ch - '0';
                else if (ch >= 'a' && ch <= 'f') d = 10 + (ch - 'a');
                else if (ch >= 'A' && ch <= 'F') d = 10 + (ch - 'A');
                else return false;
                val = (val << 4) | d;
            }
            rgb = val;
            return true;
        }

        bool showCombatText;
        public bool ShowCombatText
        {
            get => showCombatText;
            set => SetBool(ref showCombatText, value, KeyCombatText);
        }

        bool showControlsHint;
        public bool ShowControlsHint
        {
            get => showControlsHint;
            set => SetBool(ref showControlsHint, value, KeyControlsHint);
        }

        bool showPerformanceStats;
        public bool ShowPerformanceStats
        {
            get => showPerformanceStats;
            set => SetBool(ref showPerformanceStats, value, KeyPerfStats);
        }

        bool showShopQuickBuy;
        public bool ShowShopQuickBuy
        {
            get => showShopQuickBuy;
            set => SetBool(ref showShopQuickBuy, value, KeyShowShopQuickBuy);
        }

        bool showShopPinned;
        public bool ShowShopPinned
        {
            get => showShopPinned;
            set => SetBool(ref showShopPinned, value, KeyShowShopPinned);
        }

        bool shopQuickBuyCollapsed;
        public bool ShopQuickBuyCollapsed
        {
            get => shopQuickBuyCollapsed;
            set => SetBool(ref shopQuickBuyCollapsed, value, KeyShopQuickBuyCollapsed);
        }

        int uiScalePercent;
        public int UiScalePercent
        {
            get => uiScalePercent;
            set => SetInt(ref uiScalePercent, SnapStep(Mathf.Clamp(value, MinUiScale, MaxUiScale), 5), KeyUiScale);
        }

        public float UiScale => uiScalePercent / 100f;

        HudVisualStyle uiStyle;
        public HudVisualStyle UiStyle
        {
            get => uiStyle;
            set
            {
                var clamped = ClampUiStyle(value);
                if (uiStyle == clamped) return;
                uiStyle = clamped;
                setInt(KeyUiStyle, (int)clamped);
                Changed?.Invoke();
            }
        }

        int masterVolumePercent;
        public int MasterVolumePercent
        {
            get => masterVolumePercent;
            set
            {
                if (SetInt(ref masterVolumePercent, Mathf.Clamp(value, 0, 100), KeyMasterVolume))
                    ApplyAudio(lastFocused);
            }
        }

        int sfxVolumePercent;
        public int SfxVolumePercent
        {
            get => sfxVolumePercent;
            set => SetInt(ref sfxVolumePercent, Mathf.Clamp(value, 0, 100), KeySfxVolume);
        }

        int musicVolumePercent;
        public int MusicVolumePercent
        {
            get => musicVolumePercent;
            set => SetInt(ref musicVolumePercent, Mathf.Clamp(value, 0, 100), KeyMusicVolume);
        }

        int interfaceVolumePercent;
        public int InterfaceVolumePercent
        {
            get => interfaceVolumePercent;
            set => SetInt(ref interfaceVolumePercent, Mathf.Clamp(value, 0, 100), KeyInterfaceVolume);
        }

        bool uiClicksEnabled;
        public bool UiClicksEnabled
        {
            get => uiClicksEnabled;
            set => SetBool(ref uiClicksEnabled, value, KeyUiClicks);
        }

        bool audioInBackground;
        public bool AudioInBackground
        {
            get => audioInBackground;
            set
            {
                if (SetBool(ref audioInBackground, value, KeyAudioBg))
                    ApplyAudio(lastFocused);
            }
        }

        bool musicEnabled;
        public bool MusicEnabled
        {
            get => musicEnabled;
            set => SetBool(ref musicEnabled, value, KeyMusicEnabled);
        }

        bool musicShuffle;
        public bool MusicShuffle
        {
            get => musicShuffle;
            set => SetBool(ref musicShuffle, value, KeyMusicShuffle);
        }

        bool musicRepeat;
        public bool MusicRepeat
        {
            get => musicRepeat;
            set => SetBool(ref musicRepeat, value, KeyMusicRepeat);
        }

        public float MasterVolume => masterVolumePercent / 100f;
        public float SfxVolume => sfxVolumePercent / 100f;
        public float MusicVolume => musicVolumePercent / 100f;
        public float InterfaceVolume => interfaceVolumePercent / 100f;

        FullScreenMode displayMode;
        public FullScreenMode DisplayMode
        {
            get => displayMode;
            set
            {
                var clamped = ClampDisplayMode(value);
                if (displayMode == clamped) return;
                displayMode = clamped;
                setInt(KeyDisplayMode, (int)clamped);
                Changed?.Invoke();
            }
        }

        int resolutionWidth;
        public int ResolutionWidth
        {
            get => resolutionWidth;
            set => SetInt(ref resolutionWidth, Mathf.Max(0, value), KeyResWidth);
        }

        int resolutionHeight;
        public int ResolutionHeight
        {
            get => resolutionHeight;
            set => SetInt(ref resolutionHeight, Mathf.Max(0, value), KeyResHeight);
        }

        bool vSync;
        public bool VSync
        {
            get => vSync;
            set => SetBool(ref vSync, value, KeyVSync);
        }

        int fpsLimit;
        public int FpsLimit
        {
            get => fpsLimit;
            set => SetInt(ref fpsLimit, SnapFpsLimit(value), KeyFpsLimit);
        }

        int renderScalePercent;
        public int RenderScalePercent
        {
            get => renderScalePercent;
            set => SetInt(ref renderScalePercent, SnapStep(Mathf.Clamp(value, MinRenderScale, MaxRenderScale), 5), KeyRenderScale);
        }

        public float RenderScale => renderScalePercent / 100f;

        int textureQuality;
        public int TextureQuality
        {
            get => textureQuality;
            set => SetInt(ref textureQuality, Mathf.Clamp(value, 0, 2), KeyTextureQuality);
        }

        // 0 = Off, 1 = FXAA, 2 = SMAA, 3 = MSAA 2x, 4 = MSAA 4x, 5 = MSAA 8x
        int antiAliasing;
        public int AntiAliasing
        {
            get => antiAliasing;
            set => SetInt(ref antiAliasing, Mathf.Clamp(value, 0, 5), KeyAntiAliasing);
        }

        // 0 = Off, 1 = Low, 2 = High
        int shadowQuality;
        public int ShadowQuality
        {
            get => shadowQuality;
            set
            {
                int clamped = Mathf.Clamp(value, 0, 2);
                if (shadowQuality == clamped) return;
                shadowQuality = clamped;
                setInt(KeyShadowQuality, clamped);
                setInt(KeyShadows, clamped > 0 ? 1 : 0);
                Changed?.Invoke();
            }
        }

        bool ssao;
        public bool Ssao
        {
            get => ssao;
            set => SetBool(ref ssao, value, KeySsao);
        }

        bool postProcessing;
        public bool PostProcessing
        {
            get => postProcessing;
            set => SetBool(ref postProcessing, value, KeyPostProcessing);
        }

        // 0 = Off (0), 1 = Low (6), 2 = Medium (12), 3 = High (24)
        int vfxLightingQuality;
        public int VfxLightingQuality
        {
            get => vfxLightingQuality;
            set => SetInt(ref vfxLightingQuality, Mathf.Clamp(value, 0, 3), KeyVfxLightingQuality);
        }

        public int MaxVfxLights => vfxLightingQuality switch
        {
            0 => 0,
            1 => 6,
            2 => 12,
            _ => 24,
        };

        /// <summary>Applies a graphics preset: 0 = Low, 1 = Medium, 2 = High. Other values are ignored.</summary>
        public void ApplyGraphicsPreset(int preset)
        {
            int targetRenderScale, targetTexture, targetAa, targetShadow, targetVfxLight;
            bool targetSsao, targetPost;
            switch (preset)
            {
                case 0:
                    targetRenderScale = 85;
                    targetTexture = 1;
                    targetAa = 0;
                    targetShadow = 0;
                    targetSsao = false;
                    targetPost = false;
                    targetVfxLight = 0;
                    break;
                case 1:
                    targetRenderScale = 100;
                    targetTexture = 0;
                    targetAa = 1;
                    targetShadow = 1;
                    targetSsao = false;
                    targetPost = true;
                    targetVfxLight = 1;
                    break;
                case 2:
                    targetRenderScale = 100;
                    targetTexture = 0;
                    targetAa = 2;
                    targetShadow = 2;
                    targetSsao = true;
                    targetPost = true;
                    targetVfxLight = 3;
                    break;
                default:
                    return;
            }

            bool changed = renderScalePercent != targetRenderScale
                || textureQuality != targetTexture
                || antiAliasing != targetAa
                || shadowQuality != targetShadow
                || ssao != targetSsao
                || postProcessing != targetPost
                || vfxLightingQuality != targetVfxLight;

            renderScalePercent = targetRenderScale; setInt(KeyRenderScale, targetRenderScale);
            textureQuality = targetTexture; setInt(KeyTextureQuality, targetTexture);
            antiAliasing = targetAa; setInt(KeyAntiAliasing, targetAa);
            shadowQuality = targetShadow; setInt(KeyShadowQuality, targetShadow); setInt(KeyShadows, targetShadow > 0 ? 1 : 0);
            ssao = targetSsao; setInt(KeySsao, targetSsao ? 1 : 0);
            postProcessing = targetPost; setInt(KeyPostProcessing, targetPost ? 1 : 0);
            vfxLightingQuality = targetVfxLight; setInt(KeyVfxLightingQuality, targetVfxLight);

            saveStore();
            if (changed) Changed?.Invoke();
        }

        /// <summary>Returns matching graphics preset index (0 = Low, 1 = Medium, 2 = High) or 3 (Custom).</summary>
        public int ResolveGraphicsPreset()
        {
            if (renderScalePercent == 85 && textureQuality == 1 && antiAliasing == 0
                && shadowQuality == 0 && !ssao && !postProcessing && vfxLightingQuality == 0)
                return 0;
            if (renderScalePercent == 100 && textureQuality == 0 && antiAliasing == 1
                && shadowQuality == 1 && !ssao && postProcessing && vfxLightingQuality == 1)
                return 1;
            if (renderScalePercent == 100 && textureQuality == 0 && antiAliasing == 2
                && shadowQuality == 2 && ssao && postProcessing && vfxLightingQuality == 3)
                return 2;
            return 3;
        }

        InputBind attackMoveBind, stopBind, cameraCenterBind, cameraToggleBind, matchMenuBind, switchControlBind, selectHeroBind, selectMasterBind, scoreboardBind, pauseMatchBind, pingBind, drawStoryBind, removePortalBind, severedHandBind, selfCastBind, shopBind, quickBuyBind, stickyBuyBind, stickyBuy2Bind, stickyBuy3Bind;
        string shopPinnedItemsRaw;
        CastMode attackMoveCastMode;

        /// <summary>
        /// Serialized persistent pinned shop slots (null when never configured by the user so defaults apply;
        /// empty string preserves an explicitly cleared pin bar).
        /// </summary>
        public string ShopPinnedItemsRaw
        {
            get => shopPinnedItemsRaw;
            set
            {
                string next = value ?? "";
                if (string.Equals(shopPinnedItemsRaw, next, StringComparison.Ordinal)) return;
                shopPinnedItemsRaw = next;
                setString(KeyShopPinnedItems, next);
                saveStore();
                Changed?.Invoke();
            }
        }
        bool lastFocused = true;

        // URP runtime asset snapshot (restored automatically when Play Mode exits).
        static bool urpSnapshotted;
        static UniversalRenderPipelineAsset snapshottedUrpAsset;
        static float origRenderScale = 1f;
        static int origMsaaSampleCount = 1;
        static float origShadowDistance = 50f;
        static int origShadowCascadeCount = 2;
        static int origMainLightShadowRes = 2048;
        static int origTextureMipmapLimit;
        static AnisotropicFiltering origAnisotropicTextures = AnisotropicFiltering.ForceEnable;
        static SimulationMode origPhysicsSimulationMode = SimulationMode.FixedUpdate;
        static SimulationMode2D origPhysics2DSimulationMode = SimulationMode2D.FixedUpdate;
        static ScriptableRendererFeature ssaoFeature;
        static bool origSsaoActive = true;
        static bool hookRegistered;

        internal GameSettings(Func<string, int, int> getInt, Action<string, int> setInt, Action saveStore)
            : this(getInt, setInt, null, null, saveStore)
        {
        }

        internal GameSettings(
            Func<string, int, int> getInt,
            Action<string, int> setInt,
            Func<string, string, string> getString,
            Action<string, string> setString,
            Action saveStore)
        {
            this.getInt = getInt ?? throw new ArgumentNullException(nameof(getInt));
            this.setInt = setInt ?? throw new ArgumentNullException(nameof(setInt));
            if (getString != null && setString != null)
            {
                this.getString = getString;
                this.setString = setString;
            }
            else
            {
                var mem = new Dictionary<string, string>(StringComparer.Ordinal);
                this.getString = (k, d) => mem.TryGetValue(k, out var v) ? v : d;
                this.setString = (k, v) => mem[k] = v ?? "";
            }
            this.saveStore = saveStore ?? throw new ArgumentNullException(nameof(saveStore));
            Load();
        }

        static int ModifierCount(InputBind bind) =>
            (bind.Ctrl ? 1 : 0) + (bind.Alt ? 1 : 0) + (bind.Shift ? 1 : 0);

        static bool IsExactModifiedBindPress(InputBind other, InputBind exclude, Keyboard kb, Mouse mouse) =>
            !other.IsEmpty
            && other != exclude
            && (other.Ctrl || other.Alt || other.Shift)
            && other.WasPressedThisFrame(kb, mouse);

        static bool IsMoreSpecificRawBindPress(InputBind other, InputBind candidate, Keyboard kb, Mouse mouse) =>
            !other.IsEmpty
            && other.Key == candidate.Key
            && other.Mouse == candidate.Mouse
            && ModifierCount(other) > ModifierCount(candidate)
            && other.WasPressedRaw(kb, mouse);

        bool HasExactModifiedBindPress(InputBind exclude, Keyboard kb, Mouse mouse)
        {
            for (int i = 0; i < SlotCount; i++)
                if (IsExactModifiedBindPress(slotBinds[i], exclude, kb, mouse)) return true;
            for (int i = 0; i < ItemSlotCount; i++)
                if (IsExactModifiedBindPress(itemBinds[i], exclude, kb, mouse)) return true;
            return IsExactModifiedBindPress(attackMoveBind, exclude, kb, mouse)
                || IsExactModifiedBindPress(stopBind, exclude, kb, mouse)
                || IsExactModifiedBindPress(cameraCenterBind, exclude, kb, mouse)
                || IsExactModifiedBindPress(cameraToggleBind, exclude, kb, mouse)
                || IsExactModifiedBindPress(matchMenuBind, exclude, kb, mouse)
                || IsExactModifiedBindPress(switchControlBind, exclude, kb, mouse)
                || IsExactModifiedBindPress(selectHeroBind, exclude, kb, mouse)
                || IsExactModifiedBindPress(selectMasterBind, exclude, kb, mouse)
                || IsExactModifiedBindPress(scoreboardBind, exclude, kb, mouse)
                || IsExactModifiedBindPress(pauseMatchBind, exclude, kb, mouse)
                || IsExactModifiedBindPress(pingBind, exclude, kb, mouse)
                || IsExactModifiedBindPress(drawStoryBind, exclude, kb, mouse)
                || IsExactModifiedBindPress(removePortalBind, exclude, kb, mouse)
                || IsExactModifiedBindPress(severedHandBind, exclude, kb, mouse)
                || IsExactModifiedBindPress(shopBind, exclude, kb, mouse)
                || IsExactModifiedBindPress(quickBuyBind, exclude, kb, mouse)
                || IsExactModifiedBindPress(stickyBuyBind, exclude, kb, mouse)
                || IsExactModifiedBindPress(stickyBuy2Bind, exclude, kb, mouse)
                || IsExactModifiedBindPress(stickyBuy3Bind, exclude, kb, mouse);
        }

        bool HasMoreSpecificRawBindPress(InputBind candidate, Keyboard kb, Mouse mouse)
        {
            for (int i = 0; i < SlotCount; i++)
                if (IsMoreSpecificRawBindPress(slotBinds[i], candidate, kb, mouse)) return true;
            for (int i = 0; i < ItemSlotCount; i++)
                if (IsMoreSpecificRawBindPress(itemBinds[i], candidate, kb, mouse)) return true;
            return IsMoreSpecificRawBindPress(attackMoveBind, candidate, kb, mouse)
                || IsMoreSpecificRawBindPress(stopBind, candidate, kb, mouse)
                || IsMoreSpecificRawBindPress(cameraCenterBind, candidate, kb, mouse)
                || IsMoreSpecificRawBindPress(cameraToggleBind, candidate, kb, mouse)
                || IsMoreSpecificRawBindPress(matchMenuBind, candidate, kb, mouse)
                || IsMoreSpecificRawBindPress(switchControlBind, candidate, kb, mouse)
                || IsMoreSpecificRawBindPress(selectHeroBind, candidate, kb, mouse)
                || IsMoreSpecificRawBindPress(selectMasterBind, candidate, kb, mouse)
                || IsMoreSpecificRawBindPress(scoreboardBind, candidate, kb, mouse)
                || IsMoreSpecificRawBindPress(pauseMatchBind, candidate, kb, mouse)
                || IsMoreSpecificRawBindPress(pingBind, candidate, kb, mouse)
                || IsMoreSpecificRawBindPress(drawStoryBind, candidate, kb, mouse)
                || IsMoreSpecificRawBindPress(removePortalBind, candidate, kb, mouse)
                || IsMoreSpecificRawBindPress(severedHandBind, candidate, kb, mouse)
                || IsMoreSpecificRawBindPress(shopBind, candidate, kb, mouse)
                || IsMoreSpecificRawBindPress(quickBuyBind, candidate, kb, mouse)
                || IsMoreSpecificRawBindPress(stickyBuyBind, candidate, kb, mouse)
                || IsMoreSpecificRawBindPress(stickyBuy2Bind, candidate, kb, mouse)
                || IsMoreSpecificRawBindPress(stickyBuy3Bind, candidate, kb, mouse);
        }

        /// <summary>True when any configured modified bind (Ctrl/Alt/Shift + key/mouse) matched its exact modifiers this frame.</summary>
        public bool HasExactBindPress(Keyboard kb, Mouse mouse) =>
            HasExactModifiedBindPress(InputBind.Empty, kb, mouse);

        /// <summary>
        /// Conflict-safe trigger check: accepts exact matches and raw base+required-modifier matches with extra
        /// unrelated modifiers held (e.g. Discord Ctrl PTT, Shift, or FP Alt), unless another configured modified
        /// bind matched exactly (or matches the same base input with more required modifiers) this frame.
        /// </summary>
        public bool IsBindPressed(InputBind bind, Keyboard kb, Mouse mouse)
        {
            if (bind.IsEmpty) return false;
            if (bind.WasPressedThisFrame(kb, mouse)) return true;
            if (!bind.WasPressedRaw(kb, mouse)) return false;
            return !HasExactModifiedBindPress(bind, kb, mouse) && !HasMoreSpecificRawBindPress(bind, kb, mouse);
        }

        /// <summary>True while the Self-Cast hold modifier (default LeftAlt) is held.</summary>
        public bool IsSelfCastHeld(Keyboard kb, Mouse mouse) =>
            !selfCastBind.IsEmpty && selfCastBind.IsHeldRaw(kb, mouse);

        /// <summary>
        /// True when the Self-Cast modifier is held as an extra modifier on top of <paramref name="triggerBind"/>.
        /// Returns false when <paramref name="triggerBind"/> itself requires the same modifier key (e.g. Alt+Q item bind
        /// with LeftAlt self-cast) so explicit Alt/Ctrl/Shift binds never falsely self-cast.
        /// </summary>
        public bool IsSelfCastActiveFor(InputBind triggerBind, Keyboard kb, Mouse mouse)
        {
            if (selfCastBind.IsEmpty || triggerBind.IsEmpty || triggerBind == selfCastBind)
                return false;
            if (triggerBind.Alt && (selfCastBind.Key == Key.LeftAlt || selfCastBind.Key == Key.RightAlt))
                return false;
            if (triggerBind.Ctrl && (selfCastBind.Key == Key.LeftCtrl || selfCastBind.Key == Key.RightCtrl))
                return false;
            if (triggerBind.Shift && (selfCastBind.Key == Key.LeftShift || selfCastBind.Key == Key.RightShift))
                return false;
            return selfCastBind.IsHeldRaw(kb, mouse);
        }
    }
}
