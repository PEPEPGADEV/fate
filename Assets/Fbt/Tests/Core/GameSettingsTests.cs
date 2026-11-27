using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Fbt.Core.Tests
{
    public sealed class GameSettingsTests
    {
        static Type FindViewType(string fullName) =>
            AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType(fullName))
                .First(t => t != null);

        static Type FindInputKeyType() =>
            AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("UnityEngine.InputSystem.Key"))
                .First(t => t != null);

        sealed class MemoryStore
        {
            public readonly Dictionary<string, int> Data = new Dictionary<string, int>();
            public int SaveCount;
            public int GetInt(string key, int def) => Data.TryGetValue(key, out int v) ? v : def;
            public void SetInt(string key, int val) => Data[key] = val;
            public void Save() => SaveCount++;
        }

        static (object settings, MemoryStore store) CreateSettings(Dictionary<string, int> seed = null)
        {
            var settingsType = FindViewType("Fbt.View.GameSettings");
            var store = new MemoryStore();
            if (seed != null)
                foreach (var kv in seed) store.Data[kv.Key] = kv.Value;

            var ctor = settingsType.GetConstructor(
                BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                new[] { typeof(Func<string, int, int>), typeof(Action<string, int>), typeof(Action) },
                null);
            var settings = ctor.Invoke(new object[]
            {
                (Func<string, int, int>)store.GetInt,
                (Action<string, int>)store.SetInt,
                (Action)store.Save,
            });
            return (settings, store);
        }

        static object KeyValue(string name) => Enum.Parse(FindInputKeyType(), name);

        [Test]
        public void DefaultsAndClamping_MatchSpec()
        {
            var (s, _) = CreateSettings();
            var t = s.GetType();

            Assert.AreEqual(100, t.GetProperty("MasterVolumePercent").GetValue(s));
            Assert.AreEqual(100, t.GetProperty("SfxVolumePercent").GetValue(s));
            Assert.AreEqual(100, t.GetProperty("MusicVolumePercent").GetValue(s));
            Assert.AreEqual(100, t.GetProperty("CameraDistancePercent").GetValue(s));
            Assert.AreEqual(40, t.GetProperty("CameraSmoothPercent").GetValue(s));
            Assert.AreEqual(0.08f, (float)t.GetProperty("CameraSmoothTime").GetValue(s), 0.0001f);
            Assert.AreEqual(true, t.GetProperty("CameraShake").GetValue(s));
            Assert.AreEqual(true, t.GetProperty("AutoRepeatRightMouse").GetValue(s));
            Assert.AreEqual(true, t.GetProperty("ShowHealthBars").GetValue(s));
            Assert.AreEqual(false, t.GetProperty("ShowPerformanceStats").GetValue(s));

            t.GetProperty("MasterVolumePercent").SetValue(s, 999);
            Assert.AreEqual(100, t.GetProperty("MasterVolumePercent").GetValue(s));
            t.GetProperty("MasterVolumePercent").SetValue(s, -50);
            Assert.AreEqual(0, t.GetProperty("MasterVolumePercent").GetValue(s));

            t.GetProperty("CameraDistancePercent").SetValue(s, 5);
            Assert.AreEqual(15, t.GetProperty("CameraDistancePercent").GetValue(s));
            t.GetProperty("CameraDistancePercent").SetValue(s, 500);
            Assert.AreEqual(200, t.GetProperty("CameraDistancePercent").GetValue(s));

            t.GetProperty("FpsLimit").SetValue(s, 77);
            Assert.AreEqual(0, t.GetProperty("FpsLimit").GetValue(s));
            t.GetProperty("FpsLimit").SetValue(s, 144);
            Assert.AreEqual(144, t.GetProperty("FpsLimit").GetValue(s));
        }

        [Test]
        public void Rebinding_SwapsConflictsAndRejectsEscape()
        {
            var (s, _) = CreateSettings();
            var t = s.GetType();
            var rebindSlot = t.GetMethod("RebindSlot");
            var rebindAction = t.GetMethod("RebindAction");
            var getSlot = t.GetMethod("GetSlotKey");
            var actionType = FindViewType("Fbt.View.ActionBinding");

            Assert.IsFalse((bool)rebindSlot.Invoke(s, new[] { (object)0, KeyValue("Escape") }));
            Assert.IsFalse((bool)rebindSlot.Invoke(s, new[] { (object)0, KeyValue("None") }));
            Assert.AreEqual(KeyValue("Q"), getSlot.Invoke(s, new object[] { 0 }));

            // Rebinding slot 0 (Q) to W swaps slot 1 to Q.
            Assert.IsTrue((bool)rebindSlot.Invoke(s, new[] { (object)0, KeyValue("W") }));
            Assert.AreEqual(KeyValue("W"), getSlot.Invoke(s, new object[] { 0 }));
            Assert.AreEqual(KeyValue("Q"), getSlot.Invoke(s, new object[] { 1 }));

            // Rebinding AttackMove (A) to slot 0's current key (W) swaps slot 0 to A.
            var attackMove = Enum.Parse(actionType, "AttackMove");
            Assert.IsTrue((bool)rebindAction.Invoke(s, new[] { attackMove, KeyValue("W") }));
            Assert.AreEqual(KeyValue("W"), t.GetProperty("AttackMoveKey").GetValue(s));
            Assert.AreEqual(KeyValue("A"), getSlot.Invoke(s, new object[] { 0 }));
        }

        [Test]
        public void Persistence_PreservesLegacyKeysAndResetsToDefaults()
        {
            var seed = new Dictionary<string, int>
            {
                ["Fbt.MasterVolumePercent"] = 65,
                ["Fbt.CameraDistancePercent"] = 140,
            };
            var (s, store) = CreateSettings(seed);
            var t = s.GetType();

            Assert.AreEqual(65, t.GetProperty("MasterVolumePercent").GetValue(s));
            Assert.AreEqual(140, t.GetProperty("CameraDistancePercent").GetValue(s));

            t.GetProperty("SfxVolumePercent").SetValue(s, 45);
            t.GetProperty("ShowPerformanceStats").SetValue(s, true);
            t.GetMethod("RebindSlot").Invoke(s, new[] { (object)0, KeyValue("Digit1") });

            // Reload from the same backing store.
            var (reloaded, _) = CreateSettings(store.Data);
            Assert.AreEqual(45, t.GetProperty("SfxVolumePercent").GetValue(reloaded));
            Assert.AreEqual(true, t.GetProperty("ShowPerformanceStats").GetValue(reloaded));
            Assert.AreEqual(KeyValue("Digit1"), t.GetMethod("GetSlotKey").Invoke(reloaded, new object[] { 0 }));

            // Reset restores defaults and saves.
            t.GetMethod("ResetToDefaults").Invoke(s, null);
            Assert.AreEqual(100, t.GetProperty("MasterVolumePercent").GetValue(s));
            Assert.AreEqual(100, t.GetProperty("CameraDistancePercent").GetValue(s));
            Assert.AreEqual(KeyValue("Q"), t.GetMethod("GetSlotKey").Invoke(s, new object[] { 0 }));
            Assert.GreaterOrEqual(store.SaveCount, 1);
        }

        [Test]
        public void GameHudUxml_HasAllSettingsElements()
        {
            string uxmlPath = Path.GetFullPath(Path.Combine(Application.dataPath, "Fbt/View/Resources/Hud/GameHud.uxml"));
            Assert.IsTrue(File.Exists(uxmlPath), "Missing GameHud.uxml");
            var doc = XDocument.Load(uxmlPath);
            var names = new HashSet<string>(doc.Descendants()
                .Select(e => (string)e.Attribute("name"))
                .Where(n => !string.IsNullOrEmpty(n)));

            string[] required =
            {
                "settings-button", "perf-stats", "lobby-settings", "open-settings",
                "controls-panel", "controls-abilities", "controls-attack",
                "settings-overlay", "settings-close-x", "settings-reset", "settings-close",
                "tab-controls", "tab-game", "tab-audio", "tab-video",
                "page-controls", "page-game", "page-audio", "page-video",
                "bind-slot-0", "bind-slot-1", "bind-slot-2", "bind-slot-3",
                "bind-slot-4", "bind-slot-5", "bind-slot-6", "bind-slot-7",
                "bind-attack-move", "bind-match-menu", "bind-hint",
                "opt-auto-repeat-rmb", "opt-wheel-zoom",
                "opt-camera-distance", "opt-camera-smooth", "opt-camera-shake",
                "opt-health-bars", "opt-controls-hint", "opt-perf-stats",
                "opt-master-volume", "opt-sfx-volume", "opt-music-volume", "opt-audio-bg",
                "opt-display-mode", "opt-resolution", "opt-vsync", "opt-fps-limit",
                "opt-texture-quality", "opt-aa", "opt-shadows", "opt-post-processing",
            };

            var missing = required.Where(r => !names.Contains(r)).ToArray();
            Assert.IsEmpty(missing, "Missing elements in GameHud.uxml: " + string.Join(", ", missing));
        }
    }
}
