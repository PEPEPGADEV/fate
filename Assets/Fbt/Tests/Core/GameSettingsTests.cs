using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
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
            public readonly Dictionary<string, string> Strings = new Dictionary<string, string>();
            public int SaveCount;
            public int GetInt(string key, int def) => Data.TryGetValue(key, out int v) ? v : def;
            public void SetInt(string key, int val) => Data[key] = val;
            public string GetString(string key, string def) => Strings.TryGetValue(key, out string v) ? v : def;
            public void SetString(string key, string val) => Strings[key] = val;
            public void Save() => SaveCount++;
        }

        static (object settings, MemoryStore store) CreateSettings(
            Dictionary<string, int> seed = null,
            Dictionary<string, string> stringSeed = null)
        {
            var settingsType = FindViewType("Fbt.View.GameSettings");
            var store = new MemoryStore();
            if (seed != null)
                foreach (var kv in seed) store.Data[kv.Key] = kv.Value;
            if (stringSeed != null)
                foreach (var kv in stringSeed) store.Strings[kv.Key] = kv.Value;

            var ctor = settingsType.GetConstructor(
                BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                new[]
                {
                    typeof(Func<string, int, int>),
                    typeof(Action<string, int>),
                    typeof(Func<string, string, string>),
                    typeof(Action<string, string>),
                    typeof(Action),
                },
                null);
            var settings = ctor.Invoke(new object[]
            {
                (Func<string, int, int>)store.GetInt,
                (Action<string, int>)store.SetInt,
                (Func<string, string, string>)store.GetString,
                (Action<string, string>)store.SetString,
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
            var castModeType = FindViewType("Fbt.View.CastMode");

            Assert.AreEqual(100, t.GetProperty("MasterVolumePercent").GetValue(s));
            Assert.AreEqual(100, t.GetProperty("SfxVolumePercent").GetValue(s));
            Assert.AreEqual(100, t.GetProperty("MusicVolumePercent").GetValue(s));
            Assert.AreEqual(80, t.GetProperty("InterfaceVolumePercent").GetValue(s));
            Assert.AreEqual(true, t.GetProperty("UiClicksEnabled").GetValue(s));
            Assert.AreEqual(100, t.GetProperty("CameraDistancePercent").GetValue(s));
            Assert.AreEqual(40, t.GetProperty("CameraSmoothPercent").GetValue(s));
            Assert.AreEqual(0.08f, (float)t.GetProperty("CameraSmoothTime").GetValue(s), 0.0001f);
            Assert.AreEqual(true, t.GetProperty("CameraShake").GetValue(s));
            Assert.AreEqual(false, t.GetProperty("CameraLock").GetValue(s));
            Assert.AreEqual(true, t.GetProperty("EdgePan").GetValue(s));
            Assert.AreEqual(20, t.GetProperty("EdgePanWidth").GetValue(s));
            Assert.AreEqual(3000, t.GetProperty("FreeCameraSpeed").GetValue(s));
            Assert.AreEqual(true, t.GetProperty("AutoRepeatRightMouse").GetValue(s));
            Assert.AreEqual(false, t.GetProperty("RightClickCancelsAim").GetValue(s));
            Assert.AreEqual(Enum.Parse(castModeType, "Quick"), t.GetProperty("DefaultCastMode").GetValue(s));
            Assert.AreEqual(true, t.GetProperty("HoverHighlight").GetValue(s));
            Assert.AreEqual(true, t.GetProperty("RangeOnHover").GetValue(s));
            Assert.AreEqual(true, t.GetProperty("RangeOnAim").GetValue(s));
            Assert.AreEqual(true, t.GetProperty("AoeOnAim").GetValue(s));
            Assert.AreEqual(true, t.GetProperty("SelectionRings").GetValue(s));
            Assert.AreEqual(true, t.GetProperty("ShowHealthBars").GetValue(s));
            Assert.AreEqual(true, t.GetProperty("ShowBarNumbers").GetValue(s));
            Assert.AreEqual(true, t.GetProperty("ShowCombatText").GetValue(s));
            Assert.AreEqual(false, t.GetProperty("ShowPerformanceStats").GetValue(s));
            Assert.AreEqual(100, t.GetProperty("RenderScalePercent").GetValue(s));
            Assert.AreEqual(2, t.GetProperty("ShadowQuality").GetValue(s));
            Assert.AreEqual(true, t.GetProperty("Ssao").GetValue(s));
            Assert.AreEqual(100, t.GetProperty("UiScalePercent").GetValue(s));
            Assert.AreEqual(true, t.GetProperty("MusicEnabled").GetValue(s));
            Assert.AreEqual(true, t.GetProperty("MusicShuffle").GetValue(s));
            Assert.AreEqual(false, t.GetProperty("MusicRepeat").GetValue(s));

            var actionType = FindViewType("Fbt.View.ActionBinding");
            var getActionBind = t.GetMethod("GetActionBind");
            Assert.AreEqual("F1", getActionBind.Invoke(s, new[] { Enum.Parse(actionType, "SelectHero") }).ToString());
            Assert.AreEqual("F2", getActionBind.Invoke(s, new[] { Enum.Parse(actionType, "SelectMaster") }).ToString());
            Assert.AreEqual("Backquote", getActionBind.Invoke(s, new[] { Enum.Parse(actionType, "Scoreboard") }).ToString());
            Assert.AreEqual("F9", getActionBind.Invoke(s, new[] { Enum.Parse(actionType, "PauseMatch") }).ToString());

            var bindType = FindViewType("Fbt.View.InputBind");
            var formatDisplay = bindType.GetMethod("FormatDisplay");
            Assert.AreEqual("`", formatDisplay.Invoke(getActionBind.Invoke(s, new[] { Enum.Parse(actionType, "Scoreboard") }), null));
            Assert.AreEqual(6, (int)t.GetField("ItemSlotCount").GetValue(null));
            var getItemBind = t.GetMethod("GetItemBind");
            var getRawItemMode = t.GetMethod("GetRawItemCastMode");
            var inheritMode = Enum.Parse(castModeType, "Inherit");
            for (int i = 0; i < 6; i++)
            {
                Assert.AreEqual((i + 1).ToString(), formatDisplay.Invoke(getItemBind.Invoke(s, new object[] { i }), null));
                Assert.AreEqual(inheritMode, getRawItemMode.Invoke(s, new object[] { i }));
            }
            var normalMode = Enum.Parse(castModeType, "Normal");
            Assert.AreEqual(normalMode, t.GetProperty("AttackMoveCastMode").GetValue(s));
            Assert.AreEqual(normalMode, t.GetMethod("GetEffectiveAttackMoveCastMode").Invoke(s, null));

            t.GetProperty("MasterVolumePercent").SetValue(s, 999);
            Assert.AreEqual(100, t.GetProperty("MasterVolumePercent").GetValue(s));
            t.GetProperty("MasterVolumePercent").SetValue(s, -50);
            Assert.AreEqual(0, t.GetProperty("MasterVolumePercent").GetValue(s));

            t.GetProperty("CameraDistancePercent").SetValue(s, 5);
            Assert.AreEqual(15, t.GetProperty("CameraDistancePercent").GetValue(s));
            t.GetProperty("CameraDistancePercent").SetValue(s, 500);
            Assert.AreEqual(200, t.GetProperty("CameraDistancePercent").GetValue(s));

            t.GetProperty("RenderScalePercent").SetValue(s, 10);
            Assert.AreEqual(50, t.GetProperty("RenderScalePercent").GetValue(s));
            t.GetProperty("UiScalePercent").SetValue(s, 200);
            Assert.AreEqual(150, t.GetProperty("UiScalePercent").GetValue(s));

            t.GetProperty("FpsLimit").SetValue(s, 77);
            Assert.AreEqual(0, t.GetProperty("FpsLimit").GetValue(s));
            t.GetProperty("FpsLimit").SetValue(s, 144);
            Assert.AreEqual(144, t.GetProperty("FpsLimit").GetValue(s));
            t.GetProperty("FpsLimit").SetValue(s, 240);
            Assert.AreEqual(240, t.GetProperty("FpsLimit").GetValue(s));
        }

        [Test]
        public void InputBind_ParsesFormatsModifiersAndMouse()
        {
            var bindType = FindViewType("Fbt.View.InputBind");
            var mouseType = FindViewType("Fbt.View.BindMouseButton");
            var fromKey = bindType.GetMethod("FromKey");
            var fromMouse = bindType.GetMethod("FromMouse");
            var tryParse = bindType.GetMethod("TryParse");
            var formatDisplay = bindType.GetMethod("FormatDisplay");
            var formatShort = bindType.GetMethod("FormatShort");

            var altQ = fromKey.Invoke(null, new[] { KeyValue("Q"), (object)false, true, false });
            Assert.AreEqual("Alt+Q", altQ.ToString());
            Assert.AreEqual("Alt+Q", formatDisplay.Invoke(altQ, null));
            Assert.AreEqual("A-Q", formatShort.Invoke(altQ, null));

            var mouse4Ctrl = fromMouse.Invoke(null, new[] { Enum.Parse(mouseType, "Back"), (object)true, false, false });
            Assert.AreEqual("Ctrl+Mouse4", mouse4Ctrl.ToString());
            Assert.AreEqual("C-M4", formatShort.Invoke(mouse4Ctrl, null));

            var wheelUp = fromMouse.Invoke(null, new[] { Enum.Parse(mouseType, "WheelUp"), (object)false, false, true });
            Assert.AreEqual("Shift+WheelUp", wheelUp.ToString());
            Assert.AreEqual("S-WU", formatShort.Invoke(wheelUp, null));

            var args = new object[] { "Ctrl+Alt+Mouse5", null };
            Assert.IsTrue((bool)tryParse.Invoke(null, args));
            Assert.AreEqual("Ctrl+Alt+Mouse5", args[1].ToString());
            Assert.AreEqual("C-A-M5", formatShort.Invoke(args[1], null));

            var empty = bindType.GetField("Empty").GetValue(null);
            Assert.AreEqual("—", formatDisplay.Invoke(empty, null));
            Assert.AreEqual("", formatShort.Invoke(empty, null));
        }

        [Test]
        public void Rebinding_RichConflictClearingCastModesAndResetTab()
        {
            var (s, store) = CreateSettings();
            var t = s.GetType();
            var bindType = FindViewType("Fbt.View.InputBind");
            var castModeType = FindViewType("Fbt.View.CastMode");
            var actionType = FindViewType("Fbt.View.ActionBinding");

            var fromKey = bindType.GetMethod("FromKey");
            var emptyBind = bindType.GetField("Empty").GetValue(null);
            var setSlotBind = t.GetMethod("SetSlotBind");
            var getSlotBind = t.GetMethod("GetSlotBind");
            var setActionBind = t.GetMethod("SetActionBind");
            var getActionBind = t.GetMethod("GetActionBind");
            var rebindSlot = t.GetMethod("RebindSlot");
            var rebindAction = t.GetMethod("RebindAction");
            var getSlot = t.GetMethod("GetSlotKey");

            // Legacy RebindSlot / RebindAction still swap conflicts and reject Escape/None.
            Assert.IsFalse((bool)rebindSlot.Invoke(s, new[] { (object)0, KeyValue("Escape") }));
            Assert.IsFalse((bool)rebindSlot.Invoke(s, new[] { (object)0, KeyValue("None") }));
            Assert.AreEqual(KeyValue("Q"), getSlot.Invoke(s, new object[] { 0 }));
            Assert.IsTrue((bool)rebindSlot.Invoke(s, new[] { (object)0, KeyValue("W") }));
            Assert.AreEqual(KeyValue("W"), getSlot.Invoke(s, new object[] { 0 }));
            Assert.AreEqual(KeyValue("Q"), getSlot.Invoke(s, new object[] { 1 }));

            var attackMove = Enum.Parse(actionType, "AttackMove");
            Assert.IsTrue((bool)rebindAction.Invoke(s, new[] { attackMove, KeyValue("W") }));
            Assert.AreEqual(KeyValue("W"), t.GetProperty("AttackMoveKey").GetValue(s));
            Assert.AreEqual(KeyValue("A"), getSlot.Invoke(s, new object[] { 0 }));

            // Rich SetSlotBind clears conflicting holder and returns displaced label.
            var spaceBind = fromKey.Invoke(null, new[] { KeyValue("Space"), (object)false, false, false });
            string displaced = (string)setSlotBind.Invoke(s, new[] { (object)2, spaceBind });
            Assert.AreEqual("Камера на героя", displaced);
            Assert.AreEqual(spaceBind, getSlotBind.Invoke(s, new object[] { 2 }));
            Assert.AreEqual(emptyBind, getActionBind.Invoke(s, new[] { Enum.Parse(actionType, "CameraCenter") }));

            // Unbind slot 2 with Empty.
            Assert.AreEqual("", (string)setSlotBind.Invoke(s, new[] { (object)2, emptyBind }));
            Assert.AreEqual(emptyBind, getSlotBind.Invoke(s, new object[] { 2 }));

            // Per-slot cast mode inheritance.
            var normal = Enum.Parse(castModeType, "Normal");
            var quickRelease = Enum.Parse(castModeType, "QuickRelease");
            t.GetProperty("DefaultCastMode").SetValue(s, normal);
            Assert.AreEqual(normal, t.GetMethod("GetEffectiveSlotCastMode").Invoke(s, new object[] { 0 }));
            t.GetMethod("SetCastMode").Invoke(s, new[] { (object)0, quickRelease });
            Assert.AreEqual(quickRelease, t.GetMethod("GetEffectiveSlotCastMode").Invoke(s, new object[] { 0 }));

            // Item binds, item cast modes, AttackMove cast mode, and Hero/Master separate binds.
            var setItemBind = t.GetMethod("SetItemBind");
            var getItemBind = t.GetMethod("GetItemBind");
            var f1Bind = fromKey.Invoke(null, new[] { KeyValue("F1"), (object)false, false, false });
            string itemDisplaced = (string)setItemBind.Invoke(s, new[] { (object)0, f1Bind });
            Assert.AreEqual("Выбрать героя", itemDisplaced);
            Assert.AreEqual("F1", getItemBind.Invoke(s, new object[] { 0 }).ToString());
            Assert.AreEqual(emptyBind, getActionBind.Invoke(s, new[] { Enum.Parse(actionType, "SelectHero") }));

            var quickMode = Enum.Parse(castModeType, "Quick");
            t.GetMethod("SetItemCastMode").Invoke(s, new[] { (object)0, quickMode });
            Assert.AreEqual(quickMode, t.GetMethod("GetEffectiveItemCastMode").Invoke(s, new object[] { 0 }));

            var inheritMode = Enum.Parse(castModeType, "Inherit");
            t.GetProperty("AttackMoveCastMode").SetValue(s, inheritMode);
            Assert.AreEqual(normal, t.GetMethod("GetEffectiveAttackMoveCastMode").Invoke(s, null));
            t.GetProperty("AttackMoveCastMode").SetValue(s, quickRelease);
            Assert.AreEqual(quickRelease, t.GetMethod("GetEffectiveAttackMoveCastMode").Invoke(s, null));

            // ResetTab resets only the requested tab (and sound resets MusicVolumePercent, camera leaves CameraLock false).
            t.GetProperty("MasterVolumePercent").SetValue(s, 35);
            t.GetProperty("MusicVolumePercent").SetValue(s, 20);
            t.GetMethod("ResetTab").Invoke(s, new object[] { "keys" });
            Assert.AreEqual("Q", getSlotBind.Invoke(s, new object[] { 0 }).ToString());
            Assert.AreEqual("Digit1", getItemBind.Invoke(s, new object[] { 0 }).ToString());
            Assert.AreEqual("F1", getActionBind.Invoke(s, new[] { Enum.Parse(actionType, "SelectHero") }).ToString());
            Assert.AreEqual("F2", getActionBind.Invoke(s, new[] { Enum.Parse(actionType, "SelectMaster") }).ToString());
            Assert.AreEqual("Backquote", getActionBind.Invoke(s, new[] { Enum.Parse(actionType, "Scoreboard") }).ToString());
            Assert.AreEqual("F9", getActionBind.Invoke(s, new[] { Enum.Parse(actionType, "PauseMatch") }).ToString());
            Assert.AreEqual("Space", getActionBind.Invoke(s, new[] { Enum.Parse(actionType, "CameraCenter") }).ToString());
            Assert.AreEqual(normal, t.GetProperty("AttackMoveCastMode").GetValue(s));
            Assert.AreEqual(35, t.GetProperty("MasterVolumePercent").GetValue(s));
            Assert.AreEqual(20, t.GetProperty("MusicVolumePercent").GetValue(s));

            t.GetMethod("ResetTab").Invoke(s, new object[] { "sound" });
            Assert.AreEqual(100, t.GetProperty("MasterVolumePercent").GetValue(s));
            Assert.AreEqual(100, t.GetProperty("MusicVolumePercent").GetValue(s));

            t.GetProperty("CameraLock").SetValue(s, true);
            t.GetMethod("ResetTab").Invoke(s, new object[] { "camera" });
            Assert.AreEqual(false, t.GetProperty("CameraLock").GetValue(s));
            Assert.GreaterOrEqual(store.SaveCount, 1);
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

            // Missing string key (null) falls back to default, while explicit empty string preserves unbind.
            var bindType = FindViewType("Fbt.View.InputBind");
            var formatDisplay = bindType.GetMethod("FormatDisplay");
            var (fresh, _) = CreateSettings(
                seed: null,
                stringSeed: new Dictionary<string, string> { ["Fbt.BindStr.Slot2"] = "" });
            Assert.AreEqual("Q", t.GetMethod("GetSlotBind").Invoke(fresh, new object[] { 0 }).ToString());
            Assert.AreEqual("—", formatDisplay.Invoke(t.GetMethod("GetSlotBind").Invoke(fresh, new object[] { 2 }), null));
            Assert.AreEqual("Tab", t.GetMethod("GetActionBind").Invoke(fresh, new[] { Enum.Parse(FindViewType("Fbt.View.ActionBinding"), "SwitchControl") }).ToString());
            Assert.AreEqual("1", formatDisplay.Invoke(t.GetMethod("GetItemBind").Invoke(fresh, new object[] { 0 }), null));

            // Reload from the same backing store.
            var (reloaded, _) = CreateSettings(store.Data, store.Strings);
            Assert.AreEqual(45, t.GetProperty("SfxVolumePercent").GetValue(reloaded));
            Assert.AreEqual(true, t.GetProperty("ShowPerformanceStats").GetValue(reloaded));
            Assert.AreEqual(KeyValue("Digit1"), t.GetMethod("GetSlotKey").Invoke(reloaded, new object[] { 0 }));

            // Reset restores defaults and saves.
            t.GetMethod("ResetToDefaults").Invoke(s, null);
            Assert.AreEqual(100, t.GetProperty("MasterVolumePercent").GetValue(s));
            Assert.AreEqual(100, t.GetProperty("CameraDistancePercent").GetValue(s));
            Assert.AreEqual(false, t.GetProperty("CameraLock").GetValue(s));
            Assert.AreEqual(KeyValue("Q"), t.GetMethod("GetSlotKey").Invoke(s, new object[] { 0 }));
            Assert.AreEqual("Digit1", t.GetMethod("GetItemBind").Invoke(s, new object[] { 0 }).ToString());
            Assert.GreaterOrEqual(store.SaveCount, 1);
        }

        [Test]
        public void MusicLibrary_PlaylistsNaturalSortId3AndVolumes()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "fbt_music_test_" + Guid.NewGuid().ToString("N"));
            string srcDir = Path.Combine(tempRoot, "src");
            Directory.CreateDirectory(srcDir);

            try
            {
                // Create synthetic mp3 files (track10, track2 with ID3v2.3 TIT2/TPE1) and an invalid .txt file.
                string mp3Two = Path.Combine(srcDir, "track2.mp3");
                string mp3Ten = Path.Combine(srcDir, "track10.mp3");
                string badTxt = Path.Combine(srcDir, "notes.txt");
                WriteFakeId3Mp3(mp3Two, "Thunder Theme", "Hero Band");
                File.WriteAllBytes(mp3Ten, new byte[] { 0xFF, 0xFB, 0x90, 0x00 });
                File.WriteAllText(badTxt, "not audio");

                var libType = FindViewType("Fbt.View.MusicLibrary");
                var trackType = FindViewType("Fbt.View.MusicTrackEntry");
                var delegateType = typeof(Func<>).MakeGenericType(typeof(IEnumerable<>).MakeGenericType(trackType));
                var ctor = libType.GetConstructor(
                    BindingFlags.Instance | BindingFlags.NonPublic,
                    null,
                    new[] { typeof(string), delegateType },
                    null);
                var lib = ctor.Invoke(new object[] { Path.Combine(tempRoot, "lib"), null });
                libType.GetMethod("Ensure").Invoke(lib, null);

                // Default playlist exists and cannot be removed.
                var playlists = (System.Collections.IList)libType.GetProperty("Playlists").GetValue(lib);
                Assert.AreEqual(1, playlists.Count);
                libType.GetMethod("Remove").Invoke(lib, new object[] { "default" });
                Assert.AreEqual(1, playlists.Count);

                // Add files: 2 added, 1 skipped.
                var addResult = libType.GetMethod("AddFiles").Invoke(lib, new object[] { new[] { mp3Ten, mp3Two, badTxt } });
                Assert.AreEqual(2, addResult.GetType().GetProperty("Added").GetValue(addResult));
                var skipped = (System.Collections.IList)addResult.GetType().GetProperty("Skipped").GetValue(addResult);
                Assert.AreEqual(1, skipped.Count);

                // Natural sort puts track2 before track10 and reads ID3 tags.
                var catalog = (System.Collections.IList)libType.GetProperty("Catalog").GetValue(lib);
                Assert.AreEqual(2, catalog.Count);
                Assert.AreEqual("user:track2.mp3", trackType.GetProperty("Id").GetValue(catalog[0]));
                Assert.AreEqual("Thunder Theme", trackType.GetProperty("Title").GetValue(catalog[0]));
                Assert.AreEqual("Hero Band", trackType.GetProperty("Artist").GetValue(catalog[0]));
                Assert.AreEqual("user:track10.mp3", trackType.GetProperty("Id").GetValue(catalog[1]));

                // Create/rename playlist, set volume, reload from disk.
                string listId = (string)libType.GetMethod("Create").Invoke(lib, new object[] { "Duel Mix" });
                libType.GetMethod("Rename").Invoke(lib, new object[] { listId, "Boss Mix" });
                libType.GetMethod("SetVolume").Invoke(lib, new object[] { "user:track2.mp3", 150f });
                Assert.AreEqual(150f, (float)libType.GetMethod("GetVolume").Invoke(lib, new object[] { "user:track2.mp3" }), 0.01f);
                var getLinearGain = libType.GetMethod("GetLinearGain");
                float gain100 = (float)getLinearGain.Invoke(lib, new object[] { "user:track10.mp3" });
                float gain150 = (float)getLinearGain.Invoke(lib, new object[] { "user:track2.mp3" });
                libType.GetMethod("SetVolume").Invoke(lib, new object[] { "user:track2.mp3", 200f });
                float gain200 = (float)getLinearGain.Invoke(lib, new object[] { "user:track2.mp3" });
                Assert.Greater(gain150, gain100);
                Assert.Greater(gain200, gain150);
                Assert.AreEqual(1f, gain200, 0.01f);
                libType.GetMethod("SetVolume").Invoke(lib, new object[] { "user:track2.mp3", 150f });

                var libReloaded = ctor.Invoke(new object[] { Path.Combine(tempRoot, "lib"), null });
                libType.GetMethod("Ensure").Invoke(libReloaded, null);
                Assert.AreEqual(listId, libType.GetProperty("Active").GetValue(libReloaded));
                Assert.AreEqual(150f, (float)libType.GetMethod("GetVolume").Invoke(libReloaded, new object[] { "user:track2.mp3" }), 0.01f);

                // Remove custom track deletes file and playlist membership.
                libType.GetMethod("RemoveCustom").Invoke(libReloaded, new object[] { "user:track10.mp3" });
                var reloadedCatalog = (System.Collections.IList)libType.GetProperty("Catalog").GetValue(libReloaded);
                Assert.AreEqual(1, reloadedCatalog.Count);
            }
            finally
            {
                if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
            }
        }

        static void WriteFakeId3Mp3(string path, string title, string artist)
        {
            byte[] Frame(string id, string text)
            {
                byte[] utf8 = Encoding.UTF8.GetBytes(text);
                byte[] frame = new byte[10 + 1 + utf8.Length];
                Encoding.ASCII.GetBytes(id, 0, 4, frame, 0);
                int size = 1 + utf8.Length;
                frame[4] = (byte)((size >> 24) & 0xFF);
                frame[5] = (byte)((size >> 16) & 0xFF);
                frame[6] = (byte)((size >> 8) & 0xFF);
                frame[7] = (byte)(size & 0xFF);
                frame[10] = 3; // UTF-8
                Buffer.BlockCopy(utf8, 0, frame, 11, utf8.Length);
                return frame;
            }

            byte[] f1 = Frame("TIT2", title);
            byte[] f2 = Frame("TPE1", artist);
            int payloadLen = f1.Length + f2.Length;
            byte[] header = new byte[10];
            header[0] = (byte)'I'; header[1] = (byte)'D'; header[2] = (byte)'3';
            header[3] = 3; // ID3v2.3
            header[6] = (byte)((payloadLen >> 21) & 0x7F);
            header[7] = (byte)((payloadLen >> 14) & 0x7F);
            header[8] = (byte)((payloadLen >> 7) & 0x7F);
            header[9] = (byte)(payloadLen & 0x7F);

            using var fs = File.Create(path);
            fs.Write(header, 0, header.Length);
            fs.Write(f1, 0, f1.Length);
            fs.Write(f2, 0, f2.Length);
            fs.Write(new byte[] { 0xFF, 0xFB, 0x90, 0x00 }, 0, 4);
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
                "settings-overlay", "settings-tabs", "settings-tab-title", "settings-note",
                "settings-body", "settings-content",
                "settings-reset-tab", "settings-reset", "settings-close", "settings-close-x",
                "tab-control", "tab-keys", "tab-camera", "tab-selection",
                "tab-graphics", "tab-sound", "tab-music", "tab-interface",
            };

            var missing = required.Where(r => !names.Contains(r)).ToArray();
            Assert.IsEmpty(missing, "Missing elements in GameHud.uxml: " + string.Join(", ", missing));
            Assert.IsTrue(names.Contains("test-heroes-section"), "Missing test-heroes-section in GameHud.uxml");

            string ussPath = Path.GetFullPath(Path.Combine(Application.dataPath, "Fbt/View/Resources/Hud/GameHud.uss"));
            string uss = File.ReadAllText(ussPath);
            Assert.IsFalse(uss.Contains(":last-child"), "GameHud.uss must not use unsupported :last-child pseudo-class.");
        }

        [Test]
        public void CameraMobaDefaults_MigratesLegacyLockAndComputesEdgePanAndConfinement()
        {
            var seed = new Dictionary<string, int>
            {
                ["Fbt.Camera.Lock"] = 1,
                ["Fbt.Camera.EdgeWidth"] = 8,
            };
            var (s, store) = CreateSettings(seed);
            var t = s.GetType();
            Assert.AreEqual(false, t.GetProperty("CameraLock").GetValue(s));
            Assert.AreEqual(20, t.GetProperty("EdgePanWidth").GetValue(s));
            Assert.AreEqual(1, store.GetInt("Fbt.Camera.MobaDefaultsV1", 0));

            t.GetProperty("CameraLock").SetValue(s, true);
            t.GetProperty("EdgePanWidth").SetValue(s, 12);
            var (reloaded, _) = CreateSettings(store.Data, store.Strings);
            Assert.AreEqual(true, t.GetProperty("CameraLock").GetValue(reloaded));
            Assert.AreEqual(12, t.GetProperty("EdgePanWidth").GetValue(reloaded));

            var camType = FindViewType("Fbt.View.FollowCamera");
            var computeEdgePan = camType.GetMethod("ComputeEdgePan", BindingFlags.NonPublic | BindingFlags.Static);
            var shouldConfine = camType.GetMethod("ShouldConfineCursor", BindingFlags.NonPublic | BindingFlags.Static);

            Vector3 Pan(float x, float y) =>
                (Vector3)computeEdgePan.Invoke(null, new object[] { new Vector2(x, y), 1600, 900, 20 });

            Assert.AreEqual(new Vector3(-1f, 0f, 0f), Pan(0f, 450f));
            Assert.AreEqual(new Vector3(1f, 0f, 0f), Pan(1600f, 450f));
            Assert.AreEqual(new Vector3(0f, 0f, -1f), Pan(800f, 0f));
            Assert.AreEqual(new Vector3(0f, 0f, 1f), Pan(800f, 900f));
            Assert.AreEqual(new Vector3(-1f, 0f, 1f), Pan(10f, 890f));
            Assert.AreEqual(Vector3.zero, Pan(800f, 450f));
            Assert.AreEqual(Vector3.zero, Pan(-5f, 450f));
            Assert.AreEqual(Vector3.zero, Pan(1605f, 450f));

            Assert.IsTrue((bool)shouldConfine.Invoke(null, new object[] { true, false, true, false, true }));
            Assert.IsFalse((bool)shouldConfine.Invoke(null, new object[] { false, false, true, false, true }));
            Assert.IsFalse((bool)shouldConfine.Invoke(null, new object[] { true, true, true, false, true }));
            Assert.IsFalse((bool)shouldConfine.Invoke(null, new object[] { true, false, false, false, true }));
            Assert.IsFalse((bool)shouldConfine.Invoke(null, new object[] { true, false, true, true, true }));
            Assert.IsFalse((bool)shouldConfine.Invoke(null, new object[] { true, false, true, false, false }));
        }
    }
}
