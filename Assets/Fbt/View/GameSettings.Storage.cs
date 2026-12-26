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
    public sealed partial class GameSettings
    {
        public void Load()
        {
            if (getInt(KeySlotOrderDotaV1, 0) == 0)
            {
                bool hasLegacySlots = false;
                for (int s = 3; s <= 5; s++)
                {
                    if (getString(KeySlotBindStrPrefix + s, null) != null
                        || getInt(KeySlotPrefix + s, 0) != 0
                        || getInt(KeySlotCastPrefix + s, 0) != 0)
                    {
                        hasLegacySlots = true;
                        break;
                    }
                }
                if (hasLegacySlots)
                {
                    // Migrate saved Q W E R D F T G binds/cast modes to Dota order Q W E D F R T G.
                    var oldR = LoadLegacySlotBind(3, Key.R);
                    var oldD = LoadLegacySlotBind(4, Key.D);
                    var oldF = LoadLegacySlotBind(5, Key.F);
                    int castR = getInt(KeySlotCastPrefix + 3, (int)CastMode.Inherit);
                    int castD = getInt(KeySlotCastPrefix + 4, (int)CastMode.Inherit);
                    int castF = getInt(KeySlotCastPrefix + 5, (int)CastMode.Inherit);

                    PersistSlotBind(3, oldD);
                    PersistSlotBind(4, oldF);
                    PersistSlotBind(5, oldR);
                    setInt(KeySlotCastPrefix + 3, castD);
                    setInt(KeySlotCastPrefix + 4, castF);
                    setInt(KeySlotCastPrefix + 5, castR);
                }
                setInt(KeySlotOrderDotaV1, 1);
                saveStore();
            }

            for (int i = 0; i < SlotCount; i++)
            {
                string raw = getString(KeySlotBindStrPrefix + i, null);
                if (raw != null && InputBind.TryParse(raw, out var parsed))
                {
                    slotBinds[i] = parsed;
                }
                else
                {
                    var loaded = (Key)getInt(KeySlotPrefix + i, (int)DefaultSlotKeys[i]);
                    slotBinds[i] = IsBindableKey(loaded) ? InputBind.FromKey(loaded) : DefaultSlotBinds[i];
                }
                slotCastModes[i] = ClampRawCastMode((CastMode)getInt(KeySlotCastPrefix + i, (int)CastMode.Inherit));
            }

            for (int i = 0; i < ItemSlotCount; i++)
            {
                string raw = getString(KeyItemBindStrPrefix + i, null);
                if (raw != null && InputBind.TryParse(raw, out var parsed))
                    itemBinds[i] = parsed;
                else
                    itemBinds[i] = DefaultItemBinds[i];
                itemCastModes[i] = ClampRawCastMode((CastMode)getInt(KeyItemCastPrefix + i, (int)CastMode.Inherit));
            }

            for (int i = 0; i < firstPersonBinds.Length; i++)
            {
                string raw = getString(KeyFirstPersonBindStrPrefix + (FirstPersonBinding)i, null);
                if (raw != null && InputBind.TryParseFirstPerson(raw, out var parsed))
                    firstPersonBinds[i] = parsed;
                else
                    firstPersonBinds[i] = DefaultFirstPersonBinds[i];
            }

            attackMoveBind = LoadActionBind(KeyAttackMoveStr, KeyAttackMove, Key.A, DefaultAttackMoveBind);
            attackMoveCastMode = ClampRawCastMode((CastMode)getInt(KeyAttackMoveCastMode, (int)CastMode.Normal));
            stopBind = LoadActionBind(KeyStopStr, null, Key.None, DefaultStopBind);
            cameraCenterBind = LoadActionBind(KeyCameraCenterStr, null, Key.None, DefaultCameraCenterBind);
            cameraToggleBind = LoadActionBind(KeyCameraToggleStr, null, Key.None, DefaultCameraToggleBind);
            matchMenuBind = LoadActionBind(KeyMatchMenuStr, KeyMatchMenu, Key.F10, DefaultMatchMenuBind);
            switchControlBind = LoadActionBind(KeySwitchControlStr, KeySwitchControl, Key.Tab, DefaultSwitchControlBind);
            selectHeroBind = LoadActionBind(KeySelectHeroStr, null, Key.None, DefaultSelectHeroBind);
            selectMasterBind = LoadActionBind(KeySelectMasterStr, null, Key.None, DefaultSelectMasterBind);
            scoreboardBind = LoadActionBind(KeyScoreboardStr, null, Key.None, DefaultScoreboardBind);
            pauseMatchBind = LoadActionBind(KeyPauseMatchStr, null, Key.None, DefaultPauseMatchBind);
            pingBind = LoadActionBind(KeyPingStr, null, Key.None, DefaultPingBind);
            drawStoryBind = LoadActionBind(KeyDrawStoryStr, null, Key.None, DefaultDrawStoryBind);
            removePortalBind = LoadActionBind(KeyRemovePortalStr, null, Key.None, DefaultRemovePortalBind);
            severedHandBind = LoadActionBind(KeySeveredHandStr, null, Key.None, DefaultSeveredHandBind);
            shopBind = LoadActionBind(KeyShopStr, null, Key.None, DefaultShopBind);
            quickBuyBind = LoadActionBind(KeyQuickBuyStr, null, Key.None, DefaultQuickBuyBind);
            stickyBuyBind = LoadActionBind(KeyStickyBuyStr, null, Key.None, DefaultStickyBuyBind);
            stickyBuy2Bind = LoadActionBind(KeyStickyBuy2Str, null, Key.None, DefaultStickyBuy2Bind);
            stickyBuy3Bind = LoadActionBind(KeyStickyBuy3Str, null, Key.None, DefaultStickyBuy3Bind);
            shopPinnedItemsRaw = getString(KeyShopPinnedItems, null);
            string rawSelfCast = getString(KeySelfCastStr, null);
            selfCastBind = rawSelfCast != null && InputBind.TryParseSelfCast(rawSelfCast, out var parsedSelfCast)
                ? parsedSelfCast
                : DefaultSelfCastBind;
            SyncLegacyKeyFields();

            defaultCastMode = ClampGlobalCastMode((CastMode)getInt(KeyDefaultCastMode, (int)CastMode.Quick));
            holdChargeRelease = getInt(KeyHoldChargeRelease, 0) != 0;
            rightClickCancelsAim = getInt(KeyRightClickCancelsAim, 0) != 0;
            cancelActionOnlyWithStop = getInt(KeyCancelActionOnlyWithStop, 0) != 0;
            autoRepeatRightMouse = getInt(KeyAutoRepeatRmb, 1) != 0;
            groundZoneInteractByAttackClick = getInt(KeyGroundZoneInteractByAttackClick, 0) != 0;
            int rawTrackInteract = getInt(KeyGroundTrackInteractByAttackClick, -1);
            if (rawTrackInteract < 0)
            {
                groundTrackInteractByAttackClick = groundZoneInteractByAttackClick;
                setInt(KeyGroundTrackInteractByAttackClick, groundTrackInteractByAttackClick ? 1 : 0);
            }
            else
            {
                groundTrackInteractByAttackClick = rawTrackInteract != 0;
            }
            lockCommandBookWhenFull = getInt(KeyLockCommandBookWhenFull, 0) != 0;
            wheelCameraZoom = getInt(KeyWheelZoom, 1) != 0;

            if (getInt(KeyCameraMobaV1, 0) == 0)
            {
                setInt(KeyCameraLock, 0);
                setInt(KeyEdgePanWidth, DefaultEdgePanWidth);
                setInt(KeyCameraMobaV1, 1);
                saveStore();
            }
            cameraLock = getInt(KeyCameraLock, 0) != 0;
            edgePan = getInt(KeyEdgePan, 1) != 0;
            edgePanWidth = SnapStep(Mathf.Clamp(getInt(KeyEdgePanWidth, DefaultEdgePanWidth), MinEdgeWidth, MaxEdgeWidth), 2);
            freeCameraSpeed = SnapStep(Mathf.Clamp(getInt(KeyFreeCameraSpeed, 3000), MinFreeCameraSpeed, MaxFreeCameraSpeed), 250);
            cameraDistancePercent = Mathf.Clamp(getInt(KeyCameraDistance, 100), MinCameraDistance, MaxCameraDistance);
            cameraSmoothPercent = Mathf.Clamp(getInt(KeyCameraSmooth, 40), 0, 100);
            cameraShake = getInt(KeyCameraShake, 1) != 0;
            firstPersonSensitivityPercent = SnapStep(
                Mathf.Clamp(getInt(KeyFirstPersonSensitivity, DefaultFirstPersonSensitivity), MinFirstPersonSensitivity, MaxFirstPersonSensitivity), 5);
            firstPersonReticle = ClampFirstPersonReticle((FirstPersonReticleStyle)getInt(KeyFirstPersonReticle, (int)FirstPersonReticleStyle.Dot));
            firstPersonKnife = ClampFirstPersonKnife((FirstPersonKnifeStyle)getInt(KeyFirstPersonKnife, (int)FirstPersonKnifeStyle.Butterfly));
            firstPersonKnifeSkin = ClampFirstPersonKnifeSkin((FirstPersonKnifeSkin)getInt(KeyFirstPersonKnifeSkin, (int)FirstPersonKnifeSkin.Vanilla));
            firstPersonGloveSkin = ClampFirstPersonGloveSkin((FirstPersonGloveSkin)getInt(KeyFirstPersonGloveSkin, (int)FirstPersonGloveSkin.CrimsonWeave));
            firstPersonJumpSound = getInt(KeyFirstPersonJumpSound, 1) != 0;
            firstPersonReticleTelemetry = getInt(KeyFirstPersonReticleTelemetry, 1) != 0;
            firstPersonMaster = getInt(KeyFirstPersonMaster, 0) != 0;
            firstPersonMinimapBottom = getInt(KeyFirstPersonMinimapBottom, 0) != 0;

            hoverHighlight = getInt(KeyHoverHighlight, 1) != 0;
            rangeOnHover = getInt(KeyRangeOnHover, 1) != 0;
            rangeOnAim = getInt(KeyRangeOnAim, 1) != 0;
            aoeOnAim = getInt(KeyAoeOnAim, 1) != 0;
            selectionRings = getInt(KeySelectionRings, 1) != 0;
            showBarNumbers = getInt(KeyBarNumbers, 1) != 0;

            showHealthBars = getInt(KeyHealthBars, 1) != 0;
            ownHealthBarColorRgb = ClampColorRgb(getInt(KeyOwnHealthBarColor, ThemeDefaultColorRgb));
            allyHealthBarColorRgb = ClampColorRgb(getInt(KeyAllyHealthBarColor, ThemeDefaultColorRgb));
            enemyHealthBarColorRgb = ClampColorRgb(getInt(KeyEnemyHealthBarColor, ThemeDefaultColorRgb));
            allyHealthBarMatchesOwn = getInt(KeyAllyHealthBarMatchesOwn, 0) != 0;
            healthBarPaletteVersion++;
            showCombatText = getInt(KeyCombatText, 1) != 0;
            showControlsHint = getInt(KeyControlsHint, 1) != 0;
            showPerformanceStats = getInt(KeyPerfStats, 0) != 0;
            showShopQuickBuy = getInt(KeyShowShopQuickBuy, 1) != 0;
            showShopPinned = getInt(KeyShowShopPinned, 1) != 0;
            shopQuickBuyCollapsed = getInt(KeyShopQuickBuyCollapsed, 0) != 0;
            uiScalePercent = SnapStep(Mathf.Clamp(getInt(KeyUiScale, 100), MinUiScale, MaxUiScale), 5);
            uiStyle = ClampUiStyle((HudVisualStyle)getInt(KeyUiStyle, (int)HudVisualStyle.Grimoire));

            masterVolumePercent = Mathf.Clamp(getInt(KeyMasterVolume, 100), 0, 100);
            sfxVolumePercent = Mathf.Clamp(getInt(KeySfxVolume, 100), 0, 100);
            musicVolumePercent = Mathf.Clamp(getInt(KeyMusicVolume, 100), 0, 100);
            interfaceVolumePercent = Mathf.Clamp(getInt(KeyInterfaceVolume, 80), 0, 100);
            uiClicksEnabled = getInt(KeyUiClicks, 1) != 0;
            audioInBackground = getInt(KeyAudioBg, 1) != 0;

            musicEnabled = getInt(KeyMusicEnabled, 1) != 0;
            musicShuffle = getInt(KeyMusicShuffle, 1) != 0;
            musicRepeat = getInt(KeyMusicRepeat, 0) != 0;

            displayMode = ClampDisplayMode((FullScreenMode)getInt(KeyDisplayMode, (int)FullScreenMode.FullScreenWindow));
            resolutionWidth = Mathf.Max(0, getInt(KeyResWidth, 0));
            resolutionHeight = Mathf.Max(0, getInt(KeyResHeight, 0));
            vSync = getInt(KeyVSync, 0) != 0;
            fpsLimit = SnapFpsLimit(getInt(KeyFpsLimit, 0));
            renderScalePercent = SnapStep(Mathf.Clamp(getInt(KeyRenderScale, 100), MinRenderScale, MaxRenderScale), 5);
            textureQuality = Mathf.Clamp(getInt(KeyTextureQuality, 0), 0, 2);
            antiAliasing = Mathf.Clamp(getInt(KeyAntiAliasing, 0), 0, 5);
            int legacyShadowBool = getInt(KeyShadows, 1);
            shadowQuality = Mathf.Clamp(getInt(KeyShadowQuality, legacyShadowBool != 0 ? 2 : 0), 0, 2);
            ssao = getInt(KeySsao, 1) != 0;
            postProcessing = getInt(KeyPostProcessing, 1) != 0;
            vfxLightingQuality = Mathf.Clamp(getInt(KeyVfxLightingQuality, 2), 0, 3);
        }

        InputBind LoadLegacySlotBind(int slotIndex, Key legacyDefault)
        {
            string raw = getString(KeySlotBindStrPrefix + slotIndex, null);
            if (raw != null && InputBind.TryParse(raw, out var parsed))
                return parsed;
            var loaded = (Key)getInt(KeySlotPrefix + slotIndex, (int)legacyDefault);
            return IsBindableKey(loaded) ? InputBind.FromKey(loaded) : InputBind.FromKey(legacyDefault);
        }

        InputBind LoadActionBind(string strKey, string legacyIntKey, Key legacyDefault, InputBind defaultBind)
        {
            string raw = getString(strKey, null);
            if (raw != null && InputBind.TryParse(raw, out var parsed))
                return parsed;
            if (!string.IsNullOrEmpty(legacyIntKey))
            {
                var loaded = (Key)getInt(legacyIntKey, (int)legacyDefault);
                if (IsBindableKey(loaded)) return InputBind.FromKey(loaded);
            }
            return defaultBind;
        }


        static readonly string[] AllTabIds =
        {
            "control", "keys", "heroes", "firstperson", "camera", "selection", "graphics", "sound", "music", "interface",
        };

        public void ResetTab(string tabId)
        {
            if (Array.IndexOf(AllTabIds, tabId) < 0)
                return;

            ResetTabSilent(tabId);
            if (tabId == "sound") ApplyAudio(lastFocused);
            saveStore();
            Changed?.Invoke();
        }

        public void ResetToDefaults()
        {
            for (int i = 0; i < AllTabIds.Length; i++)
                ResetTabSilent(AllTabIds[i]);
            ApplyAudio(lastFocused);
            saveStore();
            Changed?.Invoke();
        }

        void ResetTabSilent(string tabId)
        {
            switch (tabId)
            {
                case "control":
                    defaultCastMode = CastMode.Quick; setInt(KeyDefaultCastMode, (int)defaultCastMode);
                    holdChargeRelease = false; setInt(KeyHoldChargeRelease, 0);
                    rightClickCancelsAim = false; setInt(KeyRightClickCancelsAim, 0);
                    cancelActionOnlyWithStop = false; setInt(KeyCancelActionOnlyWithStop, 0);
                    autoRepeatRightMouse = true; setInt(KeyAutoRepeatRmb, 1);
                    break;
                case "keys":
                    for (int i = 0; i < SlotCount; i++)
                    {
                        slotBinds[i] = DefaultSlotBinds[i];
                        PersistSlotBind(i, slotBinds[i]);
                        slotCastModes[i] = CastMode.Inherit;
                        setInt(KeySlotCastPrefix + i, (int)CastMode.Inherit);
                    }
                    for (int i = 0; i < ItemSlotCount; i++)
                    {
                        itemBinds[i] = DefaultItemBinds[i];
                        setString(KeyItemBindStrPrefix + i, itemBinds[i].ToString());
                        itemCastModes[i] = CastMode.Inherit;
                        setInt(KeyItemCastPrefix + i, (int)CastMode.Inherit);
                    }
                    WriteActionBind(ActionBinding.AttackMove, DefaultAttackMoveBind);
                    attackMoveCastMode = CastMode.Normal;
                    setInt(KeyAttackMoveCastMode, (int)CastMode.Normal);
                    WriteActionBind(ActionBinding.Stop, DefaultStopBind);
                    WriteActionBind(ActionBinding.CameraCenter, DefaultCameraCenterBind);
                    WriteActionBind(ActionBinding.CameraToggle, DefaultCameraToggleBind);
                    WriteActionBind(ActionBinding.MatchMenu, DefaultMatchMenuBind);
                    WriteActionBind(ActionBinding.SwitchControl, DefaultSwitchControlBind);
                    WriteActionBind(ActionBinding.SelectHero, DefaultSelectHeroBind);
                    WriteActionBind(ActionBinding.SelectMaster, DefaultSelectMasterBind);
                    WriteActionBind(ActionBinding.Scoreboard, DefaultScoreboardBind);
                    WriteActionBind(ActionBinding.PauseMatch, DefaultPauseMatchBind);
                    WriteActionBind(ActionBinding.Ping, DefaultPingBind);
                    WriteActionBind(ActionBinding.SelfCast, DefaultSelfCastBind);
                    WriteActionBind(ActionBinding.Shop, DefaultShopBind);
                    WriteActionBind(ActionBinding.QuickBuy, DefaultQuickBuyBind);
                    WriteActionBind(ActionBinding.StickyBuy, DefaultStickyBuyBind);
                    WriteActionBind(ActionBinding.StickyBuy2, DefaultStickyBuy2Bind);
                    WriteActionBind(ActionBinding.StickyBuy3, DefaultStickyBuy3Bind);
                    SyncLegacyKeyFields();
                    break;
                case "heroes":
                    groundZoneInteractByAttackClick = false; setInt(KeyGroundZoneInteractByAttackClick, 0);
                    groundTrackInteractByAttackClick = false; setInt(KeyGroundTrackInteractByAttackClick, 0);
                    lockCommandBookWhenFull = false; setInt(KeyLockCommandBookWhenFull, 0);
                    WriteActionBind(ActionBinding.DrawStory, DefaultDrawStoryBind);
                    WriteActionBind(ActionBinding.RemovePortal, DefaultRemovePortalBind);
                    WriteActionBind(ActionBinding.SeveredHand, DefaultSeveredHandBind);
                    SyncLegacyKeyFields();
                    break;
                case "firstperson":
                    for (int i = 0; i < firstPersonBinds.Length; i++)
                    {
                        firstPersonBinds[i] = DefaultFirstPersonBinds[i];
                        setString(KeyFirstPersonBindStrPrefix + (FirstPersonBinding)i, firstPersonBinds[i].ToString());
                    }
                    firstPersonSensitivityPercent = DefaultFirstPersonSensitivity; setInt(KeyFirstPersonSensitivity, DefaultFirstPersonSensitivity);
                    firstPersonReticle = FirstPersonReticleStyle.Dot; setInt(KeyFirstPersonReticle, (int)FirstPersonReticleStyle.Dot);
                    firstPersonKnife = FirstPersonKnifeStyle.Butterfly; setInt(KeyFirstPersonKnife, (int)FirstPersonKnifeStyle.Butterfly);
                    firstPersonKnifeSkin = FirstPersonKnifeSkin.Vanilla; setInt(KeyFirstPersonKnifeSkin, (int)FirstPersonKnifeSkin.Vanilla);
                    firstPersonGloveSkin = FirstPersonGloveSkin.CrimsonWeave; setInt(KeyFirstPersonGloveSkin, (int)FirstPersonGloveSkin.CrimsonWeave);
                    firstPersonJumpSound = true; setInt(KeyFirstPersonJumpSound, 1);
                    firstPersonReticleTelemetry = true; setInt(KeyFirstPersonReticleTelemetry, 1);
                    firstPersonMaster = false; setInt(KeyFirstPersonMaster, 0);
                    firstPersonMinimapBottom = false; setInt(KeyFirstPersonMinimapBottom, 0);
                    break;
                case "camera":
                    cameraDistancePercent = 100; setInt(KeyCameraDistance, 100);
                    cameraLock = false; setInt(KeyCameraLock, 0);
                    wheelCameraZoom = true; setInt(KeyWheelZoom, 1);
                    edgePan = true; setInt(KeyEdgePan, 1);
                    edgePanWidth = DefaultEdgePanWidth; setInt(KeyEdgePanWidth, DefaultEdgePanWidth);
                    freeCameraSpeed = 3000; setInt(KeyFreeCameraSpeed, 3000);
                    cameraSmoothPercent = 40; setInt(KeyCameraSmooth, 40);
                    cameraShake = true; setInt(KeyCameraShake, 1);
                    break;
                case "selection":
                    hoverHighlight = true; setInt(KeyHoverHighlight, 1);
                    rangeOnHover = true; setInt(KeyRangeOnHover, 1);
                    rangeOnAim = true; setInt(KeyRangeOnAim, 1);
                    aoeOnAim = true; setInt(KeyAoeOnAim, 1);
                    selectionRings = true; setInt(KeySelectionRings, 1);
                    showHealthBars = true; setInt(KeyHealthBars, 1);
                    ownHealthBarColorRgb = ThemeDefaultColorRgb; setInt(KeyOwnHealthBarColor, ThemeDefaultColorRgb);
                    allyHealthBarColorRgb = ThemeDefaultColorRgb; setInt(KeyAllyHealthBarColor, ThemeDefaultColorRgb);
                    enemyHealthBarColorRgb = ThemeDefaultColorRgb; setInt(KeyEnemyHealthBarColor, ThemeDefaultColorRgb);
                    allyHealthBarMatchesOwn = false; setInt(KeyAllyHealthBarMatchesOwn, 0);
                    healthBarPaletteVersion++;
                    showBarNumbers = true; setInt(KeyBarNumbers, 1);
                    showCombatText = true; setInt(KeyCombatText, 1);
                    break;
                case "graphics":
                    displayMode = FullScreenMode.FullScreenWindow; setInt(KeyDisplayMode, (int)displayMode);
                    resolutionWidth = 0; setInt(KeyResWidth, 0);
                    resolutionHeight = 0; setInt(KeyResHeight, 0);
                    vSync = false; setInt(KeyVSync, 0);
                    fpsLimit = 0; setInt(KeyFpsLimit, 0);
                    renderScalePercent = 100; setInt(KeyRenderScale, 100);
                    textureQuality = 0; setInt(KeyTextureQuality, 0);
                    antiAliasing = 0; setInt(KeyAntiAliasing, 0);
                    shadowQuality = 2; setInt(KeyShadowQuality, 2); setInt(KeyShadows, 1);
                    ssao = true; setInt(KeySsao, 1);
                    postProcessing = true; setInt(KeyPostProcessing, 1);
                    vfxLightingQuality = 2; setInt(KeyVfxLightingQuality, 2);
                    break;
                case "sound":
                    masterVolumePercent = 100; setInt(KeyMasterVolume, 100);
                    sfxVolumePercent = 100; setInt(KeySfxVolume, 100);
                    musicVolumePercent = 100; setInt(KeyMusicVolume, 100);
                    interfaceVolumePercent = 80; setInt(KeyInterfaceVolume, 80);
                    uiClicksEnabled = true; setInt(KeyUiClicks, 1);
                    audioInBackground = true; setInt(KeyAudioBg, 1);
                    break;
                case "music":
                    musicVolumePercent = 100; setInt(KeyMusicVolume, 100);
                    musicEnabled = true; setInt(KeyMusicEnabled, 1);
                    musicShuffle = true; setInt(KeyMusicShuffle, 1);
                    musicRepeat = false; setInt(KeyMusicRepeat, 0);
                    break;
                case "interface":
                    uiScalePercent = 100; setInt(KeyUiScale, 100);
                    uiStyle = HudVisualStyle.Grimoire; setInt(KeyUiStyle, (int)HudVisualStyle.Grimoire);
                    showControlsHint = true; setInt(KeyControlsHint, 1);
                    showPerformanceStats = false; setInt(KeyPerfStats, 0);
                    showShopQuickBuy = true; setInt(KeyShowShopQuickBuy, 1);
                    showShopPinned = true; setInt(KeyShowShopPinned, 1);
                    shopQuickBuyCollapsed = false; setInt(KeyShopQuickBuyCollapsed, 0);
                    break;
            }
        }

        public void Save() => saveStore();


        static FullScreenMode ClampDisplayMode(FullScreenMode mode) => mode switch
        {
            FullScreenMode.ExclusiveFullScreen => FullScreenMode.ExclusiveFullScreen,
            FullScreenMode.FullScreenWindow => FullScreenMode.FullScreenWindow,
            FullScreenMode.Windowed => FullScreenMode.Windowed,
            _ => FullScreenMode.FullScreenWindow,
        };

        static CastMode ClampGlobalCastMode(CastMode mode) => mode switch
        {
            CastMode.Normal => CastMode.Normal,
            CastMode.Quick => CastMode.Quick,
            CastMode.QuickRelease => CastMode.QuickRelease,
            _ => CastMode.Quick,
        };

        static CastMode ClampRawCastMode(CastMode mode) => mode switch
        {
            CastMode.Inherit => CastMode.Inherit,
            CastMode.Normal => CastMode.Normal,
            CastMode.Quick => CastMode.Quick,
            CastMode.QuickRelease => CastMode.QuickRelease,
            _ => CastMode.Inherit,
        };

        static HudVisualStyle ClampUiStyle(HudVisualStyle style) => style switch
        {
            HudVisualStyle.Grimoire => HudVisualStyle.Grimoire,
            HudVisualStyle.Nocturne => HudVisualStyle.Nocturne,
            HudVisualStyle.Chaldea => HudVisualStyle.Chaldea,
            HudVisualStyle.NocturneCrimson => HudVisualStyle.NocturneCrimson,
            HudVisualStyle.NocturneSakura => HudVisualStyle.NocturneSakura,
            _ => HudVisualStyle.Grimoire,
        };

        static int SnapFpsLimit(int value)
        {
            if (value <= 0) return 0;
            for (int i = 0; i < FpsLimitChoices.Length; i++)
                if (FpsLimitChoices[i] == value) return value;
            if (value >= 30 && value <= 360 && value % 10 == 0) return value;
            return 0;
        }

        static int SnapStep(int value, int step) => step <= 1 ? value : Mathf.RoundToInt(value / (float)step) * step;

        static int ClampColorRgb(int rgb) => rgb < 0 ? ThemeDefaultColorRgb : (rgb & 0xFFFFFF);

        bool SetHealthBarColor(ref int field, int value, string key)
        {
            int clamped = ClampColorRgb(value);
            if (field == clamped) return false;
            field = clamped;
            healthBarPaletteVersion++;
            setInt(key, clamped);
            Changed?.Invoke();
            return true;
        }

        bool SetInt(ref int field, int value, string key)
        {
            if (field == value) return false;
            field = value;
            setInt(key, value);
            Changed?.Invoke();
            return true;
        }

        bool SetBool(ref bool field, bool value, string key)
        {
            if (field == value) return false;
            field = value;
            setInt(key, value ? 1 : 0);
            Changed?.Invoke();
            return true;
        }
    }
}
