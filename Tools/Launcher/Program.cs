using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FbtLauncher
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string? manifestOverride = GetArgValue(args, "--manifest");
            string? gameDirOverride = GetArgValue(args, "--game-dir");
            bool skipSelfUpdate = args.Any(a => string.Equals(a, "--skip-self-update", StringComparison.OrdinalIgnoreCase));

            var exePath = Process.GetCurrentProcess().MainModule?.FileName
                ?? Assembly.GetExecutingAssembly().Location;
            GameUpdater.CleanupOldLauncherBinary(exePath);

            var baseDir = Path.GetDirectoryName(exePath) ?? Environment.CurrentDirectory;
            var gameDir = string.IsNullOrWhiteSpace(gameDirOverride)
                ? Path.Combine(baseDir, "game")
                : Path.GetFullPath(gameDirOverride);
            var localManifestPath = Path.Combine(baseDir, "local_manifest.json");
            var manifestUrl = ResolveManifestUrl(manifestOverride, baseDir);

            Application.Run(new LauncherForm(exePath, gameDir, localManifestPath, manifestUrl, skipSelfUpdate));
        }

        private static string ResolveManifestUrl(string? cliOverride, string baseDir)
        {
            if (!string.IsNullOrWhiteSpace(cliOverride))
                return cliOverride!.Trim();

            var repo = Assembly.GetExecutingAssembly()
                .GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(a => a.Key == "LauncherRepo")?.Value?.Trim();

            if (string.IsNullOrWhiteSpace(repo))
                repo = "PEPEPGADEV/fate-releases";

            return $"https://github.com/{repo}/releases/latest/download/manifest.json";
        }

        private static string? GetArgValue(string[] args, string key)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            }
            return null;
        }
    }

    internal sealed class LauncherForm : Form
    {
        private readonly string _exePath;
        private readonly string _gameDir;
        private readonly string _localManifestPath;
        private readonly string _manifestUrl;
        private readonly bool _skipSelfUpdate;
        private readonly GameUpdater _updater;

        private readonly Label _versionLabel;
        private readonly Label _statusLabel;
        private readonly Label _detailLabel;
        private readonly ProgressBar _progressBar;
        private readonly Button _primaryButton;
        private readonly Button _verifyButton;
        private readonly Button _folderButton;

        private CancellationTokenSource? _cts;
        private ReleaseManifest? _readyManifest;
        private bool _isBusy;

        public LauncherForm(
            string exePath,
            string gameDir,
            string localManifestPath,
            string manifestUrl,
            bool skipSelfUpdate)
        {
            _exePath = exePath;
            _gameDir = gameDir;
            _localManifestPath = localManifestPath;
            _manifestUrl = manifestUrl;
            _skipSelfUpdate = skipSelfUpdate;
            _updater = new GameUpdater(GameUpdater.CreateHttpClient());

            Text = "Fate Balance Tendency — Лаунчер";
            try { Icon = Icon.ExtractAssociatedIcon(_exePath); } catch { }
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(500, 238);
            BackColor = Color.FromArgb(22, 24, 31);
            ForeColor = Color.FromArgb(232, 236, 244);
            Font = new Font("Segoe UI", 9.5f);

            var titleLabel = new Label
            {
                Text = "FATE BALANCE TENDENCY",
                Font = new Font("Segoe UI Semibold", 13.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(232, 184, 75),
                Location = new Point(22, 16),
                AutoSize = true
            };

            _versionLabel = new Label
            {
                Text = "Проверка версии...",
                ForeColor = Color.FromArgb(152, 162, 179),
                Location = new Point(24, 46),
                Size = new Size(452, 20)
            };

            _statusLabel = new Label
            {
                Text = "Подключение к серверу обновлений...",
                Location = new Point(24, 80),
                Size = new Size(452, 22),
                AutoEllipsis = true
            };

            _progressBar = new ProgressBar
            {
                Location = new Point(24, 108),
                Size = new Size(452, 20),
                Style = ProgressBarStyle.Marquee,
                Minimum = 0,
                Maximum = 1000
            };

            _detailLabel = new Label
            {
                Text = "",
                ForeColor = Color.FromArgb(152, 162, 179),
                Location = new Point(24, 134),
                Size = new Size(452, 22),
                AutoEllipsis = true
            };

            _primaryButton = CreateButton("Играть", new Point(24, 174), new Size(190, 40), accent: true);
            _primaryButton.Enabled = false;
            _primaryButton.Click += OnPrimaryClick;

            _verifyButton = CreateButton("Проверить файлы", new Point(226, 174), new Size(138, 40), accent: false);
            _verifyButton.Enabled = false;
            _verifyButton.Click += (_, __) => _ = RunSyncAsync(forceVerify: true);

            _folderButton = CreateButton("Папка", new Point(376, 174), new Size(100, 40), accent: false);
            _folderButton.Click += OnOpenFolderClick;

            Controls.AddRange(new Control[]
            {
                titleLabel, _versionLabel, _statusLabel, _progressBar, _detailLabel,
                _primaryButton, _verifyButton, _folderButton
            });

            Shown += (_, __) => _ = RunSyncAsync(forceVerify: false);
            FormClosing += (_, __) => _cts?.Cancel();
        }

        private static Button CreateButton(string text, Point location, Size size, bool accent)
        {
            var btn = new Button
            {
                Text = text,
                Location = location,
                Size = size,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                BackColor = accent ? Color.FromArgb(217, 164, 65) : Color.FromArgb(37, 42, 54),
                ForeColor = accent ? Color.FromArgb(20, 22, 28) : Color.FromArgb(224, 229, 238),
                Font = new Font("Segoe UI Semibold", 9.5f, accent ? FontStyle.Bold : FontStyle.Regular)
            };
            btn.FlatAppearance.BorderSize = accent ? 0 : 1;
            btn.FlatAppearance.BorderColor = Color.FromArgb(58, 65, 82);
            return btn;
        }

        private async Task RunSyncAsync(bool forceVerify)
        {
            if (_isBusy) return;
            _isBusy = true;
            _readyManifest = null;
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;

            SetBusyUi("Проверка обновлений...", indeterminate: true);
            var local = ManifestCodec.TryLoadLocal(_localManifestPath);
            UpdateVersionText(local?.Version, null);

            var progress = new Progress<UpdateProgress>(ApplyProgress);

            try
            {
                var remote = await _updater.FetchManifestAsync(_manifestUrl, _gameDir, ct);
                UpdateVersionText(local?.Version, remote.Version);

                if (!_skipSelfUpdate)
                {
                    var currentVer = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
                    bool updatedSelf = await _updater.TrySelfUpdateAsync(remote, _exePath, currentVer, progress, ct);
                    if (updatedSelf)
                    {
                        RelaunchSelf();
                        return;
                    }
                }

                var plan = await Task.Run(() => _updater.BuildPlan(remote, _gameDir, local, forceVerify, progress, ct), ct);
                if (!plan.IsUpToDate)
                {
                    var mb = FormatBytes(plan.TotalDownloadBytes);
                    _detailLabel.Text = $"Файлов к загрузке: {plan.FilesToDownload.Count} ({mb})";
                    await _updater.ApplyPlanAsync(remote, plan, _gameDir, _localManifestPath, progress, ct);
                    UpdateVersionText(remote.Version, remote.Version);
                }

                _readyManifest = remote;
                SetReadyUi("Игра актуальна и готова к запуску.",
                    plan.IsUpToDate ? "Все файлы на месте." : $"Обновлено файлов: {plan.FilesToDownload.Count}.",
                    "Играть");
            }
            catch (OperationCanceledException)
            {
                // Window closing.
            }
            catch (IOException ex)
            {
                SetErrorUi("Файл занят (закройте запущенную игру и повторите).", ex.Message, local);
            }
            catch (UnauthorizedAccessException ex)
            {
                SetErrorUi("Нет доступа к папке игры (закройте игру или проверьте права).", ex.Message, local);
            }
            catch (Exception ex)
            {
                SetErrorUi("Не удалось обновить игру.", ex.Message, local);
            }
            finally
            {
                _isBusy = false;
            }
        }

        private void RelaunchSelf()
        {
            var args = $"--skip-self-update --game-dir \"{_gameDir}\" --manifest \"{_manifestUrl}\"";
            Process.Start(new ProcessStartInfo
            {
                FileName = _exePath,
                Arguments = args,
                UseShellExecute = false
            });
            Close();
        }

        private void OnPrimaryClick(object? sender, EventArgs e)
        {
            if (_readyManifest != null)
            {
                LaunchGame(_readyManifest.Exe);
                return;
            }

            if (_primaryButton.Text == "Играть офлайн")
            {
                var local = ManifestCodec.TryLoadLocal(_localManifestPath);
                LaunchGame(local?.Exe ?? "fbt_unity.exe");
                return;
            }

            _ = RunSyncAsync(forceVerify: false);
        }

        private void LaunchGame(string exeRelPath)
        {
            try
            {
                var fullExe = ManifestCodec.ResolveSafePath(_gameDir, exeRelPath);
                if (!File.Exists(fullExe))
                {
                    MessageBox.Show(this, "Исполняемый файл игры не найден. Нажмите «Проверить файлы».", Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                Process.Start(new ProcessStartInfo
                {
                    FileName = fullExe,
                    WorkingDirectory = _gameDir,
                    UseShellExecute = true
                });
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Ошибка запуска игры:\n{ex.Message}", Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnOpenFolderClick(object? sender, EventArgs e)
        {
            Directory.CreateDirectory(_gameDir);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{_gameDir}\"",
                UseShellExecute = true
            });
        }

        private void ApplyProgress(UpdateProgress p)
        {
            _statusLabel.Text = p.Status;
            if (p.IsIndeterminate)
            {
                _progressBar.Style = ProgressBarStyle.Marquee;
                return;
            }

            _progressBar.Style = ProgressBarStyle.Continuous;
            int val = p.BytesTotal > 0 ? (int)Math.Min(1000, p.BytesDone * 1000 / p.BytesTotal) : 0;
            _progressBar.Value = Math.Max(0, val);

            if (p.BytesPerSecond > 0)
            {
                _detailLabel.Text = $"{FormatBytes(p.BytesDone)} / {FormatBytes(p.BytesTotal)}  ({FormatBytes((long)p.BytesPerSecond)}/с)";
            }
        }

        private void UpdateVersionText(string? localVer, string? remoteVer)
        {
            var l = string.IsNullOrWhiteSpace(localVer) ? "не установлена" : localVer;
            var r = string.IsNullOrWhiteSpace(remoteVer) ? "..." : remoteVer;
            _versionLabel.Text = $"Установлена: {l}   •   Актуальная: {r}";
        }

        private void SetBusyUi(string status, bool indeterminate)
        {
            _statusLabel.Text = status;
            _detailLabel.Text = "";
            _progressBar.Style = indeterminate ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous;
            _progressBar.Value = 0;
            _primaryButton.Enabled = false;
            _verifyButton.Enabled = false;
        }

        private void SetReadyUi(string status, string detail, string buttonText)
        {
            _statusLabel.Text = status;
            _detailLabel.Text = detail;
            _progressBar.Style = ProgressBarStyle.Continuous;
            _progressBar.Value = 1000;
            _primaryButton.Text = buttonText;
            _primaryButton.Enabled = true;
            _verifyButton.Enabled = true;
        }

        private void SetErrorUi(string status, string detail, ReleaseManifest? local)
        {
            _statusLabel.Text = status;
            _detailLabel.Text = detail;
            _progressBar.Style = ProgressBarStyle.Continuous;
            _progressBar.Value = 0;

            bool canPlayOffline = false;
            if (local != null)
            {
                try
                {
                    canPlayOffline = File.Exists(ManifestCodec.ResolveSafePath(_gameDir, local.Exe));
                }
                catch { }
            }

            _primaryButton.Text = canPlayOffline ? "Играть офлайн" : "Повторить";
            _primaryButton.Enabled = true;
            _verifyButton.Enabled = true;
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes >= 1024L * 1024L * 1024L)
                return $"{bytes / (1024.0 * 1024.0 * 1024.0):F2} ГБ";
            if (bytes >= 1024L * 1024L)
                return $"{bytes / (1024.0 * 1024.0):F1} МБ";
            if (bytes >= 1024L)
                return $"{bytes / 1024.0:F0} КБ";
            return $"{bytes} Б";
        }
    }
}
