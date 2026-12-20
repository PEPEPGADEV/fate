using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Xml.Linq;
using Fbt.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Fbt.View.Tests
{
    public sealed class GameSettingsTests
    {
        static readonly ConstructorInfo SettingsCtor = typeof(GameSettings).GetConstructor(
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

        static readonly ConstructorInfo MusicLibraryCtor = typeof(MusicLibrary).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic,
            null,
            new[] { typeof(string), typeof(Func<IEnumerable<MusicTrackEntry>>) },
            null);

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

        static (GameSettings settings, MemoryStore store) CreateSettings(
            Dictionary<string, int> seed = null,
            Dictionary<string, string> stringSeed = null)
        {
            var store = new MemoryStore();
            if (seed != null)
                foreach (var kv in seed) store.Data[kv.Key] = kv.Value;
            if (stringSeed != null)
                foreach (var kv in stringSeed) store.Strings[kv.Key] = kv.Value;

            var settings = (GameSettings)SettingsCtor.Invoke(new object[]
            {
                (Func<string, int, int>)store.GetInt,
                (Action<string, int>)store.SetInt,
                (Func<string, string, string>)store.GetString,
                (Action<string, string>)store.SetString,
                (Action)store.Save,
            });
            return (settings, store);
        }

        static MusicLibrary CreateMusicLibrary(string rootFolder) =>
            (MusicLibrary)MusicLibraryCtor.Invoke(new object[] { rootFolder, null });

        [Test]
        public void DefaultsAndClamping_MatchSpec()
        {
            var (s, _) = CreateSettings();

            Assert.AreEqual(100, s.MasterVolumePercent);
            Assert.AreEqual(100, s.SfxVolumePercent);
            Assert.AreEqual(100, s.MusicVolumePercent);
            Assert.AreEqual(80, s.InterfaceVolumePercent);
            Assert.AreEqual(true, s.UiClicksEnabled);
            Assert.AreEqual(100, s.CameraDistancePercent);
            Assert.AreEqual(40, s.CameraSmoothPercent);
            Assert.AreEqual(0.08f, s.CameraSmoothTime, 0.0001f);
            Assert.AreEqual(true, s.CameraShake);
            Assert.AreEqual(false, s.CameraLock);
            Assert.AreEqual(true, s.EdgePan);
            Assert.AreEqual(20, s.EdgePanWidth);
            Assert.AreEqual(3000, s.FreeCameraSpeed);
            Assert.AreEqual(true, s.AutoRepeatRightMouse);
            Assert.AreEqual(false, s.GroundZoneInteractByAttackClick);
            Assert.AreEqual(false, s.LockCommandBookWhenFull);
            Assert.AreEqual(false, s.RightClickCancelsAim);
            Assert.AreEqual(false, s.CancelActionOnlyWithStop);
            Assert.AreEqual(CastMode.Quick, s.DefaultCastMode);
            Assert.AreEqual(true, s.HoverHighlight);
            Assert.AreEqual(true, s.RangeOnHover);
            Assert.AreEqual(true, s.RangeOnAim);
            Assert.AreEqual(true, s.AoeOnAim);
            Assert.AreEqual(true, s.SelectionRings);
            Assert.AreEqual(true, s.ShowHealthBars);
            Assert.AreEqual(true, s.ShowBarNumbers);
            Assert.AreEqual(true, s.ShowCombatText);
            Assert.AreEqual(false, s.ShowPerformanceStats);
            Assert.AreEqual(100, s.RenderScalePercent);
            Assert.AreEqual(2, s.ShadowQuality);
            Assert.AreEqual(true, s.Ssao);
            Assert.AreEqual(100, s.UiScalePercent);
            Assert.AreEqual(true, s.MusicEnabled);
            Assert.AreEqual(true, s.MusicShuffle);
            Assert.AreEqual(false, s.MusicRepeat);

            Assert.AreEqual("F1", s.GetActionBind(ActionBinding.SelectHero).ToString());
            Assert.AreEqual("F2", s.GetActionBind(ActionBinding.SelectMaster).ToString());
            Assert.AreEqual("Backquote", s.GetActionBind(ActionBinding.Scoreboard).ToString());
            Assert.AreEqual("F9", s.GetActionBind(ActionBinding.PauseMatch).ToString());
            Assert.AreEqual("S", s.GetActionBind(ActionBinding.Stop).ToString());
            Assert.AreEqual("C", s.GetActionBind(ActionBinding.RemovePortal).ToString());

            CollectionAssert.AreEqual(
                new[] { Key.Q, Key.W, Key.E, Key.D, Key.F, Key.R, Key.T, Key.G },
                s.SlotKeys,
                "Default slot order must match Dota layout Q W E D F R T G");

            Assert.AreEqual("`", s.GetActionBind(ActionBinding.Scoreboard).FormatDisplay());
            Assert.AreEqual(6, GameSettings.ItemSlotCount);
            for (int i = 0; i < 6; i++)
            {
                Assert.AreEqual((i + 1).ToString(), s.GetItemBind(i).FormatDisplay());
                Assert.AreEqual(CastMode.Inherit, s.GetRawItemCastMode(i));
            }
            Assert.AreEqual(CastMode.Normal, s.AttackMoveCastMode);
            Assert.AreEqual(CastMode.Normal, s.GetEffectiveAttackMoveCastMode());

            s.MasterVolumePercent = 999;
            Assert.AreEqual(100, s.MasterVolumePercent);
            s.MasterVolumePercent = -50;
            Assert.AreEqual(0, s.MasterVolumePercent);

            s.CameraDistancePercent = 5;
            Assert.AreEqual(15, s.CameraDistancePercent);
            s.CameraDistancePercent = 500;
            Assert.AreEqual(200, s.CameraDistancePercent);

            s.RenderScalePercent = 10;
            Assert.AreEqual(50, s.RenderScalePercent);
            s.UiScalePercent = 200;
            Assert.AreEqual(150, s.UiScalePercent);

            s.FpsLimit = 77;
            Assert.AreEqual(0, s.FpsLimit);
            s.FpsLimit = 144;
            Assert.AreEqual(144, s.FpsLimit);
            s.FpsLimit = 240;
            Assert.AreEqual(240, s.FpsLimit);
        }

        [Test]
        public void InputBind_ParsesFormatsModifiersAndMouse()
        {
            var altQ = InputBind.FromKey(Key.Q, ctrl: false, alt: true, shift: false);
            Assert.AreEqual("Alt+Q", altQ.ToString());
            Assert.AreEqual("Alt+Q", altQ.FormatDisplay());
            Assert.AreEqual("A-Q", altQ.FormatShort());

            var mouse4Ctrl = InputBind.FromMouse(BindMouseButton.Back, ctrl: true, alt: false, shift: false);
            Assert.AreEqual("Ctrl+Mouse4", mouse4Ctrl.ToString());
            Assert.AreEqual("C-M4", mouse4Ctrl.FormatShort());

            var wheelUp = InputBind.FromMouse(BindMouseButton.WheelUp, ctrl: false, alt: false, shift: true);
            Assert.AreEqual("Shift+WheelUp", wheelUp.ToString());
            Assert.AreEqual("S-WU", wheelUp.FormatShort());

            Assert.IsTrue(InputBind.TryParse("Ctrl+Alt+Mouse5", out var parsed));
            Assert.AreEqual("Ctrl+Alt+Mouse5", parsed.ToString());
            Assert.AreEqual("C-A-M5", parsed.FormatShort());

            Assert.AreEqual("—", InputBind.Empty.FormatDisplay());
            Assert.AreEqual("", InputBind.Empty.FormatShort());
        }

        [Test]
        public void Rebinding_RichConflictClearingCastModesAndResetTab()
        {
            var (s, store) = CreateSettings();

            // Legacy RebindSlot / RebindAction still swap conflicts and reject Escape/None.
            Assert.IsFalse(s.RebindSlot(0, Key.Escape));
            Assert.IsFalse(s.RebindSlot(0, Key.None));
            Assert.AreEqual(Key.Q, s.GetSlotKey(0));
            Assert.IsTrue(s.RebindSlot(0, Key.W));
            Assert.AreEqual(Key.W, s.GetSlotKey(0));
            Assert.AreEqual(Key.Q, s.GetSlotKey(1));

            Assert.IsTrue(s.RebindAction(ActionBinding.AttackMove, Key.W));
            Assert.AreEqual(Key.W, s.AttackMoveKey);
            Assert.AreEqual(Key.A, s.GetSlotKey(0));

            // Rich SetSlotBind clears conflicting holder and returns displaced label.
            var spaceBind = InputBind.FromKey(Key.Space);
            string displaced = s.SetSlotBind(2, spaceBind);
            Assert.AreEqual("Камера на героя", displaced);
            Assert.AreEqual(spaceBind, s.GetSlotBind(2));
            Assert.AreEqual(InputBind.Empty, s.GetActionBind(ActionBinding.CameraCenter));

            // Unbind slot 2 with Empty.
            Assert.AreEqual("", s.SetSlotBind(2, InputBind.Empty));
            Assert.AreEqual(InputBind.Empty, s.GetSlotBind(2));

            // Per-slot cast mode inheritance.
            s.DefaultCastMode = CastMode.Normal;
            Assert.AreEqual(CastMode.Normal, s.GetEffectiveSlotCastMode(0));
            s.SetCastMode(0, CastMode.QuickRelease);
            Assert.AreEqual(CastMode.QuickRelease, s.GetEffectiveSlotCastMode(0));

            // Item binds, item cast modes, AttackMove cast mode, and Hero/Master separate binds.
            var f1Bind = InputBind.FromKey(Key.F1);
            string itemDisplaced = s.SetItemBind(0, f1Bind);
            Assert.AreEqual("Выбрать героя", itemDisplaced);
            Assert.AreEqual("F1", s.GetItemBind(0).ToString());
            Assert.AreEqual(InputBind.Empty, s.GetActionBind(ActionBinding.SelectHero));

            s.SetItemCastMode(0, CastMode.Quick);
            Assert.AreEqual(CastMode.Quick, s.GetEffectiveItemCastMode(0));

            s.AttackMoveCastMode = CastMode.Inherit;
            Assert.AreEqual(CastMode.Normal, s.GetEffectiveAttackMoveCastMode());
            s.AttackMoveCastMode = CastMode.QuickRelease;
            Assert.AreEqual(CastMode.QuickRelease, s.GetEffectiveAttackMoveCastMode());

            // ResetTab resets only the requested tab (and sound resets MusicVolumePercent, camera leaves CameraLock false).
            s.MasterVolumePercent = 35;
            s.MusicVolumePercent = 20;
            s.ResetTab("keys");
            Assert.AreEqual("Q", s.GetSlotBind(0).ToString());
            Assert.AreEqual("Digit1", s.GetItemBind(0).ToString());
            Assert.AreEqual("F1", s.GetActionBind(ActionBinding.SelectHero).ToString());
            Assert.AreEqual("F2", s.GetActionBind(ActionBinding.SelectMaster).ToString());
            Assert.AreEqual("Backquote", s.GetActionBind(ActionBinding.Scoreboard).ToString());
            Assert.AreEqual("F9", s.GetActionBind(ActionBinding.PauseMatch).ToString());
            Assert.AreEqual("S", s.GetActionBind(ActionBinding.Stop).ToString());
            Assert.AreEqual("C", s.GetActionBind(ActionBinding.RemovePortal).ToString());

            CollectionAssert.AreEqual(
                new[] { Key.Q, Key.W, Key.E, Key.D, Key.F, Key.R, Key.T, Key.G },
                s.SlotKeys,
                "Default slot order must match Dota layout Q W E D F R T G");
            Assert.AreEqual("Space", s.GetActionBind(ActionBinding.CameraCenter).ToString());
            Assert.AreEqual(CastMode.Normal, s.AttackMoveCastMode);
            Assert.AreEqual(35, s.MasterVolumePercent);
            Assert.AreEqual(20, s.MusicVolumePercent);

            s.ResetTab("sound");
            Assert.AreEqual(100, s.MasterVolumePercent);
            Assert.AreEqual(100, s.MusicVolumePercent);

            s.CameraLock = true;
            s.ResetTab("camera");
            Assert.AreEqual(false, s.CameraLock);
            s.CancelActionOnlyWithStop = true;
            s.GroundZoneInteractByAttackClick = true;
            s.ResetTab("control");
            Assert.AreEqual(false, s.CancelActionOnlyWithStop);
            Assert.AreEqual(false, s.GroundZoneInteractByAttackClick);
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

            Assert.AreEqual(65, s.MasterVolumePercent);
            Assert.AreEqual(140, s.CameraDistancePercent);

            s.SfxVolumePercent = 45;
            s.ShowPerformanceStats = true;
            s.CancelActionOnlyWithStop = true;
            s.RebindSlot(0, Key.Digit1);

            // Missing string key (null) falls back to default, while explicit empty string preserves unbind.
            var (fresh, _) = CreateSettings(
                seed: null,
                stringSeed: new Dictionary<string, string> { ["Fbt.BindStr.Slot2"] = "" });
            Assert.AreEqual("Q", fresh.GetSlotBind(0).ToString());
            Assert.AreEqual("—", fresh.GetSlotBind(2).FormatDisplay());
            Assert.AreEqual("Tab", fresh.GetActionBind(ActionBinding.SwitchControl).ToString());
            Assert.AreEqual("1", fresh.GetItemBind(0).FormatDisplay());

            // Reload from the same backing store.
            var (reloaded, _) = CreateSettings(store.Data, store.Strings);
            Assert.AreEqual(45, reloaded.SfxVolumePercent);
            Assert.AreEqual(true, reloaded.ShowPerformanceStats);
            Assert.AreEqual(true, reloaded.CancelActionOnlyWithStop);
            Assert.AreEqual(Key.Digit1, reloaded.GetSlotKey(0));

            // Reset restores defaults and saves.
            s.ResetToDefaults();
            Assert.AreEqual(100, s.MasterVolumePercent);
            Assert.AreEqual(100, s.CameraDistancePercent);
            Assert.AreEqual(false, s.CameraLock);
            Assert.AreEqual(false, s.CancelActionOnlyWithStop);
            Assert.AreEqual(Key.Q, s.GetSlotKey(0));
            Assert.AreEqual("Digit1", s.GetItemBind(0).ToString());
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

                var lib = CreateMusicLibrary(Path.Combine(tempRoot, "lib"));
                lib.Ensure();

                // Default playlist exists and cannot be removed.
                Assert.AreEqual(1, lib.Playlists.Count);
                lib.Remove("default");
                Assert.AreEqual(1, lib.Playlists.Count);

                // Add files: 2 added, 1 skipped.
                var addResult = lib.AddFiles(new[] { mp3Ten, mp3Two, badTxt });
                Assert.AreEqual(2, addResult.Added);
                Assert.AreEqual(1, addResult.Skipped.Count);

                // Natural sort puts track2 before track10 and reads ID3 tags.
                Assert.AreEqual(2, lib.Catalog.Count);
                Assert.AreEqual("user:track2.mp3", lib.Catalog[0].Id);
                Assert.AreEqual("Thunder Theme", lib.Catalog[0].Title);
                Assert.AreEqual("Hero Band", lib.Catalog[0].Artist);
                Assert.AreEqual("user:track10.mp3", lib.Catalog[1].Id);

                // Create/rename playlist, set volume, reload from disk.
                string listId = lib.Create("Duel Mix");
                lib.Rename(listId, "Boss Mix");
                lib.SetVolume("user:track2.mp3", 150f);
                Assert.AreEqual(150f, lib.GetVolume("user:track2.mp3"), 0.01f);
                float gain100 = lib.GetLinearGain("user:track10.mp3");
                float gain150 = lib.GetLinearGain("user:track2.mp3");
                lib.SetVolume("user:track2.mp3", 200f);
                float gain200 = lib.GetLinearGain("user:track2.mp3");
                Assert.Greater(gain150, gain100);
                Assert.Greater(gain200, gain150);
                Assert.AreEqual(1f, gain200, 0.01f);
                lib.SetVolume("user:track2.mp3", 150f);

                var libReloaded = CreateMusicLibrary(Path.Combine(tempRoot, "lib"));
                libReloaded.Ensure();
                Assert.AreEqual(listId, libReloaded.Active);
                Assert.AreEqual(150f, libReloaded.GetVolume("user:track2.mp3"), 0.01f);

                // Remove custom track deletes file and playlist membership.
                typeof(MusicLibrary).GetMethod("RemoveCustom").Invoke(libReloaded, new object[] { "user:track10.mp3" });
                Assert.AreEqual(1, libReloaded.Catalog.Count);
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
                "tab-control", "tab-keys", "tab-firstperson", "tab-camera", "tab-selection",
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
            Assert.AreEqual(false, s.CameraLock);
            Assert.AreEqual(20, s.EdgePanWidth);
            Assert.AreEqual(1, store.GetInt("Fbt.Camera.MobaDefaultsV1", 0));

            s.CameraLock = true;
            s.EdgePanWidth = 12;
            var (reloaded, _) = CreateSettings(store.Data, store.Strings);
            Assert.AreEqual(true, reloaded.CameraLock);
            Assert.AreEqual(12, reloaded.EdgePanWidth);

            var camType = typeof(FollowCamera);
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

        [Test]
        public void SlotOrderDotaMigration_RotatesSavedSlotsAndCastModesOnce()
        {
            var (s, store) = CreateSettings(
                seed: new Dictionary<string, int>
                {
                    ["Fbt.CastMode.Slot3"] = (int)CastMode.Normal,
                    ["Fbt.CastMode.Slot4"] = (int)CastMode.QuickRelease,
                },
                stringSeed: new Dictionary<string, string>
                {
                    ["Fbt.BindStr.Slot3"] = "Space",
                    ["Fbt.BindStr.Slot4"] = "D",
                    ["Fbt.BindStr.Slot5"] = "",
                });

            Assert.AreEqual(1, store.GetInt("Fbt.Bind.SlotOrderDotaV1", 0));
            Assert.AreEqual("D", s.GetSlotBind(3).ToString(), "Old D (slot 4) moves to slot 3");
            Assert.AreEqual("", s.GetSlotBind(4).ToString(), "Old unbound F (slot 5) moves to slot 4");
            Assert.AreEqual("Space", s.GetSlotBind(5).ToString(), "Old custom R (slot 3) moves to slot 5");
            Assert.AreEqual(CastMode.QuickRelease, s.GetRawSlotCastMode(3));
            Assert.AreEqual(CastMode.Inherit, s.GetRawSlotCastMode(4));
            Assert.AreEqual(CastMode.Normal, s.GetRawSlotCastMode(5));

            // Reloading after migration keeps the new order without rotating a second time.
            var (reloaded, _) = CreateSettings(store.Data, store.Strings);
            Assert.AreEqual("D", reloaded.GetSlotBind(3).ToString());
            Assert.AreEqual("", reloaded.GetSlotBind(4).ToString());
            Assert.AreEqual("Space", reloaded.GetSlotBind(5).ToString());
            Assert.AreEqual(CastMode.QuickRelease, reloaded.GetRawSlotCastMode(3));
            Assert.AreEqual(CastMode.Normal, reloaded.GetRawSlotCastMode(5));
        }

        [Test]
        public void HealthBarColors_PersistenceAllyMatchesOwnHexParsingAndReset()
        {
            var (s, store) = CreateSettings();

            Assert.AreEqual(GameSettings.ThemeDefaultColorRgb, s.OwnHealthBarColorRgb);
            Assert.AreEqual(GameSettings.ThemeDefaultColorRgb, s.AllyHealthBarColorRgb);
            Assert.AreEqual(GameSettings.ThemeDefaultColorRgb, s.EnemyHealthBarColorRgb);
            Assert.IsFalse(s.AllyHealthBarMatchesOwn);

            // Default colors follow the active HudStyleSpec (Grimoire by default).
            var spec = HudStyleEngine.SpecFor(HudVisualStyle.Grimoire);
            Assert.AreEqual(spec.HealthFill, s.ResolveHealthBarColor(HealthBarTeam.Own, in spec, out bool ownCustom));
            Assert.IsFalse(ownCustom);
            Assert.AreEqual(spec.ManaFill, s.ResolveHealthBarColor(HealthBarTeam.Ally, in spec, out bool allyCustom));
            Assert.IsFalse(allyCustom);
            Assert.AreEqual(spec.EnemyFill, s.ResolveHealthBarColor(HealthBarTeam.Enemy, in spec, out bool enemyCustom));
            Assert.IsFalse(enemyCustom);

            // AllyHealthBarMatchesOwn with default own color makes ally resolve to own's theme HealthFill (not ManaFill).
            int ver = s.HealthBarPaletteVersion;
            s.AllyHealthBarMatchesOwn = true;
            Assert.Greater(s.HealthBarPaletteVersion, ver);
            Assert.AreEqual(spec.HealthFill, s.ResolveHealthBarColor(HealthBarTeam.Ally, in spec, out allyCustom));
            Assert.IsFalse(allyCustom);

            // Custom colors persist and AllyHealthBarMatchesOwn overrides ally without losing stored ally RGB.
            s.AllyHealthBarColorRgb = 0x28D4E6;
            s.OwnHealthBarColorRgb = 0xF2CC38;
            s.EnemyHealthBarColorRgb = 0xFF8C2A;
            Assert.AreEqual(0xF2CC38, s.GetEffectiveHealthBarColorRgb(HealthBarTeam.Ally));
            Assert.AreEqual(HudTheme.Hex(0xF2CC38), s.ResolveHealthBarColor(HealthBarTeam.Ally, in spec, out allyCustom));
            Assert.IsTrue(allyCustom);

            var (reloaded, _) = CreateSettings(store.Data, store.Strings);
            Assert.AreEqual(0xF2CC38, reloaded.OwnHealthBarColorRgb);
            Assert.AreEqual(0x28D4E6, reloaded.AllyHealthBarColorRgb);
            Assert.AreEqual(0xFF8C2A, reloaded.EnemyHealthBarColorRgb);
            Assert.IsTrue(reloaded.AllyHealthBarMatchesOwn);

            reloaded.AllyHealthBarMatchesOwn = false;
            Assert.AreEqual(0x28D4E6, reloaded.GetEffectiveHealthBarColorRgb(HealthBarTeam.Ally));
            Assert.AreEqual(HudTheme.Hex(0x28D4E6), reloaded.ResolveHealthBarColor(HealthBarTeam.Ally, in spec, out allyCustom));
            Assert.IsTrue(allyCustom);

            // HEX parsing and formatting round-trip.
            Assert.IsTrue(GameSettings.TryParseHexRgb("#a45cff", out int parsed));
            Assert.AreEqual(0xA45CFF, parsed);
            Assert.AreEqual("#A45CFF", GameSettings.FormatHexRgb(parsed));
            Assert.IsTrue(GameSettings.TryParseHexRgb(" 00FF10 ", out parsed));
            Assert.AreEqual(0x00FF10, parsed);
            Assert.IsFalse(GameSettings.TryParseHexRgb("#12345", out _));
            Assert.IsFalse(GameSettings.TryParseHexRgb("#ZZZZZZ", out _));

            // ResetTab("selection") restores all healthbar color settings to theme defaults.
            s.ResetTab("selection");
            Assert.AreEqual(GameSettings.ThemeDefaultColorRgb, s.OwnHealthBarColorRgb);
            Assert.AreEqual(GameSettings.ThemeDefaultColorRgb, s.AllyHealthBarColorRgb);
            Assert.AreEqual(GameSettings.ThemeDefaultColorRgb, s.EnemyHealthBarColorRgb);
            Assert.IsFalse(s.AllyHealthBarMatchesOwn);
        }

        [Test]
        public void FirstPersonBindings_DefaultsPersistenceIsolatedConflictsAndReset()
        {
            var (s, store) = CreateSettings();

            // Verify defaults match spec: Shift=E, LMB=Q, RMB=W, R=Reload, E=R(Highnoon), T=T, G=G, WASD=move, Alt=FreeCursor.
            Assert.AreEqual(InputBind.FromFirstPersonKey(Key.W), s.GetFirstPersonBind(FirstPersonBinding.MoveForward));
            Assert.AreEqual(InputBind.FromFirstPersonKey(Key.S), s.GetFirstPersonBind(FirstPersonBinding.MoveBack));
            Assert.AreEqual(InputBind.FromFirstPersonKey(Key.A), s.GetFirstPersonBind(FirstPersonBinding.MoveLeft));
            Assert.AreEqual(InputBind.FromFirstPersonKey(Key.D), s.GetFirstPersonBind(FirstPersonBinding.MoveRight));
            Assert.AreEqual(InputBind.FromMouse(BindMouseButton.Left), s.GetFirstPersonBind(FirstPersonBinding.Fire));
            Assert.AreEqual(InputBind.FromMouse(BindMouseButton.Right), s.GetFirstPersonBind(FirstPersonBinding.AltFire));
            Assert.AreEqual(InputBind.FromFirstPersonKey(Key.LeftShift), s.GetFirstPersonBind(FirstPersonBinding.Dash));
            Assert.AreEqual(InputBind.FromFirstPersonKey(Key.R), s.GetFirstPersonBind(FirstPersonBinding.Reload));
            Assert.AreEqual(InputBind.FromFirstPersonKey(Key.E), s.GetFirstPersonBind(FirstPersonBinding.Highnoon));
            Assert.AreEqual(InputBind.FromFirstPersonKey(Key.T), s.GetFirstPersonBind(FirstPersonBinding.Thunderer));
            Assert.AreEqual(InputBind.FromFirstPersonKey(Key.G), s.GetFirstPersonBind(FirstPersonBinding.Combo));
            Assert.AreEqual(InputBind.FromFirstPersonKey(Key.LeftAlt), s.GetFirstPersonBind(FirstPersonBinding.FreeCursor));
            Assert.AreEqual(InputBind.FromFirstPersonKey(Key.Space), s.GetFirstPersonBind(FirstPersonBinding.Jump));
            Assert.AreEqual(InputBind.FromFirstPersonKey(Key.Q), s.GetFirstPersonBind(FirstPersonBinding.SwitchWeapon));
            Assert.AreEqual(InputBind.FromFirstPersonKey(Key.F), s.GetFirstPersonBind(FirstPersonBinding.InspectWeapon));
            Assert.AreEqual(FirstPersonKnifeStyle.Butterfly, s.FirstPersonKnife);
            Assert.AreEqual(FirstPersonKnifeSkin.Vanilla, s.FirstPersonKnifeSkin);
            Assert.AreEqual(FirstPersonGloveSkin.CrimsonWeave, s.FirstPersonGloveSkin);
            Assert.IsTrue(s.FirstPersonJumpSound);
            Assert.IsTrue(s.FirstPersonReticleTelemetry);
            Assert.IsFalse(s.FirstPersonMaster);
            Assert.IsFalse(s.FirstPersonMinimapBottom);

            Assert.AreEqual("ЛКМ", s.GetFirstPersonBind(FirstPersonBinding.Fire).FormatShort());
            Assert.AreEqual("ПКМ", s.GetFirstPersonBind(FirstPersonBinding.AltFire).FormatShort());
            Assert.AreEqual("SHIFT", s.GetFirstPersonBind(FirstPersonBinding.Dash).FormatShort());
            Assert.AreEqual("SPC", s.GetFirstPersonBind(FirstPersonBinding.Jump).FormatShort());
            Assert.AreEqual("Q", s.GetFirstPersonBind(FirstPersonBinding.SwitchWeapon).FormatShort());
            Assert.AreEqual("F", s.GetFirstPersonBind(FirstPersonBinding.InspectWeapon).FormatShort());

            // Conflict resolution happens ONLY inside FirstPersonBinding, never touching MOBA binds.
            var mobaQBefore = s.GetSlotBind(0);
            string displaced = s.SetFirstPersonBind(FirstPersonBinding.Fire, InputBind.FromFirstPersonKey(Key.V));
            Assert.AreEqual("", displaced);
            Assert.AreEqual(mobaQBefore, s.GetSlotBind(0), "Rebinding FPS key must not clear MOBA Q slot.");

            string displacedSwitch = s.SetFirstPersonBind(FirstPersonBinding.Fire, InputBind.FromFirstPersonKey(Key.Q));
            Assert.IsNotEmpty(displacedSwitch, "Rebinding FPS Fire to Q must displace SwitchWeapon inside FPS binds.");
            Assert.AreEqual(mobaQBefore, s.GetSlotBind(0), "Rebinding FPS key to Q must still never clear MOBA Q slot.");

            string displacedInsideFp = s.SetFirstPersonBind(FirstPersonBinding.Dash, InputBind.FromFirstPersonKey(Key.E));
            Assert.IsNotEmpty(displacedInsideFp, "Conflicting FPS bind must displace previous FPS holder.");
            Assert.IsTrue(s.GetFirstPersonBind(FirstPersonBinding.Highnoon).IsEmpty);

            // Persistence roundtrip including standalone Shift/LMB/RMB, jump sound toggle, knife & skin choices + clamping.
            s.SetFirstPersonBind(FirstPersonBinding.Highnoon, InputBind.FromMouse(BindMouseButton.Left));
            s.SetFirstPersonBind(FirstPersonBinding.Reload, InputBind.FromFirstPersonKey(Key.LeftCtrl));
            s.SetFirstPersonBind(FirstPersonBinding.SwitchWeapon, InputBind.FromFirstPersonKey(Key.Digit3));
            s.FirstPersonSensitivityPercent = 145;
            s.FirstPersonReticle = FirstPersonReticleStyle.CrossDot;
            s.FirstPersonKnife = FirstPersonKnifeStyle.Skeleton;
            s.FirstPersonKnifeSkin = FirstPersonKnifeSkin.GammaDoppler;
            s.FirstPersonGloveSkin = FirstPersonGloveSkin.KingSnake;
            s.FirstPersonJumpSound = false;
            s.FirstPersonReticleTelemetry = false;
            s.FirstPersonMaster = true;
            s.FirstPersonMinimapBottom = true;

            var (reloaded, _) = CreateSettings(store.Data, store.Strings);
            Assert.AreEqual(InputBind.FromMouse(BindMouseButton.Left), reloaded.GetFirstPersonBind(FirstPersonBinding.Highnoon));
            Assert.AreEqual(InputBind.FromFirstPersonKey(Key.LeftCtrl), reloaded.GetFirstPersonBind(FirstPersonBinding.Reload));
            Assert.AreEqual(InputBind.FromFirstPersonKey(Key.Digit3), reloaded.GetFirstPersonBind(FirstPersonBinding.SwitchWeapon));
            Assert.AreEqual(145, reloaded.FirstPersonSensitivityPercent);
            Assert.AreEqual(FirstPersonReticleStyle.CrossDot, reloaded.FirstPersonReticle);
            Assert.AreEqual(FirstPersonKnifeStyle.Skeleton, reloaded.FirstPersonKnife);
            Assert.AreEqual(FirstPersonKnifeSkin.GammaDoppler, reloaded.FirstPersonKnifeSkin);
            Assert.AreEqual(FirstPersonGloveSkin.KingSnake, reloaded.FirstPersonGloveSkin);
            Assert.IsFalse(reloaded.FirstPersonJumpSound);
            Assert.IsFalse(reloaded.FirstPersonReticleTelemetry);
            Assert.IsTrue(reloaded.FirstPersonMaster);
            Assert.IsTrue(reloaded.FirstPersonMinimapBottom);

            reloaded.FirstPersonKnife = (FirstPersonKnifeStyle)99;
            Assert.AreEqual(FirstPersonKnifeStyle.Butterfly, reloaded.FirstPersonKnife);
            reloaded.FirstPersonKnife = (FirstPersonKnifeStyle)7;
            Assert.AreEqual(FirstPersonKnifeStyle.Butterfly, reloaded.FirstPersonKnife);
            reloaded.FirstPersonKnifeSkin = (FirstPersonKnifeSkin)99;
            Assert.AreEqual(FirstPersonKnifeSkin.Vanilla, reloaded.FirstPersonKnifeSkin);
            reloaded.FirstPersonGloveSkin = (FirstPersonGloveSkin)99;
            Assert.AreEqual(FirstPersonGloveSkin.CrimsonWeave, reloaded.FirstPersonGloveSkin);
            reloaded.FirstPersonGloveSkin = (FirstPersonGloveSkin)9;
            Assert.AreEqual(FirstPersonGloveSkin.CrimsonWeave, reloaded.FirstPersonGloveSkin);

            // Bowie, Shadow Daggers, Moto Spearmint & Hand Wraps Slaughter round-trip persistence.
            reloaded.FirstPersonKnife = FirstPersonKnifeStyle.Bowie;
            reloaded.FirstPersonGloveSkin = FirstPersonGloveSkin.MotoSpearmint;
            Assert.AreEqual(FirstPersonKnifeStyle.Bowie, reloaded.FirstPersonKnife);
            Assert.AreEqual(FirstPersonGloveSkin.MotoSpearmint, reloaded.FirstPersonGloveSkin);

            var (reloadedBowie, bowieStore) = CreateSettings(new Dictionary<string, int>
            {
                ["Fbt.Camera.FirstPersonKnifeStyle"] = (int)FirstPersonKnifeStyle.Bowie,
                ["Fbt.Camera.FirstPersonGloveSkin"] = (int)FirstPersonGloveSkin.MotoSpearmint,
            });
            Assert.AreEqual(FirstPersonKnifeStyle.Bowie, reloadedBowie.FirstPersonKnife);
            Assert.AreEqual(FirstPersonGloveSkin.MotoSpearmint, reloadedBowie.FirstPersonGloveSkin);

            reloadedBowie.FirstPersonKnife = FirstPersonKnifeStyle.ShadowDaggers;
            reloadedBowie.FirstPersonGloveSkin = FirstPersonGloveSkin.HandWrapsSlaughter;
            var (reloadedPush, _) = CreateSettings(bowieStore.Data, bowieStore.Strings);
            Assert.AreEqual(FirstPersonKnifeStyle.ShadowDaggers, reloadedPush.FirstPersonKnife);
            Assert.AreEqual(FirstPersonGloveSkin.HandWrapsSlaughter, reloadedPush.FirstPersonGloveSkin);

            var (clampedHigh, _) = CreateSettings(new Dictionary<string, int>
            {
                ["Fbt.Camera.FirstPersonKnifeStyle"] = 99,
                ["Fbt.Camera.FirstPersonKnifeSkin"] = 99,
                ["Fbt.Camera.FirstPersonGloveSkin"] = 99,
            });
            Assert.AreEqual(FirstPersonKnifeStyle.Butterfly, clampedHigh.FirstPersonKnife);
            Assert.AreEqual(FirstPersonKnifeSkin.Vanilla, clampedHigh.FirstPersonKnifeSkin);
            Assert.AreEqual(FirstPersonGloveSkin.CrimsonWeave, clampedHigh.FirstPersonGloveSkin);
            var (clampedNeg, _) = CreateSettings(new Dictionary<string, int>
            {
                ["Fbt.Camera.FirstPersonKnifeStyle"] = -1,
                ["Fbt.Camera.FirstPersonKnifeSkin"] = -1,
                ["Fbt.Camera.FirstPersonGloveSkin"] = -1,
            });
            Assert.AreEqual(FirstPersonKnifeStyle.Butterfly, clampedNeg.FirstPersonKnife);
            Assert.AreEqual(FirstPersonKnifeSkin.Vanilla, clampedNeg.FirstPersonKnifeSkin);
            Assert.AreEqual(FirstPersonGloveSkin.CrimsonWeave, clampedNeg.FirstPersonGloveSkin);
            var (seededNewMax, _) = CreateSettings(new Dictionary<string, int>
            {
                ["Fbt.Camera.FirstPersonKnifeStyle"] = (int)FirstPersonKnifeStyle.ShadowDaggers,
                ["Fbt.Camera.FirstPersonKnifeSkin"] = (int)FirstPersonKnifeSkin.TigerTooth,
                ["Fbt.Camera.FirstPersonGloveSkin"] = (int)FirstPersonGloveSkin.HandWrapsSlaughter,
            });
            Assert.AreEqual(FirstPersonKnifeStyle.ShadowDaggers, seededNewMax.FirstPersonKnife);
            Assert.AreEqual(FirstPersonKnifeSkin.TigerTooth, seededNewMax.FirstPersonKnifeSkin);
            Assert.AreEqual(FirstPersonGloveSkin.HandWrapsSlaughter, seededNewMax.FirstPersonGloveSkin);

            // ResetTab("firstperson") restores defaults without touching MOBA slot binds.
            s.SetSlotBind(0, InputBind.FromKey(Key.Z));
            s.ResetTab("firstperson");
            Assert.AreEqual(InputBind.FromMouse(BindMouseButton.Left), s.GetFirstPersonBind(FirstPersonBinding.Fire));
            Assert.AreEqual(InputBind.FromFirstPersonKey(Key.LeftShift), s.GetFirstPersonBind(FirstPersonBinding.Dash));
            Assert.AreEqual(InputBind.FromFirstPersonKey(Key.Q), s.GetFirstPersonBind(FirstPersonBinding.SwitchWeapon));
            Assert.AreEqual(InputBind.FromFirstPersonKey(Key.F), s.GetFirstPersonBind(FirstPersonBinding.InspectWeapon));
            Assert.AreEqual(GameSettings.DefaultFirstPersonSensitivity, s.FirstPersonSensitivityPercent);
            Assert.AreEqual(FirstPersonReticleStyle.Dot, s.FirstPersonReticle);
            Assert.AreEqual(FirstPersonKnifeStyle.Butterfly, s.FirstPersonKnife);
            Assert.AreEqual(FirstPersonKnifeSkin.Vanilla, s.FirstPersonKnifeSkin);
            Assert.AreEqual(FirstPersonGloveSkin.CrimsonWeave, s.FirstPersonGloveSkin);
            Assert.IsTrue(s.FirstPersonJumpSound);
            Assert.IsTrue(s.FirstPersonReticleTelemetry);
            Assert.IsFalse(s.FirstPersonMaster);
            Assert.IsFalse(s.FirstPersonMinimapBottom);
            Assert.AreEqual(InputBind.FromKey(Key.Z), s.GetSlotBind(0));
        }

        [Test]
        public void HudChrome_AllowModifierClicks_EnablesAltCtrlShiftActivatorsOnButtons()
        {
            static int CountActivator(Button button, EventModifiers modifiers)
            {
                int count = 0;
                var activators = button.clickable.activators;
                for (int i = 0; i < activators.Count; i++)
                    if (activators[i].button == MouseButton.LeftMouse && activators[i].modifiers == modifiers)
                        count++;
                return count;
            }

            var root = new VisualElement();
            var btn = new Button();
            var childLabel = new Label("Таланты");
            btn.Add(childLabel);
            root.Add(btn);

            Assert.AreEqual(0, CountActivator(btn, EventModifiers.Alt),
                "Default UI Toolkit Button must not include EventModifiers.Alt activator.");

            HudChrome.AllowModifierClicks(root);
            Assert.AreEqual(1, CountActivator(btn, EventModifiers.Alt));
            Assert.AreEqual(1, CountActivator(btn, EventModifiers.Control));
            Assert.AreEqual(1, CountActivator(btn, EventModifiers.Shift));

            int countAfterFirst = btn.clickable.activators.Count;
            HudChrome.AllowModifierClicks(root);
            Assert.AreEqual(countAfterFirst, btn.clickable.activators.Count,
                "Calling AllowModifierClicks twice must not duplicate activators.");
            Assert.AreEqual(1, CountActivator(btn, EventModifiers.Alt));
            Assert.AreEqual(1, CountActivator(btn, EventModifiers.Control));
            Assert.AreEqual(1, CountActivator(btn, EventModifiers.Shift));

            var freshBtn = new Button();
            var freshLabel = new Label("Грааль");
            freshBtn.Add(freshLabel);

            Assert.AreEqual(0, CountActivator(freshBtn, EventModifiers.Alt));
            HudChrome.AllowModifierClicksOnAncestorButton(freshLabel);
            Assert.AreEqual(1, CountActivator(freshBtn, EventModifiers.Alt));
            Assert.AreEqual(1, CountActivator(freshBtn, EventModifiers.Control));
            Assert.AreEqual(1, CountActivator(freshBtn, EventModifiers.Shift));

            int freshCount = freshBtn.clickable.activators.Count;
            HudChrome.AllowModifierClicksOnAncestorButton(freshLabel);
            Assert.AreEqual(freshCount, freshBtn.clickable.activators.Count,
                "Calling AllowModifierClicksOnAncestorButton twice must not duplicate activators.");
        }

        [Test]
        public void SelfCastBinding_DefaultsParsingConflictsPersistenceAndReset()
        {
            var (s, store) = CreateSettings();

            // Default SelfCast is LeftAlt ("ALT").
            Assert.AreEqual(InputBind.FromSelfCastKey(Key.LeftAlt), s.GetActionBind(ActionBinding.SelfCast));
            Assert.AreEqual("LeftAlt", s.GetActionBind(ActionBinding.SelfCast).ToString());
            Assert.AreEqual("ALT", s.GetActionBind(ActionBinding.SelfCast).FormatDisplay());
            Assert.AreEqual("Применение на себя", GameSettings.GetActionLabel(ActionBinding.SelfCast));

            // TryParseSelfCast accepts standalone modifiers, normal keys, Mouse3-5, and empty unbind; rejects chords/primary/wheel.
            Assert.IsTrue(InputBind.TryParseSelfCast("LeftAlt", out var pAlt) && pAlt.Key == Key.LeftAlt);
            Assert.IsTrue(InputBind.TryParseSelfCast("LeftShift", out var pShift) && pShift.Key == Key.LeftShift);
            Assert.IsTrue(InputBind.TryParseSelfCast("Mouse4", out var pM4) && pM4.Mouse == BindMouseButton.Back);
            Assert.IsTrue(InputBind.TryParseSelfCast("", out var pEmpty) && pEmpty.IsEmpty);
            Assert.IsFalse(InputBind.TryParseSelfCast("Ctrl+Q", out _));
            Assert.IsFalse(InputBind.TryParseSelfCast("WheelUp", out _));
            Assert.IsFalse(InputBind.TryParseSelfCast("Mouse1", out _));

            // Rebinding SelfCast to Space displaces CameraCenter; rebinding to LeftShift/Mouse4 persists across reloads.
            string displaced = s.SetActionBind(ActionBinding.SelfCast, InputBind.FromSelfCastKey(Key.Space));
            Assert.AreEqual("Камера на героя", displaced);
            Assert.AreEqual(InputBind.Empty, s.GetActionBind(ActionBinding.CameraCenter));

            Assert.AreEqual("", s.SetActionBind(ActionBinding.SelfCast, InputBind.FromMouse(BindMouseButton.Back)));
            var (reloadedM4, _) = CreateSettings(store.Data, store.Strings);
            Assert.AreEqual(InputBind.FromMouse(BindMouseButton.Back), reloadedM4.GetActionBind(ActionBinding.SelfCast));

            // Explicit unbind persists as Empty (does not revert to LeftAlt).
            s.SetActionBind(ActionBinding.SelfCast, InputBind.Empty);
            var (reloadedEmpty, _) = CreateSettings(store.Data, store.Strings);
            Assert.IsTrue(reloadedEmpty.GetActionBind(ActionBinding.SelfCast).IsEmpty);

            // ResetTab("keys") restores default LeftAlt.
            s.ResetTab("keys");
            Assert.AreEqual(InputBind.FromSelfCastKey(Key.LeftAlt), s.GetActionBind(ActionBinding.SelfCast));
        }

        [Test]
        public void VfxLightingQuality_AndGraphicsPresets_PersistClampResolveAndReset()
        {
            var (s, store) = CreateSettings();

            // Fresh defaults: Medium VFX lighting (12 lights), custom preset (since default AA=0, VfxLighting=2).
            Assert.AreEqual(2, s.VfxLightingQuality);
            Assert.AreEqual(12, s.MaxVfxLights);
            Assert.AreEqual(3, s.ResolveGraphicsPreset());

            // Quality -> MaxVfxLights mapping & clamping.
            s.VfxLightingQuality = 0;
            Assert.AreEqual(0, s.MaxVfxLights);
            s.VfxLightingQuality = 1;
            Assert.AreEqual(6, s.MaxVfxLights);
            s.VfxLightingQuality = 2;
            Assert.AreEqual(12, s.MaxVfxLights);
            s.VfxLightingQuality = 3;
            Assert.AreEqual(24, s.MaxVfxLights);
            s.VfxLightingQuality = 99;
            Assert.AreEqual(3, s.VfxLightingQuality);
            Assert.AreEqual(24, s.MaxVfxLights);
            s.VfxLightingQuality = -5;
            Assert.AreEqual(0, s.VfxLightingQuality);
            Assert.AreEqual(0, s.MaxVfxLights);

            // Persistence round-trip.
            s.VfxLightingQuality = 1;
            var (reloadedLight, _) = CreateSettings(store.Data, store.Strings);
            Assert.AreEqual(1, reloadedLight.VfxLightingQuality);
            Assert.AreEqual(6, reloadedLight.MaxVfxLights);

            // Preset 0 (Low).
            int changedCount = 0;
            s.Changed += () => changedCount++;
            s.ApplyGraphicsPreset(0);
            Assert.AreEqual(1, changedCount);
            Assert.AreEqual(85, s.RenderScalePercent);
            Assert.AreEqual(1, s.TextureQuality);
            Assert.AreEqual(0, s.AntiAliasing);
            Assert.AreEqual(0, s.ShadowQuality);
            Assert.IsFalse(s.Ssao);
            Assert.IsFalse(s.PostProcessing);
            Assert.AreEqual(0, s.VfxLightingQuality);
            Assert.AreEqual(0, s.MaxVfxLights);
            Assert.AreEqual(0, s.ResolveGraphicsPreset());

            var (reloadedLow, _) = CreateSettings(store.Data, store.Strings);
            Assert.AreEqual(0, reloadedLow.ResolveGraphicsPreset());
            Assert.AreEqual(0, reloadedLow.MaxVfxLights);

            // Preset 1 (Medium).
            s.ApplyGraphicsPreset(1);
            Assert.AreEqual(100, s.RenderScalePercent);
            Assert.AreEqual(0, s.TextureQuality);
            Assert.AreEqual(1, s.AntiAliasing);
            Assert.AreEqual(1, s.ShadowQuality);
            Assert.IsFalse(s.Ssao);
            Assert.IsTrue(s.PostProcessing);
            Assert.AreEqual(1, s.VfxLightingQuality);
            Assert.AreEqual(6, s.MaxVfxLights);
            Assert.AreEqual(1, s.ResolveGraphicsPreset());

            // Preset 2 (High).
            s.ApplyGraphicsPreset(2);
            Assert.AreEqual(100, s.RenderScalePercent);
            Assert.AreEqual(0, s.TextureQuality);
            Assert.AreEqual(2, s.AntiAliasing);
            Assert.AreEqual(2, s.ShadowQuality);
            Assert.IsTrue(s.Ssao);
            Assert.IsTrue(s.PostProcessing);
            Assert.AreEqual(3, s.VfxLightingQuality);
            Assert.AreEqual(24, s.MaxVfxLights);
            Assert.AreEqual(2, s.ResolveGraphicsPreset());

            // Out-of-range / Custom index is ignored.
            int beforeInvalid = changedCount;
            s.ApplyGraphicsPreset(3);
            s.ApplyGraphicsPreset(-1);
            Assert.AreEqual(beforeInvalid, changedCount);
            Assert.AreEqual(2, s.ResolveGraphicsPreset());

            // Tweaking any preset-controlled option turns preset into Custom (3).
            s.Ssao = false;
            Assert.AreEqual(3, s.ResolveGraphicsPreset());

            // ApplyVideo propagates MaxVfxLights into VfxPlayer.MaxDynamicLights (restore global Unity/VFX state after).
            int prevVSync = QualitySettings.vSyncCount;
            int prevFps = Application.targetFrameRate;
            int prevMip = QualitySettings.globalTextureMipmapLimit;
            int prevMaxLights = VfxPlayer.MaxDynamicLights;
            try
            {
                s.VfxLightingQuality = 1;
                s.ApplyVideo(null, applyResolution: false);
                Assert.AreEqual(6, VfxPlayer.MaxDynamicLights);

                s.VfxLightingQuality = 0;
                s.ApplyVideo(null, applyResolution: false);
                Assert.AreEqual(0, VfxPlayer.MaxDynamicLights);
            }
            finally
            {
                QualitySettings.vSyncCount = prevVSync;
                Application.targetFrameRate = prevFps;
                QualitySettings.globalTextureMipmapLimit = prevMip;
                VfxPlayer.MaxDynamicLights = prevMaxLights;
            }

            // ResetTab("graphics") restores default Medium (12) VFX lighting.
            s.ResetTab("graphics");
            Assert.AreEqual(2, s.VfxLightingQuality);
            Assert.AreEqual(12, s.MaxVfxLights);
            Assert.AreEqual(100, s.RenderScalePercent);
            Assert.AreEqual(2, s.ShadowQuality);
            Assert.IsTrue(s.Ssao);
            Assert.IsTrue(s.PostProcessing);
        }

        [Test]
        public void LockCommandBookWhenFull_PersistsAndResets_AndRevealBannerIsLimitedToOwnerAndViolator()
        {
            var (s, store) = CreateSettings();
            Assert.IsFalse(s.LockCommandBookWhenFull);
            s.LockCommandBookWhenFull = true;
            Assert.IsTrue(s.LockCommandBookWhenFull);

            var (reloaded, _) = CreateSettings(store.Data, store.Strings);
            Assert.IsTrue(reloaded.LockCommandBookWhenFull);

            reloaded.ResetTab("control");
            Assert.IsFalse(reloaded.LockCommandBookWhenFull);

            var sim = new Fbt.Core.Simulation();
            var rohan = sim.Spawn(0, System.Numerics.Vector2.Zero, 1950f, 325f, Fbt.Core.Loadouts.Rohan);
            var rohanAlly = sim.Spawn(0, new System.Numerics.Vector2(100f, 0f), 1950f, 325f, Fbt.Core.Loadouts.Ikki);
            var violator = sim.Spawn(1, new System.Numerics.Vector2(200f, 0f), 1950f, 325f, Fbt.Core.Loadouts.Bruno);
            var enemyAlly = sim.Spawn(1, new System.Numerics.Vector2(300f, 0f), 1950f, 325f, Fbt.Core.Loadouts.Hei);

            Assert.IsTrue(CommandBookPanel.CanSeeTriggeredReveal(null, rohan, violator.Id), "Spectator sees reveal.");
            Assert.IsTrue(CommandBookPanel.CanSeeTriggeredReveal(rohan, rohan, violator.Id), "Rohan sees reveal.");
            Assert.IsTrue(CommandBookPanel.CanSeeTriggeredReveal(violator, rohan, violator.Id), "Violator sees reveal.");
            Assert.IsFalse(CommandBookPanel.CanSeeTriggeredReveal(rohanAlly, rohan, violator.Id), "Rohan's ally must not see reveal.");
            Assert.IsFalse(CommandBookPanel.CanSeeTriggeredReveal(enemyAlly, rohan, violator.Id), "Violator's ally must not see reveal.");
        }
    }
}
