using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Fbt.View
{
    public sealed class MusicTrackEntry
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string Artist { get; set; } = "";
        public float Length { get; set; }
        public bool Custom { get; set; }
        public string Path { get; set; } = "";
        public AudioClip BuiltinClip { get; set; }
    }

    public sealed class MusicPlaylist
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public List<string> Tracks { get; set; } = new List<string>();
    }

    public sealed class AddFilesResult
    {
        public int Added { get; set; }
        public List<string> Skipped { get; } = new List<string>();
    }

    /// <summary>
    /// Client-side music catalog, playlists, per-track volumes, custom track import,
    /// and ID3v2 metadata persisted as JSON under Application.persistentDataPath/music.
    /// </summary>
    public sealed class MusicLibrary
    {
        public const string BuiltinPrefix = "builtin:";
        public const string CustomPrefix = "user:";
        public const string DefaultId = "default";
        public const string DefaultName = "Основной плейлист";
        public const float BaseVolume = 0.5f;
        public const float VolumeMax = 200f;
        const int TagBytes = 262144;

        static readonly string[] Extensions = { "mp3", "ogg", "wav" };

        static MusicLibrary current;
        public static MusicLibrary Current => current ??= new MusicLibrary(
            Path.Combine(Application.persistentDataPath, "music"),
            LoadBuiltinTracksFromResources);

        readonly string rootFolder;
        readonly string tracksFolder;
        readonly string configPath;
        readonly Func<IEnumerable<MusicTrackEntry>> builtinProvider;

        readonly Dictionary<string, float> volumes = new Dictionary<string, float>(StringComparer.Ordinal);
        readonly Dictionary<string, float> lengths = new Dictionary<string, float>(StringComparer.Ordinal);
        readonly HashSet<string> broken = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string, (string Title, string Artist)> tagCache = new Dictionary<string, (string, string)>(StringComparer.Ordinal);

        bool loaded;

        public List<MusicPlaylist> Playlists { get; } = new List<MusicPlaylist>();
        public string Active { get; private set; } = DefaultId;
        public List<MusicTrackEntry> Catalog { get; } = new List<MusicTrackEntry>();
        public Dictionary<string, MusicTrackEntry> ById { get; } = new Dictionary<string, MusicTrackEntry>(StringComparer.Ordinal);
        public string CustomTracksFolder => tracksFolder;

        public event Action<string, string> Changed;

        [Serializable]
        sealed class StoreData
        {
            public string active = DefaultId;
            public List<PlaylistDto> playlists = new List<PlaylistDto>();
            public List<FloatEntryDto> volumes = new List<FloatEntryDto>();
            public List<FloatEntryDto> lengths = new List<FloatEntryDto>();
        }

        [Serializable]
        sealed class PlaylistDto
        {
            public string id;
            public string name;
            public List<string> tracks = new List<string>();
        }

        [Serializable]
        sealed class FloatEntryDto
        {
            public string id;
            public float value;
        }

        internal MusicLibrary(string rootFolder, Func<IEnumerable<MusicTrackEntry>> builtinProvider = null)
        {
            this.rootFolder = rootFolder ?? throw new ArgumentNullException(nameof(rootFolder));
            tracksFolder = Path.Combine(rootFolder, "tracks");
            configPath = Path.Combine(rootFolder, "music.json");
            this.builtinProvider = builtinProvider;
        }

        public void Ensure()
        {
            if (loaded) return;
            loaded = true;
            Directory.CreateDirectory(tracksFolder);

            if (File.Exists(configPath))
                LoadConfig();

            if (Find(DefaultId) == null)
            {
                Playlists.Insert(0, new MusicPlaylist
                {
                    Id = DefaultId,
                    Name = DefaultName,
                    Tracks = new List<string>(),
                });
                Scan();
                var def = Find(DefaultId);
                foreach (var entry in Catalog)
                    if (!entry.Custom) def.Tracks.Add(entry.Id);
                Save();
            }
            else
            {
                if (Find(Active) == null) Active = DefaultId;
                Scan();
            }
        }

        static IEnumerable<MusicTrackEntry> LoadBuiltinTracksFromResources()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var folderClips = Resources.LoadAll<AudioClip>("Audio/Music");
            if (folderClips != null)
            {
                Array.Sort(folderClips, (a, b) => NaturalCompareIgnoreCase(a.name, b.name));
                for (int i = 0; i < folderClips.Length; i++)
                {
                    var clip = folderClips[i];
                    if (clip == null || !seen.Add(clip.name)) continue;
                    yield return new MusicTrackEntry
                    {
                        Id = BuiltinPrefix + clip.name,
                        Title = clip.name,
                        Artist = "FBT",
                        Length = clip.length,
                        Custom = false,
                        BuiltinClip = clip,
                    };
                }
            }

            TryAddKnownClip("Audio/Zenitsu/zenitsu_G_ost", "zenitsu_ost_1", "Zenitsu Theme I", "Fate / Addon", seen, out var ost1);
            if (ost1 != null) yield return ost1;
            TryAddKnownClip("Audio/Zenitsu/zenitsu_G_ost2", "zenitsu_ost_2", "Zenitsu Theme II", "Fate / Addon", seen, out var ost2);
            if (ost2 != null) yield return ost2;
        }

        static void TryAddKnownClip(string resPath, string idSuffix, string title, string artist, HashSet<string> seen, out MusicTrackEntry entry)
        {
            entry = null;
            var clip = Resources.Load<AudioClip>(resPath);
            if (clip == null || !seen.Add(idSuffix)) return;
            entry = new MusicTrackEntry
            {
                Id = BuiltinPrefix + idSuffix,
                Title = title,
                Artist = artist,
                Length = clip.length,
                Custom = false,
                BuiltinClip = clip,
            };
        }

        void LoadConfig()
        {
            try
            {
                string json = File.ReadAllText(configPath);
                if (string.IsNullOrWhiteSpace(json)) return;
                var data = JsonUtility.FromJson<StoreData>(json);
                if (data == null) return;

                Playlists.Clear();
                if (data.playlists != null)
                {
                    foreach (var pl in data.playlists)
                    {
                        if (string.IsNullOrEmpty(pl?.id)) continue;
                        var tracks = new List<string>();
                        if (pl.tracks != null)
                        {
                            foreach (var t in pl.tracks)
                                if (!string.IsNullOrEmpty(t)) tracks.Add(t);
                        }
                        Playlists.Add(new MusicPlaylist
                        {
                            Id = pl.id,
                            Name = string.IsNullOrWhiteSpace(pl.name) ? DefaultName : pl.name,
                            Tracks = tracks,
                        });
                    }
                }

                Active = string.IsNullOrEmpty(data.active) ? DefaultId : data.active;

                volumes.Clear();
                if (data.volumes != null)
                    foreach (var v in data.volumes)
                        if (!string.IsNullOrEmpty(v?.id)) volumes[v.id] = Mathf.Clamp(v.value, 0f, VolumeMax);

                lengths.Clear();
                if (data.lengths != null)
                    foreach (var l in data.lengths)
                        if (!string.IsNullOrEmpty(l?.id) && l.value > 0f) lengths[l.id] = l.value;
            }
            catch
            {
                // Keep defaults if config file is corrupted.
            }
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(rootFolder);
                var data = new StoreData { active = Active };
                foreach (var pl in Playlists)
                {
                    data.playlists.Add(new PlaylistDto
                    {
                        id = pl.Id,
                        name = pl.Name,
                        tracks = new List<string>(pl.Tracks),
                    });
                }
                foreach (var kv in volumes)
                    data.volumes.Add(new FloatEntryDto { id = kv.Key, value = kv.Value });
                foreach (var kv in lengths)
                    data.lengths.Add(new FloatEntryDto { id = kv.Key, value = kv.Value });

                File.WriteAllText(configPath, JsonUtility.ToJson(data, prettyPrint: true));
            }
            catch
            {
                // Ignore disk write failures.
            }
        }

        public void Scan()
        {
            if (!loaded)
            {
                Ensure();
                return;
            }

            Catalog.Clear();
            ById.Clear();

            if (builtinProvider != null)
            {
                foreach (var entry in builtinProvider())
                {
                    if (entry == null || string.IsNullOrEmpty(entry.Id)) continue;
                    AddEntry(entry);
                }
            }

            Directory.CreateDirectory(tracksFolder);
            string[] files = Directory.GetFiles(tracksFolder);
            Array.Sort(files, (a, b) => NaturalCompareIgnoreCase(Path.GetFileName(a), Path.GetFileName(b)));
            foreach (string fullPath in files)
            {
                string fileName = Path.GetFileName(fullPath);
                string ext = Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();
                if (Array.IndexOf(Extensions, ext) < 0) continue;

                string id = CustomPrefix + fileName;
                var (title, artist) = ReadTagsCached(fullPath);
                AddEntry(new MusicTrackEntry
                {
                    Id = id,
                    Title = string.IsNullOrEmpty(title) ? Path.GetFileNameWithoutExtension(fileName) : title,
                    Artist = artist,
                    Length = lengths.TryGetValue(id, out float len) ? len : 0f,
                    Custom = true,
                    Path = fullPath,
                });
            }
        }

        void AddEntry(MusicTrackEntry entry)
        {
            Catalog.Add(entry);
            ById[entry.Id] = entry;
        }

        public MusicTrackEntry Track(string id)
        {
            Ensure();
            return !string.IsNullOrEmpty(id) && ById.TryGetValue(id, out var entry) ? entry : null;
        }

        public string Title(string id)
        {
            var entry = Track(id);
            if (entry == null) return id ?? "";
            return string.IsNullOrEmpty(entry.Artist) ? entry.Title : $"{entry.Artist} — {entry.Title}";
        }

        public bool Playable(string id)
        {
            Ensure();
            return !string.IsNullOrEmpty(id) && ById.ContainsKey(id) && !broken.Contains(id);
        }

        public void SetLength(string id, float seconds)
        {
            Ensure();
            if (string.IsNullOrEmpty(id) || seconds <= 0f) return;
            if (lengths.TryGetValue(id, out float prev) && Mathf.Abs(prev - seconds) < 0.05f) return;
            lengths[id] = seconds;
            if (ById.TryGetValue(id, out var entry)) entry.Length = seconds;
            Save();
            Changed?.Invoke("catalog", id);
        }

        public void MarkBroken(string id)
        {
            Ensure();
            if (string.IsNullOrEmpty(id)) return;
            if (broken.Add(id)) Changed?.Invoke("catalog", id);
        }

        public float GetVolume(string id)
        {
            Ensure();
            return !string.IsNullOrEmpty(id) && volumes.TryGetValue(id, out float v) ? v : 100f;
        }

        public void SetVolume(string id, float percent)
        {
            Ensure();
            if (string.IsNullOrEmpty(id)) return;
            percent = Mathf.Clamp(percent, 0f, VolumeMax);
            if (Mathf.Approximately(percent, 100f)) volumes.Remove(id);
            else volumes[id] = percent;
            Save();
            Changed?.Invoke("volume", id);
        }

        public float GetLinearGain(string id) => Mathf.Clamp01(BaseVolume * (GetVolume(id) / 100f));

        public MusicPlaylist Find(string id)
        {
            for (int i = 0; i < Playlists.Count; i++)
                if (Playlists[i].Id == id) return Playlists[i];
            return null;
        }

        public MusicPlaylist CurrentPlaylist()
        {
            Ensure();
            return Find(Active) ?? Find(DefaultId) ?? Playlists[0];
        }

        public void SetActive(string id)
        {
            Ensure();
            if (id == Active || Find(id) == null) return;
            Active = id;
            Save();
            Changed?.Invoke("playlist", id);
        }

        public string Create(string playlistName)
        {
            Ensure();
            int number = 1;
            while (Find($"list{number}") != null) number++;
            string id = $"list{number}";
            Playlists.Add(new MusicPlaylist
            {
                Id = id,
                Name = string.IsNullOrWhiteSpace(playlistName) ? $"Плейлист {Playlists.Count}" : playlistName.Trim(),
                Tracks = new List<string>(CurrentPlaylist().Tracks),
            });
            Active = id;
            Save();
            Changed?.Invoke("playlist", id);
            return id;
        }

        public void Rename(string id, string playlistName)
        {
            Ensure();
            var entry = Find(id);
            string trimmed = (playlistName ?? string.Empty).Trim();
            if (entry == null || string.IsNullOrEmpty(trimmed) || entry.Name == trimmed) return;
            entry.Name = trimmed;
            Save();
            Changed?.Invoke("playlist", id);
        }

        public void Remove(string id)
        {
            Ensure();
            if (id == DefaultId) return;
            var entry = Find(id);
            if (entry == null) return;
            Playlists.Remove(entry);
            if (Active == id) Active = DefaultId;
            Save();
            Changed?.Invoke("playlist", id);
        }

        public bool Has(string id) => CurrentPlaylist().Tracks.Contains(id);

        public void SetMember(string id, bool on) => SetMembers(new[] { id }, on);

        public void SetMembers(IEnumerable<string> ids, bool on)
        {
            Ensure();
            var tracks = CurrentPlaylist().Tracks;
            bool changed = false;
            foreach (string id in ids)
            {
                if (string.IsNullOrEmpty(id)) continue;
                if (on)
                {
                    if (!tracks.Contains(id)) { tracks.Add(id); changed = true; }
                }
                else
                {
                    if (tracks.Remove(id)) changed = true;
                }
            }
            if (!changed) return;
            Save();
            Changed?.Invoke("playlist", "");
        }

        public List<string> Queue()
        {
            var tracks = CurrentPlaylist().Tracks;
            var result = new List<string>();
            foreach (var entry in Catalog)
            {
                if (tracks.Contains(entry.Id) && !broken.Contains(entry.Id))
                    result.Add(entry.Id);
            }
            return result;
        }

        public string NextTrack(string after, bool shuffle, System.Random rng = null)
        {
            var list = Queue();
            if (list.Count == 0) return "";
            if (!shuffle)
            {
                int idx = list.IndexOf(after);
                return list[(idx + 1) % list.Count];
            }
            if (list.Count > 1) list.Remove(after);
            rng ??= new System.Random();
            return list[rng.Next(list.Count)];
        }

        public AddFilesResult AddFiles(IEnumerable<string> paths)
        {
            Ensure();
            var added = new List<string>();
            var skipped = new List<string>();
            Directory.CreateDirectory(tracksFolder);

            foreach (string source in paths)
            {
                if (string.IsNullOrWhiteSpace(source)) continue;
                string fileName = Path.GetFileName(source);
                string ext = Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();
                if (Array.IndexOf(Extensions, ext) < 0)
                {
                    skipped.Add(fileName + ": не mp3, ogg или wav");
                    continue;
                }
                string id = CustomPrefix + fileName;
                string dest = Path.Combine(tracksFolder, fileName);
                if (File.Exists(dest))
                {
                    skipped.Add(fileName + ": уже добавлен");
                    continue;
                }
                try
                {
                    File.Copy(source, dest, overwrite: false);
                }
                catch
                {
                    skipped.Add(fileName + ": не удалось скопировать");
                    continue;
                }
                broken.Remove(id);
                added.Add(id);
            }

            Scan();
            if (added.Count > 0) SetMembers(added, true);
            Changed?.Invoke("catalog", "");

            var result = new AddFilesResult { Added = added.Count };
            result.Skipped.AddRange(skipped);
            return result;
        }

        public void RemoveCustom(string id)
        {
            Ensure();
            if (string.IsNullOrEmpty(id) || !id.StartsWith(CustomPrefix, StringComparison.Ordinal)) return;
            string name = id.Substring(CustomPrefix.Length);
            if (!string.IsNullOrEmpty(name) && !name.Contains('/') && !name.Contains('\\') && !name.Contains(".."))
            {
                string fullPath = Path.Combine(tracksFolder, name);
                try { if (File.Exists(fullPath)) File.Delete(fullPath); } catch { }
                broken.Remove(id);
                lengths.Remove(id);
                volumes.Remove(id);
                tagCache.Remove(fullPath);
            }
            foreach (var pl in Playlists) pl.Tracks.Remove(id);
            Save();
            Scan();
            Changed?.Invoke("catalog", id);
            Changed?.Invoke("playlist", id);
        }

        (string Title, string Artist) ReadTagsCached(string path)
        {
            if (tagCache.TryGetValue(path, out var cached)) return cached;
            var result = Path.GetExtension(path).Equals(".mp3", StringComparison.OrdinalIgnoreCase)
                ? ReadId3(path)
                : ("", "");
            tagCache[path] = result;
            return result;
        }

        internal static (string Title, string Artist) ReadId3(string path)
        {
            string title = "";
            string artist = "";
            try
            {
                using var stream = File.OpenRead(path);
                byte[] head = new byte[10];
                if (stream.Read(head, 0, 10) < 10 || head[0] != 0x49 || head[1] != 0x44 || head[2] != 0x33 || (head[3] != 3 && head[3] != 4))
                    return (title, artist);

                byte version = head[3];
                int total = Math.Min(SyncSafe(head, 6), TagBytes);
                byte[] data = new byte[total];
                int read = stream.Read(data, 0, total);
                int at = 0;
                while (at + 10 <= read && (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(artist)))
                {
                    string frame = Encoding.ASCII.GetString(data, at, 4);
                    int size = version == 4
                        ? SyncSafe(data, at + 4)
                        : (data[at + 4] << 24) | (data[at + 5] << 16) | (data[at + 6] << 8) | data[at + 7];
                    if (frame.Length < 4 || size <= 0 || at + 10 + size > read) break;
                    if (frame == "TIT2" || frame == "TPE1")
                    {
                        string text = DecodeId3Text(data.AsSpan(at + 10, size));
                        if (!string.IsNullOrEmpty(text))
                        {
                            if (frame == "TIT2") title = text;
                            else artist = text;
                        }
                    }
                    at += 10 + size;
                }
            }
            catch
            {
                // Ignore malformed tags or unreadable files.
            }
            return (title, artist);
        }

        static int SyncSafe(byte[] bytes, int at) =>
            (bytes[at] << 21) | (bytes[at + 1] << 14) | (bytes[at + 2] << 7) | bytes[at + 3];

        static string DecodeId3Text(ReadOnlySpan<byte> body)
        {
            if (body.Length < 2) return "";
            byte enc = body[0];
            bool wide = enc == 1 || enc == 2;
            ReadOnlySpan<byte> raw = body.Slice(1);
            int step = wide ? 2 : 1;
            while (raw.Length >= step && raw[raw.Length - 1] == 0 && (!wide || raw[raw.Length - 2] == 0))
                raw = raw.Slice(0, raw.Length - step);

            string text = enc switch
            {
                0 => DecodeLatin1NoNulls(raw),
                1 => DecodeUtf16WithBom(raw),
                2 => Encoding.BigEndianUnicode.GetString(raw),
                3 => Encoding.UTF8.GetString(raw),
                _ => "",
            };
            return text.Trim();
        }

        static string DecodeLatin1NoNulls(ReadOnlySpan<byte> raw)
        {
            var sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
                if (raw[i] != 0) sb.Append((char)raw[i]);
            return sb.ToString();
        }

        static string DecodeUtf16WithBom(ReadOnlySpan<byte> raw)
        {
            if (raw.Length >= 2)
            {
                if (raw[0] == 0xFE && raw[1] == 0xFF) return Encoding.BigEndianUnicode.GetString(raw.Slice(2));
                if (raw[0] == 0xFF && raw[1] == 0xFE) return Encoding.Unicode.GetString(raw.Slice(2));
            }
            return Encoding.Unicode.GetString(raw);
        }

        public static int NaturalCompareIgnoreCase(string a, string b)
        {
            a ??= "";
            b ??= "";
            int ia = 0, ib = 0;
            while (ia < a.Length && ib < b.Length)
            {
                char ca = a[ia];
                char cb = b[ib];
                if (char.IsDigit(ca) && char.IsDigit(cb))
                {
                    int za = ia;
                    while (ia < a.Length && a[ia] == '0') ia++;
                    int zb = ib;
                    while (ib < b.Length && b[ib] == '0') ib++;

                    int startA = ia;
                    while (ia < a.Length && char.IsDigit(a[ia])) ia++;
                    int startB = ib;
                    while (ib < b.Length && char.IsDigit(b[ib])) ib++;

                    int lenA = ia - startA;
                    int lenB = ib - startB;
                    if (lenA != lenB) return lenA.CompareTo(lenB);

                    for (int k = 0; k < lenA; k++)
                    {
                        if (a[startA + k] != b[startB + k])
                            return a[startA + k].CompareTo(b[startB + k]);
                    }
                    int leadA = startA - za;
                    int leadB = startB - zb;
                    if (leadA != leadB) return leadA.CompareTo(leadB);
                }
                else
                {
                    char la = char.ToLowerInvariant(ca);
                    char lb = char.ToLowerInvariant(cb);
                    if (la != lb) return la.CompareTo(lb);
                    ia++;
                    ib++;
                }
            }
            return a.Length.CompareTo(b.Length);
        }
    }
}
