using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// UI Toolkit Music tab widget: playlists, custom track import, per-track volume,
    /// and live preview playback backed by MusicLibrary and GameAudioManager.
    /// </summary>
    public sealed class MusicPanelView
    {
        const string PlaySymbol = "▶";
        const string StopSymbol = "■";

        readonly VisualElement root;
        readonly Label nowLabel, nowTime, countLabel, status;
        readonly Slider nowSlider;
        readonly Button nowButton, deleteButton;
        readonly DropdownField playlistList;
        readonly TextField playlistName;
        readonly VisualElement rows;

        readonly Dictionary<string, Button> checks = new Dictionary<string, Button>(StringComparer.Ordinal);
        readonly Dictionary<string, Button> playButtons = new Dictionary<string, Button>(StringComparer.Ordinal);
        readonly List<string> playlistIds = new List<string>();

        bool seeking;
        bool deleteArmed;
        bool attached;
        bool cancelingEdit;

        public VisualElement Root => root;
        public bool EditingText => playlistName.panel?.focusController.focusedElement == playlistName;

        public MusicPanelView()
        {
            MusicLibrary.Current.Ensure();

            root = new VisualElement();
            root.AddToClassList("music-panel");

            // 1. Now playing / preview card
            var nowCard = new VisualElement();
            nowCard.AddToClassList("settings-card");
            nowCard.AddToClassList("music-now-card");
            nowLabel = new Label();
            nowLabel.AddToClassList("music-now-label");
            nowCard.AddChild(nowLabel);

            nowSlider = new Slider(0f, 1f) { value = 0f };
            nowSlider.AddToClassList("settings-slider");
            nowSlider.AddToClassList("music-seek-slider");
            nowSlider.RegisterCallback<PointerDownEvent>(_ => seeking = true, TrickleDown.TrickleDown);
            nowSlider.RegisterCallback<PointerUpEvent>(_ => FinishSeek(), TrickleDown.TrickleDown);
            nowSlider.RegisterCallback<PointerCaptureOutEvent>(_ => FinishSeek(), TrickleDown.TrickleDown);
            nowCard.AddChild(nowSlider);

            nowTime = new Label("0:00 / 0:00");
            nowTime.AddToClassList("music-now-time");
            nowCard.AddChild(nowTime);

            nowButton = new Button(OnNowButtonClicked) { text = "Следующая" };
            nowButton.AddToClassList("music-small-btn");
            nowCard.AddChild(nowButton);
            root.Add(nowCard);

            // 2. Playlist management card
            var plCard = new VisualElement();
            plCard.AddToClassList("settings-card");
            plCard.AddToClassList("music-playlist-card");

            var plTop = new VisualElement();
            plTop.AddToClassList("music-playlist-row");
            var plLabel = new Label("Плейлист");
            plLabel.AddToClassList("music-playlist-label");
            plTop.Add(plLabel);

            playlistList = new DropdownField();
            playlistList.AddToClassList("settings-dropdown");
            playlistList.AddToClassList("music-playlist-dropdown");
            playlistList.RegisterValueChangedCallback(_ =>
            {
                if (playlistList.index >= 0 && playlistList.index < playlistIds.Count)
                {
                    GameAudioManager.PlayUiClick();
                    MusicLibrary.Current.SetActive(playlistIds[playlistList.index]);
                }
            });
            plTop.Add(playlistList);

            playlistName = new TextField { maxLength = 40 };
            playlistName.AddToClassList("music-playlist-name");
            playlistName.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                    playlistName.Blur();
            });
            playlistName.RegisterCallback<FocusOutEvent>(_ => RenamePlaylist());
            plTop.Add(playlistName);

            var createBtn = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                MusicLibrary.Current.Create(NextUniquePlaylistName());
            }) { text = "Новый", tooltip = "Новый плейлист с тем же составом, что у выбранного" };
            createBtn.AddToClassList("music-small-btn");
            plTop.Add(createBtn);

            deleteButton = new Button(DeletePlaylist) { text = "Удалить" };
            deleteButton.AddToClassList("music-small-btn");
            deleteButton.style.marginLeft = 6;
            plTop.Add(deleteButton);
            plCard.Add(plTop);

            var plBottom = new VisualElement();
            plBottom.AddToClassList("music-playlist-row-bottom");
            countLabel = new Label();
            countLabel.AddToClassList("music-count-label");
            plBottom.Add(countLabel);

            var plActions = new VisualElement();
            plActions.AddToClassList("music-playlist-actions");
            var allBtn = new Button(() => { GameAudioManager.PlayUiClick(); SetAll(true); }) { text = "Отметить все" };
            allBtn.AddToClassList("music-small-btn");
            var noneBtn = new Button(() => { GameAudioManager.PlayUiClick(); SetAll(false); }) { text = "Снять все" };
            noneBtn.AddToClassList("music-small-btn");
            plActions.Add(allBtn);
            plActions.Add(noneBtn);
            plBottom.Add(plActions);
            plCard.Add(plBottom);
            root.Add(plCard);

            // 3. File actions row
            var filesRow = new VisualElement();
            filesRow.AddToClassList("music-files-row");

            var addBtn = new Button(PickFiles) { text = "Добавить свои треки…" };
            addBtn.AddToClassList("music-add-btn");
            filesRow.Add(addBtn);

            var folderBtn = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                NativeFilePicker.OpenFolder(MusicLibrary.Current.CustomTracksFolder);
            }) { text = "Открыть папку", tooltip = "Файлы можно положить в папку руками и нажать «Перечитать»" };
            folderBtn.AddToClassList("music-small-btn");
            filesRow.Add(folderBtn);

            var rescanBtn = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                MusicLibrary.Current.Scan();
                Say("");
                Rebuild();
            }) { text = "Перечитать" };
            rescanBtn.AddToClassList("music-small-btn");
            filesRow.Add(rescanBtn);

            var formatHint = new Label("mp3, ogg, wav");
            formatHint.AddToClassList("music-files-hint");
            filesRow.Add(formatHint);
            root.Add(filesRow);

            status = new Label();
            status.AddToClassList("music-status");
            root.Add(status);

            rows = new VisualElement();
            root.Add(rows);

            FillPlaylists();
            Rebuild();
        }

        public void Attach()
        {
            if (attached) return;
            attached = true;
            MusicLibrary.Current.Changed += OnLibraryChanged;
        }

        public void Detach()
        {
            if (attached)
            {
                attached = false;
                MusicLibrary.Current.Changed -= OnLibraryChanged;
            }
            StopPreview();
        }

        public void OnHidden()
        {
            StopPreview();
        }

        public void Update()
        {
            var audio = GameAudioManager.Instance;
            var lib = MusicLibrary.Current;

            bool previewing = audio != null && (audio.PreviewActive || audio.PreviewLoading);
            nowSlider.style.display = previewing ? DisplayStyle.Flex : DisplayStyle.None;
            nowTime.style.display = previewing ? DisplayStyle.Flex : DisplayStyle.None;

            if (previewing)
            {
                float length = audio.PreviewLength;
                nowLabel.text = audio.PreviewLoading
                    ? "Загрузка: " + lib.Title(audio.PreviewTrack)
                    : "Прослушивание: " + lib.Title(audio.PreviewTrack);
                nowSlider.highValue = Mathf.Max(length, 1f);
                if (!seeking) nowSlider.SetValueWithoutNotify(audio.PreviewPosition);
                nowTime.text = $"{Clock(nowSlider.value)} / {Clock(length)}";
                nowButton.text = "Стоп";
                nowButton.style.display = DisplayStyle.Flex;
            }
            else if (audio != null && audio.MusicPlaying)
            {
                nowLabel.text = "Сейчас играет: " + lib.Title(audio.MusicTrack);
                nowButton.text = "Следующая";
                nowButton.style.display = DisplayStyle.Flex;
            }
            else
            {
                nowLabel.text = $"Музыка играет в матче. Здесь дорожку можно прослушать кнопкой {PlaySymbol}.";
                nowButton.style.display = DisplayStyle.None;
            }

            string previewTrack = (audio != null ? audio.PreviewTrack : null) ?? "";
            foreach (var kv in playButtons)
            {
                string symbol = kv.Key == previewTrack ? StopSymbol : PlaySymbol;
                if (kv.Value.text != symbol) kv.Value.text = symbol;
            }
        }

        void FinishSeek()
        {
            if (!seeking) return;
            seeking = false;
            if (GameAudioManager.Instance != null) GameAudioManager.Instance.PreviewSeek(nowSlider.value);
        }

        void OnNowButtonClicked()
        {
            GameAudioManager.PlayUiClick();
            var audio = GameAudioManager.Instance;
            if (audio == null) return;
            if (audio.PreviewActive || audio.PreviewLoading) StopPreview();
            else audio.MusicNext(manual: true);
        }

        void PickFiles()
        {
            GameAudioManager.PlayUiClick();
            var picked = NativeFilePicker.PickAudioFiles();
            if (picked == null || picked.Length == 0) return;

            var result = MusicLibrary.Current.AddFiles(picked);
            var parts = new List<string>();
            if (result.Added > 0) parts.Add($"Добавлено в плейлист: {result.Added}.");
            parts.AddRange(result.Skipped);
            Say(string.Join("  ", parts));
        }

        void OnLibraryChanged(string what, string id)
        {
            if (what == "catalog")
            {
                Rebuild();
            }
            else if (what == "playlist")
            {
                FillPlaylists();
                SyncMembers();
            }
        }

        public void CancelEditing()
        {
            if (!EditingText) return;
            cancelingEdit = true;
            playlistName.SetValueWithoutNotify(MusicLibrary.Current.CurrentPlaylist().Name);
            playlistName.Blur();
            cancelingEdit = false;
        }

        void FillPlaylists()
        {
            var lib = MusicLibrary.Current;
            playlistIds.Clear();
            var names = new List<string>(lib.Playlists.Count);
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            int activeIdx = 0;
            for (int i = 0; i < lib.Playlists.Count; i++)
            {
                var pl = lib.Playlists[i];
                playlistIds.Add(pl.Id);
                counts.TryGetValue(pl.Name, out int seen);
                counts[pl.Name] = seen + 1;
                names.Add(seen == 0 ? pl.Name : $"{pl.Name} ({seen + 1})");
                if (pl.Id == lib.Active) activeIdx = i;
            }
            playlistList.choices = names;
            if (names.Count > 0)
            {
                playlistList.SetValueWithoutNotify(names[activeIdx]);
                playlistList.index = activeIdx;
            }
            if (!EditingText) playlistName.SetValueWithoutNotify(lib.CurrentPlaylist().Name);

            deleteArmed = false;
            deleteButton.text = "Удалить";
            bool isDefault = lib.Active == MusicLibrary.DefaultId;
            deleteButton.SetEnabled(!isDefault);
            deleteButton.tooltip = isDefault ? "Основной плейлист удалить нельзя, но состав менять можно" : "";
        }

        void RenamePlaylist()
        {
            if (cancelingEdit) return;
            var lib = MusicLibrary.Current;
            if (string.IsNullOrWhiteSpace(playlistName.value))
            {
                playlistName.SetValueWithoutNotify(lib.CurrentPlaylist().Name);
                return;
            }
            lib.Rename(lib.Active, playlistName.value);
            FillPlaylists();
        }

        static string NextUniquePlaylistName()
        {
            var playlists = MusicLibrary.Current.Playlists;
            var used = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < playlists.Count; i++) used.Add(playlists[i].Name);
            for (int n = 1; ; n++)
            {
                string candidate = $"Плейлист {n}";
                if (!used.Contains(candidate)) return candidate;
            }
        }

        void DeletePlaylist()
        {
            GameAudioManager.PlayUiClick();
            if (!deleteArmed)
            {
                deleteArmed = true;
                deleteButton.text = "Точно удалить?";
                return;
            }
            MusicLibrary.Current.Remove(MusicLibrary.Current.Active);
        }

        static void SetAll(bool on)
        {
            var lib = MusicLibrary.Current;
            var ids = new List<string>();
            if (on)
            {
                foreach (var entry in lib.Catalog)
                    if (lib.Playable(entry.Id)) ids.Add(entry.Id);
            }
            else
            {
                ids.AddRange(lib.CurrentPlaylist().Tracks);
            }
            lib.SetMembers(ids, on);
        }

        void SyncMembers()
        {
            var lib = MusicLibrary.Current;
            foreach (var kv in checks)
            {
                bool present = lib.Has(kv.Key);
                kv.Value.text = present ? "✓" : "";
                kv.Value.EnableInClassList("checked", present);
            }

            var queue = lib.Queue();
            float seconds = 0f;
            foreach (string id in queue)
                seconds += lib.Track(id)?.Length ?? 0f;

            countLabel.text = queue.Count == 0
                ? "В плейлисте нет дорожек: в матче будет тихо."
                : $"В плейлисте {queue.Count} из {lib.Catalog.Count}, всего {(int)(seconds / 60f)} мин.";
        }

        void Rebuild()
        {
            rows.Clear();
            checks.Clear();
            playButtons.Clear();

            var lib = MusicLibrary.Current;
            var custom = new List<MusicTrackEntry>();
            var builtin = new List<MusicTrackEntry>();
            foreach (var entry in lib.Catalog)
                (entry.Custom ? custom : builtin).Add(entry);

            var customCap = new Label("СВОИ ТРЕКИ");
            customCap.AddToClassList("keys-caption");
            rows.Add(customCap);
            if (custom.Count == 0)
            {
                var empty = new Label("Пока нет. Добавьте файлы кнопкой выше — они скопируются в папку игры.");
                empty.AddToClassList("keys-hint");
                rows.Add(empty);
            }
            foreach (var entry in custom)
                rows.Add(TrackRow(entry));

            var builtinCap = new Label("ВСТРОЕННЫЕ ДОРОЖКИ");
            builtinCap.AddToClassList("keys-caption");
            rows.Add(builtinCap);
            if (builtin.Count == 0)
            {
                var empty = new Label("Встроенные музыкальные треки не найдены (Resources/Audio/Music).");
                empty.AddToClassList("keys-hint");
                rows.Add(empty);
            }
            foreach (var entry in builtin)
                rows.Add(TrackRow(entry));

            SyncMembers();
        }

        VisualElement TrackRow(MusicTrackEntry entry)
        {
            var lib = MusicLibrary.Current;
            string id = entry.Id;
            bool bad = !lib.Playable(id);

            var card = new VisualElement();
            card.AddToClassList("settings-card");
            card.AddToClassList("music-track-row");

            var check = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                lib.SetMember(id, !lib.Has(id));
            }) { tooltip = "Играть в выбранном плейлисте" };
            check.AddToClassList("music-check-btn");
            check.SetEnabled(!bad);
            checks[id] = check;
            card.Add(check);

            var play = new Button(() =>
            {
                GameAudioManager.PlayUiClick();
                TogglePreview(id);
            }) { text = PlaySymbol, tooltip = "Прослушать" };
            play.AddToClassList("music-play-btn");
            play.SetEnabled(!bad);
            playButtons[id] = play;
            card.Add(play);

            var texts = new VisualElement();
            texts.AddToClassList("music-track-texts");
            var titleLbl = new Label(entry.Title);
            titleLbl.AddToClassList("music-track-title");
            titleLbl.EnableInClassList("bad", bad);
            texts.Add(titleLbl);

            var artistLbl = new Label(bad ? "файл не читается" : entry.Artist);
            artistLbl.AddToClassList("music-track-artist");
            texts.Add(artistLbl);
            card.Add(texts);

            var lenLbl = new Label(entry.Length > 0f ? Clock(entry.Length) : "");
            lenLbl.AddToClassList("music-track-len");
            card.Add(lenLbl);

            var volSlider = new SliderInt(0, (int)MusicLibrary.VolumeMax)
            {
                value = Mathf.RoundToInt(lib.GetVolume(id)),
                pageSize = 5,
                tooltip = "Громкость этой дорожки. 100% — базовая",
            };
            volSlider.AddToClassList("settings-slider");
            volSlider.AddToClassList("music-vol-slider");

            var volPct = new Label($"{volSlider.value}%");
            volPct.AddToClassList("music-vol-val");

            volSlider.RegisterValueChangedCallback(e =>
            {
                int snapped = Mathf.RoundToInt(e.newValue / 5f) * 5;
                if (snapped != e.newValue) volSlider.SetValueWithoutNotify(snapped);
                volPct.text = $"{snapped}%";
                lib.SetVolume(id, snapped);
            });
            card.Add(volSlider);
            card.Add(volPct);

            var remove = new Button();
            remove.AddToClassList("music-remove-btn");
            if (entry.Custom)
            {
                remove.text = "✕";
                remove.tooltip = "Убрать трек из игры. Исходный файл останется на месте";
                remove.clicked += () =>
                {
                    GameAudioManager.PlayUiClick();
                    if (remove.text == "✕") remove.text = "Убрать?";
                    else lib.RemoveCustom(id);
                };
            }
            else
            {
                remove.text = "";
                remove.SetEnabled(false);
                remove.style.opacity = 0f;
                remove.pickingMode = PickingMode.Ignore;
            }
            card.Add(remove);

            return card;
        }

        void TogglePreview(string id)
        {
            var audio = GameAudioManager.Instance;
            if (audio == null) return;
            if (audio.PreviewTrack == id) StopPreview();
            else audio.PreviewPlay(id);
        }

        void StopPreview()
        {
            seeking = false;
            if (GameAudioManager.Instance != null) GameAudioManager.Instance.PreviewStop();
        }

        void Say(string text)
        {
            status.text = text ?? "";
            status.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        static string Clock(float seconds)
        {
            int whole = Mathf.Max((int)seconds, 0);
            return $"{whole / 60}:{whole % 60:D2}";
        }
    }

    static class VisualElementExtensions
    {
        public static void AddChild(this VisualElement parent, VisualElement child) => parent.Add(child);
    }
}
