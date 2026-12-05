param(
    [Parameter(Mandatory = $true)]
    [string]$Version,

    [string]$BuildDir = "Build\Windows",
    [string]$Repo = "",
    [string]$ExeName = "fbt_unity.exe",
    [string]$Notes = "",
    [switch]$FullUpload,
    [switch]$SkipLauncherBuild,
    [switch]$DryRun,
    [string]$PreviousManifestPath = ""
)

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = (Resolve-Path (Join-Path $scriptDir "..\..")).Path

if ([string]::IsNullOrWhiteSpace($Repo)) {
    $repoFile = Join-Path $scriptDir "repo.txt"
    if (-not (Test-Path $repoFile)) {
        throw "Не указан -Repo и не найден $repoFile"
    }
    $Repo = (Get-Content $repoFile -Raw).Trim()
}

$cleanVersion = $Version.Trim().TrimStart('v', 'V')
if ([string]::IsNullOrWhiteSpace($cleanVersion)) {
    throw "Укажите версию, например: -Version 0.1.0"
}
$tag = "v$cleanVersion"

$resolvedBuildDir = if ([System.IO.Path]::IsPathRooted($BuildDir)) {
    $BuildDir
} else {
    Join-Path $repoRoot $BuildDir
}
if (-not (Test-Path $resolvedBuildDir)) {
    throw "Папка билда не найдена: $resolvedBuildDir"
}
$resolvedBuildDir = (Get-Item $resolvedBuildDir).FullName.TrimEnd('\', '/')

if (-not (Test-Path (Join-Path $resolvedBuildDir $ExeName))) {
    throw "В папке билда не найден $ExeName ($resolvedBuildDir)"
}

$ghExe = $null
if (-not $DryRun) {
    $ghCmd = Get-Command gh -ErrorAction SilentlyContinue
    if ($ghCmd) {
        $ghExe = $ghCmd.Source
    } elseif (Test-Path "C:\Program Files\GitHub CLI\gh.exe") {
        $ghExe = "C:\Program Files\GitHub CLI\gh.exe"
    } else {
        throw "Не найден GitHub CLI (gh). Установите: winget install GitHub.cli && gh auth login"
    }
    & $ghExe auth status *> $null
    if ($LASTEXITCODE -ne 0) {
        throw "GitHub CLI не авторизован. Выполните: gh auth login"
    }
}

# 1. Build launcher
$csprojPath = Join-Path $scriptDir "FbtLauncher.csproj"
[xml]$csprojXml = Get-Content $csprojPath -Raw
$launcherVersion = ($csprojXml.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1).Trim()
if ([string]::IsNullOrWhiteSpace($launcherVersion)) { $launcherVersion = "1.0.0" }

$distDir = Join-Path $scriptDir "dist"
$launcherExe = Join-Path $distDir "FbtLauncher.exe"

if (-not $SkipLauncherBuild) {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        Write-Host "dotnet SDK не найден — сборка лаунчера пропущена (будет переиспользован прошлый)." -ForegroundColor Yellow
        $SkipLauncherBuild = $true
    } else {
        Write-Host "Сборка FbtLauncher.exe (repo=$Repo, v$launcherVersion)..." -ForegroundColor Cyan
        New-Item -ItemType Directory -Force -Path $distDir | Out-Null
        & dotnet build $csprojPath -c Release "-p:LauncherRepo=$Repo" -o $distDir --nologo
        if ($LASTEXITCODE -ne 0) {
            throw "Ошибка сборки FbtLauncher.csproj"
        }
    }
}

# 2. Load previous manifest (for incremental upload reuse)
$prevByHash = @{}
$prevManifest = $null
if (-not $FullUpload) {
    if (-not [string]::IsNullOrWhiteSpace($PreviousManifestPath) -and (Test-Path $PreviousManifestPath)) {
        $prevManifest = Get-Content $PreviousManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
    } elseif (-not $DryRun) {
        $prevUrl = "https://github.com/$Repo/releases/latest/download/manifest.json"
        try {
            Write-Host "Проверка предыдущего релиза ($prevUrl)..." -ForegroundColor DarkGray
            $prevJson = Invoke-RestMethod -Uri $prevUrl -Headers @{ "User-Agent" = "FbtReleasePublisher/1.0" } -ErrorAction Stop
            if ($prevJson -is [string]) {
                $prevManifest = $prevJson | ConvertFrom-Json
            } else {
                $prevManifest = $prevJson
            }
        } catch {
            Write-Host "Предыдущий manifest.json не найден — будет полная загрузка." -ForegroundColor Yellow
        }
    }

    if ($null -ne $prevManifest -and $null -ne $prevManifest.files) {
        foreach ($pf in $prevManifest.files) {
            if ($pf.sha256 -and $pf.url) {
                $prevByHash[$pf.sha256.ToLowerInvariant()] = $pf
            }
        }
        Write-Host "Найдено $($prevByHash.Count) файлов из прошлого релиза (версия $($prevManifest.version))." -ForegroundColor Green
    }
}

