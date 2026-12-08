using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

namespace FbtLauncher
{
    [DataContract]
    public sealed class ReleaseManifest
    {
        [DataMember(Name = "version")]
        public string Version { get; set; } = "";

        [DataMember(Name = "exe")]
        public string Exe { get; set; } = "fbt_unity.exe";

        [DataMember(Name = "launcherVersion", EmitDefaultValue = false)]
        public string? LauncherVersion { get; set; }

        [DataMember(Name = "launcherUrl", EmitDefaultValue = false)]
        public string? LauncherUrl { get; set; }

        [DataMember(Name = "launcherSha256", EmitDefaultValue = false)]
        public string? LauncherSha256 { get; set; }

        [DataMember(Name = "files")]
        public List<ManifestFile> Files { get; set; } = new List<ManifestFile>();
    }

    [DataContract]
    public sealed class ManifestFile
    {
        [DataMember(Name = "path")]
        public string Path { get; set; } = "";

        [DataMember(Name = "sha256")]
        public string Sha256 { get; set; } = "";

        [DataMember(Name = "size")]
        public long Size { get; set; }

        [DataMember(Name = "gzSize", EmitDefaultValue = false)]
        public long GzSize { get; set; }

        [DataMember(Name = "url")]
        public string Url { get; set; } = "";

        [DataMember(Name = "patches", EmitDefaultValue = false)]
        public List<ManifestPatch>? Patches { get; set; }
    }

    [DataContract]
    public sealed class ManifestPatch
    {
        [DataMember(Name = "fromSha256")]
        public string FromSha256 { get; set; } = "";

        [DataMember(Name = "toSha256")]
        public string ToSha256 { get; set; } = "";

        [DataMember(Name = "toSize")]
        public long ToSize { get; set; }

        [DataMember(Name = "size")]
        public long Size { get; set; }

        [DataMember(Name = "sha256")]
        public string Sha256 { get; set; } = "";

        [DataMember(Name = "url")]
        public string Url { get; set; } = "";
    }

    public static class ManifestCodec
    {
        private static readonly DataContractJsonSerializer Serializer =
            new DataContractJsonSerializer(typeof(ReleaseManifest));

        public static ReleaseManifest Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new InvalidDataException("Манифест пуст.");

            json = json.TrimStart('\uFEFF');
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
            {
                var manifest = Serializer.ReadObject(ms) as ReleaseManifest;
                if (manifest == null)
                    throw new InvalidDataException("Не удалось разобрать manifest.json.");
                return manifest;
            }
        }

        public static string Serialize(ReleaseManifest manifest)
        {
            using (var ms = new MemoryStream())
            {
                Serializer.WriteObject(ms, manifest);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        public static ReleaseManifest? TryLoadLocal(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                return Parse(File.ReadAllText(path, Encoding.UTF8));
            }
            catch
            {
                return null;
            }
        }

        public static void SaveLocal(string path, ReleaseManifest manifest)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, Serialize(manifest), Encoding.UTF8);
            if (File.Exists(path))
                File.Delete(path);
            File.Move(tmp, path);
        }

        public static void Validate(ReleaseManifest manifest, string gameDir)
        {
            if (string.IsNullOrWhiteSpace(manifest.Version))
                throw new InvalidDataException("В манифесте не указана версия (version).");

            if (manifest.Files == null || manifest.Files.Count == 0)
                throw new InvalidDataException("В манифесте нет файлов.");

            ResolveSafePath(gameDir, manifest.Exe);

            if (!string.IsNullOrWhiteSpace(manifest.LauncherUrl))
            {
                ValidateUrl(manifest.LauncherUrl!);
                if (!IsValidSha256(manifest.LauncherSha256))
                    throw new InvalidDataException("Некорректный launcherSha256 в манифесте.");
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in manifest.Files)
            {
                if (file == null)
                    throw new InvalidDataException("Пустая запись файла в манифесте.");
                ResolveSafePath(gameDir, file.Path);
                var norm = NormalizeRelPath(file.Path);
                if (!seen.Add(norm))
                    throw new InvalidDataException($"Дубликат пути в манифесте: {file.Path}");
                if (!IsValidSha256(file.Sha256))
                    throw new InvalidDataException($"Некорректный sha256 для {file.Path}");
                if (file.Size < 0)
                    throw new InvalidDataException($"Некорректный размер для {file.Path}");
                ValidateUrl(file.Url);

                if (file.Patches != null)
                {
                    foreach (var patch in file.Patches)
                    {
                        if (patch == null)
                            throw new InvalidDataException($"Пустая запись патча для {file.Path}");
                        if (!IsValidSha256(patch.FromSha256))
                            throw new InvalidDataException($"Некорректный fromSha256 патча для {file.Path}");
                        if (string.IsNullOrWhiteSpace(patch.ToSha256))
                        {
                            patch.ToSha256 = file.Sha256;
                            patch.ToSize = file.Size;
                        }
                        if (!IsValidSha256(patch.ToSha256))
                            throw new InvalidDataException($"Некорректный toSha256 патча для {file.Path}");
                        if (patch.ToSize < 0 || patch.Size <= 0)
                            throw new InvalidDataException($"Некорректные размеры патча для {file.Path}");
                        if (!IsValidSha256(patch.Sha256))
                            throw new InvalidDataException($"Некорректный sha256 патча для {file.Path}");
                        ValidateUrl(patch.Url);
                    }
                }
            }
        }

        public static string ResolveSafePath(string rootDir, string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
                throw new InvalidDataException("Пустой путь файла в манифесте.");

            if (relativePath.IndexOf(':') >= 0 || relativePath.StartsWith("/") || relativePath.StartsWith("\\"))
                throw new InvalidDataException($"Запрещённый путь в манифесте: {relativePath}");

            var normalized = NormalizeRelPath(relativePath);
            var parts = normalized.Split(Path.DirectorySeparatorChar);
            foreach (var part in parts)
            {
                if (part == ".." || part == "." || string.IsNullOrEmpty(part))
                    throw new InvalidDataException($"Запрещённый сегмент пути в манифесте: {relativePath}");
            }

            var rootFull = Path.GetFullPath(rootDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var targetFull = Path.GetFullPath(Path.Combine(rootFull, normalized));
            var rootPrefix = rootFull + Path.DirectorySeparatorChar;
            if (!targetFull.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Выход за пределы папки игры: {relativePath}");

            return targetFull;
        }

        public static string NormalizeRelPath(string relativePath)
        {
            return relativePath.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        }

        public static void ValidateUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
                throw new InvalidDataException($"Некорректный URL: {url}");

            if (uri.Scheme == Uri.UriSchemeHttps)
                return;

            // Loopback HTTP allowed for local testing only.
            if (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)
                return;

            throw new InvalidDataException($"Разрешён только HTTPS: {url}");
        }

        public static bool IsValidSha256(string? hex)
        {
            if (string.IsNullOrEmpty(hex) || hex!.Length != 64) return false;
            for (int i = 0; i < hex.Length; i++)
            {
                char c = hex[i];
                bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!ok) return false;
            }
            return true;
        }

        public static string ComputeFileSha256(string filePath)
        {
            using (var sha = SHA256.Create())
            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536))
            {
                return ToHexLower(sha.ComputeHash(fs));
            }
        }

        public static string ToHexLower(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++)
                sb.Append(bytes[i].ToString("x2"));
            return sb.ToString();
        }
    }
}
