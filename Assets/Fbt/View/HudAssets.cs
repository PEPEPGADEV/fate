using System.Collections.Generic;
using UnityEngine;
using UnityEngine.TextCore.Text;

namespace Fbt.View
{
    /// <summary>
    /// Centralized cached resource lookups for HUD textures and fonts so panels and modifier collectors
    /// never call <see cref="Resources.Load"/> per frame or keep duplicate dictionaries.
    /// </summary>
    internal static class HudAssets
    {
        static readonly Dictionary<string, Texture2D> TextureCache = new Dictionary<string, Texture2D>(64);
        static FontAsset serifFont;
        static bool serifFontLoaded;

        public static Texture2D LoadTexture(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (TextureCache.TryGetValue(resourcePath, out var cached))
                return cached;
            var loaded = Resources.Load<Texture2D>(resourcePath);
            TextureCache[resourcePath] = loaded;
            return loaded;
        }

        public static Texture2D LoadTextureFallback(string primaryPath, string fallbackPath) =>
            LoadTexture(primaryPath) ?? LoadTexture(fallbackPath);

        public static FontAsset LoadSerifFont()
        {
            if (!serifFontLoaded)
            {
                serifFontLoaded = true;
                serifFont = Resources.Load<FontAsset>("Hud/Fonts/PhilosopherBoldSDF");
            }
            return serifFont;
        }
    }

    /// <summary>
    /// Shared zero-GC HUD number/duration/gold/binding formatters replacing duplicate lookup tables across
    /// <see cref="HudModifiers"/>, <see cref="HeroPanel"/>, <see cref="UnitBars"/>, and visual descriptors.
    /// </summary>
    internal static class HudFormat
    {
        const int MaxCachedInt = 1024;
        const int MaxCachedTenth = 1000; // 0.0 .. 99.9
        static readonly string[] Ints = BuildInts(MaxCachedInt);
        static readonly string[] Tenths = BuildTenths(MaxCachedTenth, suffix: null);
        static readonly string[] WholeSecs = BuildWholeSecs(MaxCachedInt);
        static readonly string[] TenthSecs = BuildTenths(MaxCachedTenth, suffix: "с");

        static string[] BuildInts(int max)
        {
            var arr = new string[max + 1];
            for (int i = 0; i <= max; i++) arr[i] = i.ToString();
            return arr;
        }

        static string[] BuildWholeSecs(int max)
        {
            var arr = new string[max + 1];
            for (int i = 0; i <= max; i++) arr[i] = i + "с";
            return arr;
        }

        static string[] BuildTenths(int max, string suffix)
        {
            var arr = new string[max + 1];
            for (int i = 0; i <= max; i++)
            {
                int whole = i / 10;
                int frac = i % 10;
                arr[i] = suffix != null ? $"{whole}.{frac}{suffix}" : $"{whole}.{frac}";
            }
            return arr;
        }

        public static string Int(int value) =>
            (uint)value <= MaxCachedInt ? Ints[value] : value.ToString();

        public static string Tenth(float seconds)
        {
            int tenths = Mathf.Max(0, Mathf.CeilToInt(seconds * 10f - 1e-4f));
            return (uint)tenths <= MaxCachedTenth ? Tenths[tenths] : (tenths * 0.1f).ToString("0.0");
        }

        public static string WholeSec(int seconds) =>
            (uint)seconds <= MaxCachedInt ? WholeSecs[seconds] : seconds + "с";

        public static string TenthSec(float seconds)
        {
            int tenths = Mathf.Max(0, Mathf.CeilToInt(seconds * 10f - 1e-4f));
            return (uint)tenths <= MaxCachedTenth ? TenthSecs[tenths] : (tenths * 0.1f).ToString("0.0") + "с";
        }

        public static string CooldownTimer(float seconds)
        {
            if (seconds < 10f) return Tenth(seconds);
            return Int(Mathf.CeilToInt(seconds - 1e-4f));
        }

        public static string Gold(int amount) => amount.ToString("N0").Replace(',', ' ');

        public static string AttackMoveHint()
        {
            string k = GameSettings.Current.GetActionBind(ActionBinding.AttackMove).FormatShort();
            if (string.IsNullOrEmpty(k)) k = "A";
            return GameSettings.Current.GetEffectiveAttackMoveCastMode() == CastMode.Normal ? $"{k} + ЛКМ" : k;
        }
    }
}