# 3. Collect shippable files (exclude Unity debug/backup folders & PDBs)
$stagingDir = Join-Path $scriptDir ".staging\$tag"
if (Test-Path $stagingDir) { Remove-Item $stagingDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stagingDir | Out-Null

$allFiles = Get-ChildItem $resolvedBuildDir -Recurse -File | Where-Object {
    $_.FullName -notmatch 'BackUpThisFolder|DoNotShip' -and $_.Extension -ne '.pdb'
} | Sort-Object FullName

if ($allFiles.Count -eq 0) {
    throw "В $resolvedBuildDir нет файлов для публикации."
}

function Compress-ToGzip([string]$SourcePath, [string]$DestPath) {
    $inStream = [System.IO.File]::OpenRead($SourcePath)
    try {
        $outStream = [System.IO.File]::Create($DestPath)
        try {
            if ($inStream.Length -eq 0) {
                # .NET Framework GZipStream writes 0 bytes for an empty input, which GitHub Releases rejects with HTTP 400 Bad Content-Length.
                # Emit a valid 20-byte RFC 1952 empty gzip stream so the launcher decompresses it cleanly to 0 bytes.
                [byte[]]$emptyGzip = 0x1f, 0x8b, 0x08, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x0b, 0x03, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00
                $outStream.Write($emptyGzip, 0, $emptyGzip.Length)
            } else {
                $gz = New-Object System.IO.Compression.GZipStream($outStream, [System.IO.Compression.CompressionLevel]::Optimal)
                try {
                    $inStream.CopyTo($gz)
                } finally {
                    $gz.Dispose()
                }
            }
        } finally {
            $outStream.Dispose()
        }
    } finally {
        $inStream.Dispose()
    }
}

$manifestFiles = New-Object System.Collections.Generic.List[object]
$assetsToUpload = New-Object System.Collections.Generic.List[string]
$uploadedByHash = @{}
$reusedCount = 0
$newCount = 0
$uploadBytes = [long]0
$buildPrefix = $resolvedBuildDir + [System.IO.Path]::DirectorySeparatorChar

foreach ($file in $allFiles) {
    if (-not $file.FullName.StartsWith($buildPrefix, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Не удалось вычислить относительный путь для $($file.FullName) относительно $resolvedBuildDir"
    }
    $relPath = $file.FullName.Substring($buildPrefix.Length).Replace('\', '/')
    $hash = (Get-FileHash -Path $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    $size = [long]$file.Length

    if ($prevByHash.ContainsKey($hash)) {
        $prev = $prevByHash[$hash]
        $manifestFiles.Add([ordered]@{
            path   = $relPath
            sha256 = $hash
            size   = $size
            gzSize = [long]$prev.gzSize
            url    = [string]$prev.url
        })
        $reusedCount++
    } elseif ($uploadedByHash.ContainsKey($hash)) {
        $same = $uploadedByHash[$hash]
        $manifestFiles.Add([ordered]@{
            path   = $relPath
            sha256 = $hash
            size   = $size
            gzSize = [long]$same.gzSize
            url    = [string]$same.url
        })
        $reusedCount++
    } else {
        # Sanitize asset name so GitHub Releases never rewrites spaces/special chars in the download URL.
        $safeLeaf = [System.Text.RegularExpressions.Regex]::Replace($file.Name, '[^A-Za-z0-9._-]', '_')
        $assetName = "f_$($hash.Substring(0, 8))_$safeLeaf.gz"
        $assetPath = Join-Path $stagingDir $assetName

        Write-Host "  Сжатие: $relPath ($([math]::Round($size / 1MB, 1)) МБ)..." -ForegroundColor DarkCyan
        Compress-ToGzip -SourcePath $file.FullName -DestPath $assetPath
        $gzSize = [long](Get-Item $assetPath).Length
        $uploadBytes += $gzSize

        $url = "https://github.com/$Repo/releases/download/$tag/$assetName"
        $entry = [ordered]@{
            path   = $relPath
            sha256 = $hash
            size   = $size
            gzSize = $gzSize
            url    = $url
        }
        $manifestFiles.Add($entry)
        $uploadedByHash[$hash] = $entry
        $assetsToUpload.Add($assetPath)
        $newCount++
    }
}

# 4. Launcher self-update metadata
if (Test-Path $launcherExe) {
    $launcherHash = (Get-FileHash -Path $launcherExe -Algorithm SHA256).Hash.ToLowerInvariant()
    $reuseLauncher = ($null -ne $prevManifest) `
        -and ($prevManifest.launcherSha256 -and $prevManifest.launcherSha256.ToLowerInvariant() -eq $launcherHash) `
        -and (-not [string]::IsNullOrWhiteSpace($prevManifest.launcherUrl))

    if ($reuseLauncher) {
        $launcherUrl = [string]$prevManifest.launcherUrl
        $launcherVerOut = if ($prevManifest.launcherVersion) { [string]$prevManifest.launcherVersion } else { $launcherVersion }
    } else {
        $launcherAsset = Join-Path $stagingDir "FbtLauncher.exe"
        Copy-Item $launcherExe $launcherAsset -Force
        $assetsToUpload.Add($launcherAsset)
        $uploadBytes += [long](Get-Item $launcherAsset).Length
        $launcherUrl = "https://github.com/$Repo/releases/download/$tag/FbtLauncher.exe"
        $launcherVerOut = $launcherVersion
    }
} elseif ($null -ne $prevManifest -and $prevManifest.launcherUrl -and $prevManifest.launcherSha256) {
    $launcherHash = [string]$prevManifest.launcherSha256
    $launcherUrl = [string]$prevManifest.launcherUrl
    $launcherVerOut = if ($prevManifest.launcherVersion) { [string]$prevManifest.launcherVersion } else { $launcherVersion }
} else {
    throw "Не найден FbtLauncher.exe ($launcherExe) и нет данных лаунчера в прошлом релизе. Установите .NET SDK для первой сборки лаунчера."
}

# 5. Write manifest.json (UTF-8 without BOM)
$manifestObj = [ordered]@{
    version         = $cleanVersion
    exe             = $ExeName
    launcherVersion = $launcherVerOut
    launcherUrl     = $launcherUrl
    launcherSha256  = $launcherHash
    files           = $manifestFiles.ToArray()
}

$manifestPath = Join-Path $stagingDir "manifest.json"
$manifestJson = $manifestObj | ConvertTo-Json -Depth 5
[System.IO.File]::WriteAllText($manifestPath, $manifestJson, (New-Object System.Text.UTF8Encoding($false)))
$assetsToUpload.Add($manifestPath)

Write-Host ""
Write-Host "Релиз $tag готов:" -ForegroundColor Green
Write-Host "  Файлов всего: $($manifestFiles.Count) (новых/изменённых: $newCount, переиспользовано: $reusedCount)"
Write-Host "  К загрузке на GitHub: $([math]::Round($uploadBytes / 1MB, 2)) МБ ($($assetsToUpload.Count) ассетов)"

if ($DryRun) {
    Write-Host "  [DryRun] Папка стейджинга: $stagingDir" -ForegroundColor Yellow
    return
}

# 6. Publish atomically: create draft -> upload assets -> publish
if ([string]::IsNullOrWhiteSpace($Notes)) {
    $Notes = "Обновление $tag (изменено файлов: $newCount)."
}

Write-Host "Создание черновика релиза $tag в $Repo..." -ForegroundColor Cyan
& $ghExe release create $tag --repo $Repo --title $tag --notes $Notes --draft
if ($LASTEXITCODE -ne 0) {
    throw "Не удалось создать релиз $tag"
}

Write-Host "Загрузка файлов..." -ForegroundColor Cyan
& $ghExe release upload $tag @assetsToUpload --repo $Repo --clobber
if ($LASTEXITCODE -ne 0) {
    throw "Ошибка загрузки файлов. Черновик $tag остался неопубликованным."
}

Write-Host "Публикация релиза $tag..." -ForegroundColor Cyan
& $ghExe release edit $tag --repo $Repo --draft=false
if ($LASTEXITCODE -ne 0) {
    throw "Не удалось опубликовать релиз $tag"
}

Remove-Item $stagingDir -Recurse -Force
Write-Host "Готово! Релиз $tag опубликован: https://github.com/$Repo/releases/tag/$tag" -ForegroundColor Green
Write-Host "Файл для друзей (один раз): $launcherExe" -ForegroundColor Green
