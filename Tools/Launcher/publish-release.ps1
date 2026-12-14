param(
    [Parameter(Mandatory = $true)]
    [string]$Version,

    [string]$BuildDir = "Build\Windows",
    [string]$Repo = "",
    [string]$ExeName = "fbt_unity.exe",
    [string]$Notes = "",
    [switch]$FullUpload,
    [switch]$SkipLauncherBuild,
    [switch]$NoBinaryPatches,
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

$dotnetCmd = Get-Command dotnet -ErrorAction SilentlyContinue

# 1. Build launcher & diff tool
$csprojPath = Join-Path $scriptDir "FbtLauncher.csproj"
[xml]$csprojXml = Get-Content $csprojPath -Raw
$launcherVersion = ($csprojXml.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1).Trim()
if ([string]::IsNullOrWhiteSpace($launcherVersion)) { $launcherVersion = "1.0.0" }

$distDir = Join-Path $scriptDir "dist"
$launcherExe = Join-Path $distDir "FbtLauncher.exe"

if (-not $SkipLauncherBuild) {
    if (-not $dotnetCmd) {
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

$diffToolDir = Join-Path $distDir "DiffTool"
$diffToolExe = Join-Path $diffToolDir "FbtDiffTool.exe"
$diffToolCsproj = Join-Path $scriptDir "DiffTool\FbtDiffTool.csproj"
$canMakePatches = $false

if (-not $NoBinaryPatches -and -not $FullUpload -and (Test-Path $diffToolCsproj)) {
    if ($dotnetCmd) {
        Write-Host "Сборка FbtDiffTool..." -ForegroundColor DarkCyan
        New-Item -ItemType Directory -Force -Path $diffToolDir | Out-Null
        & dotnet build $diffToolCsproj -c Release -o $diffToolDir --nologo
        if ($LASTEXITCODE -eq 0 -and (Test-Path $diffToolExe)) {
            $canMakePatches = $true
        } else {
            Write-Host "Предупреждение: не удалось собрать FbtDiffTool — бинарные патчи будут пропущены." -ForegroundColor Yellow
        }
    } elseif (Test-Path $diffToolExe) {
        $canMakePatches = $true
    } else {
        Write-Host "dotnet SDK не найден — бинарные патчи пропущены." -ForegroundColor Yellow
    }
}

# 2. Load previous manifest (for incremental upload reuse & binary patch generation)
$prevByHash = @{}
$prevByPath = @{}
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
            if ($pf.path -and $pf.sha256) {
                $prevByPath[$pf.path.Replace('\', '/').ToLowerInvariant()] = $pf
            }
        }
        Write-Host "Найдено $($prevByHash.Count) файлов из прошлого релиза (версия $($prevManifest.version))." -ForegroundColor Green
    }
}

# 3. Collect shippable files (exclude Unity debug/backup folders & PDBs)
$stagingDir = Join-Path $scriptDir ".staging\$tag"
if (Test-Path $stagingDir) { Remove-Item $stagingDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stagingDir | Out-Null

$cacheDir = Join-Path $scriptDir ".cache"
New-Item -ItemType Directory -Force -Path $cacheDir | Out-Null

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

function Decompress-FromGzip([string]$GzPath, [string]$DestPath) {
    $inStream = [System.IO.File]::OpenRead($GzPath)
    try {
        $gz = New-Object System.IO.Compression.GZipStream($inStream, [System.IO.Compression.CompressionMode]::Decompress)
        try {
            $outStream = [System.IO.File]::Create($DestPath)
            try {
                $gz.CopyTo($outStream)
            } finally {
                $outStream.Dispose()
            }
        } finally {
            $gz.Dispose()
        }
    } finally {
        $inStream.Dispose()
    }
}

function Get-CachedBaseFile([string]$Hash, [string]$Url, [long]$ExpectedSize, [string]$CacheDir) {
    $cachedPath = Join-Path $CacheDir $Hash
    if (Test-Path $cachedPath) {
        $fi = Get-Item $cachedPath
        if ($fi.Length -eq $ExpectedSize) {
            return $cachedPath
        }
        Remove-Item $cachedPath -Force -ErrorAction SilentlyContinue
    }

    if ([string]::IsNullOrWhiteSpace($Url)) {
        return $null
    }

    $tmpDl = Join-Path $CacheDir "$Hash.dl.tmp"
    $tmpRaw = Join-Path $CacheDir "$Hash.raw.tmp"
    try {
        Write-Host "    Загрузка базового файла в кеш ($Hash)..." -ForegroundColor DarkGray
        Invoke-WebRequest -Uri $Url -OutFile $tmpDl -Headers @{ "User-Agent" = "FbtReleasePublisher/1.0" } -UseBasicParsing -ErrorAction Stop
        if ($Url.EndsWith(".gz", [System.StringComparison]::OrdinalIgnoreCase)) {
            Decompress-FromGzip -GzPath $tmpDl -DestPath $tmpRaw
            Remove-Item $tmpDl -Force -ErrorAction SilentlyContinue
        } else {
            Move-Item $tmpDl $tmpRaw -Force
        }

        $actualHash = (Get-FileHash -Path $tmpRaw -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($actualHash -ne $Hash) {
            Remove-Item $tmpRaw -Force -ErrorAction SilentlyContinue
            Write-Host "    Предупреждение: SHA-256 базового файла не совпал, патч пропущен." -ForegroundColor Yellow
            return $null
        }

        Move-Item $tmpRaw $cachedPath -Force
        return $cachedPath
    } catch {
        Remove-Item $tmpDl -Force -ErrorAction SilentlyContinue
        Remove-Item $tmpRaw -Force -ErrorAction SilentlyContinue
        Write-Host "    Предупреждение: не удалось загрузить базовый файл ($($_.Exception.Message)), патч пропущен." -ForegroundColor Yellow
        return $null
    }
}

function Convert-PrevPatchesToList($PrevEntry) {
    $result = New-Object System.Collections.Generic.List[object]
    if ($null -eq $PrevEntry -or $null -eq $PrevEntry.patches) {
        return $result
    }
    foreach ($p in @($PrevEntry.patches)) {
        if ($null -eq $p -or -not $p.fromSha256 -or -not $p.url -or -not $p.sha256) {
            continue
        }
        $toSha = if ($p.toSha256) { [string]$p.toSha256 } else { [string]$PrevEntry.sha256 }
        $toSz = if ($null -ne $p.toSize -and [long]$p.toSize -gt 0) { [long]$p.toSize } else { [long]$PrevEntry.size }
        $result.Add([ordered]@{
            fromSha256 = ([string]$p.fromSha256).ToLowerInvariant()
            toSha256   = $toSha.ToLowerInvariant()
            toSize     = $toSz
            size       = [long]$p.size
            sha256     = ([string]$p.sha256).ToLowerInvariant()
            url        = [string]$p.url
        })
    }
    return ,$result
}

function Select-UsefulPatchHistory($PrevPatchesList, [string]$AnchorToSha, [long]$LatestPatchSize, [long]$FullGzSize, [int]$MaxExtraHops) {
    # Walk backward from $AnchorToSha collecting up to $MaxExtraHops older edges whose cumulative size stays < 85% of full gz.
    $kept = New-Object System.Collections.Generic.List[object]
    $budget = [long]([math]::Floor($FullGzSize * 0.85))
    $curTarget = $AnchorToSha.ToLowerInvariant()
    $accumSize = $LatestPatchSize
    $visited = New-Object System.Collections.Generic.HashSet[string]
    [void]$visited.Add($curTarget)

    for ($hop = 0; $hop -lt $MaxExtraHops; $hop++) {
        $best = $null
        foreach ($p in $PrevPatchesList) {
            if ($p.toSha256 -eq $curTarget -and (-not $visited.Contains($p.fromSha256))) {
                if ($null -eq $best -or $p.size -lt $best.size) {
                    $best = $p
                }
            }
        }
        if ($null -eq $best) { break }
        if (($accumSize + $best.size) -ge $budget) { break }

        $kept.Add($best)
        $accumSize += $best.size
        $curTarget = $best.fromSha256
        [void]$visited.Add($curTarget)
    }
    return ,$kept
}

$MinPatchFileSize = [long](256 * 1024)
$MaxPatchRatio = 0.70
$MaxPatchChainHops = 5

$manifestFiles = New-Object System.Collections.Generic.List[object]
$assetsToUpload = New-Object System.Collections.Generic.List[string]
$uploadedByHash = @{}
$currentCacheTargets = @{}
$reusedCount = 0
$newCount = 0
$patchCount = 0
$uploadBytes = [long]0
$deltaUpdateBytes = [long]0
$fullChangedGzBytes = [long]0
$buildPrefix = $resolvedBuildDir + [System.IO.Path]::DirectorySeparatorChar

foreach ($file in $allFiles) {
    if (-not $file.FullName.StartsWith($buildPrefix, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Не удалось вычислить относительный путь для $($file.FullName) относительно $resolvedBuildDir"
    }
    $relPath = $file.FullName.Substring($buildPrefix.Length).Replace('\', '/')
    $relPathKey = $relPath.ToLowerInvariant()
    $hash = (Get-FileHash -Path $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    $size = [long]$file.Length

    if ($size -ge $MinPatchFileSize) {
        $currentCacheTargets[$hash] = $file.FullName
    }

    if ($prevByHash.ContainsKey($hash)) {
        $prev = $prevByHash[$hash]
        $entry = [ordered]@{
            path   = $relPath
            sha256 = $hash
            size   = $size
            gzSize = [long]$prev.gzSize
            url    = [string]$prev.url
        }
        $prevPatches = Convert-PrevPatchesToList -PrevEntry $prev
        if ($prevPatches.Count -gt 0) {
            $entry["patches"] = @($prevPatches.ToArray())
        }
        $manifestFiles.Add($entry)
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
        $fullChangedGzBytes += $gzSize

        $url = "https://github.com/$Repo/releases/download/$tag/$assetName"
        $entry = [ordered]@{
            path   = $relPath
            sha256 = $hash
            size   = $size
            gzSize = $gzSize
            url    = $url
        }

        $fileDeltaCost = $gzSize

        # Generate binary delta patch against previous release's file at the same path
        if ($canMakePatches -and $size -ge $MinPatchFileSize -and $prevByPath.ContainsKey($relPathKey)) {
            $prevSamePath = $prevByPath[$relPathKey]
            $prevSha = ([string]$prevSamePath.sha256).ToLowerInvariant()
            $prevSize = [long]$prevSamePath.size

            if ($prevSha -ne $hash -and $prevSize -ge $MinPatchFileSize) {
                $oldBasePath = Get-CachedBaseFile -Hash $prevSha -Url ([string]$prevSamePath.url) -ExpectedSize $prevSize -CacheDir $cacheDir
                if ($null -ne $oldBasePath) {
                    $patchAssetName = "p_$($prevSha.Substring(0, 8))_$($hash.Substring(0, 8))_$safeLeaf.fbtd"
                    $patchAssetPath = Join-Path $stagingDir $patchAssetName

                    Write-Host "    Дельта-патч: $relPath..." -ForegroundColor Cyan
                    $diffOut = & $diffToolExe diff $oldBasePath $file.FullName $patchAssetPath --verify 2>&1
                    if ($LASTEXITCODE -eq 0 -and (Test-Path $patchAssetPath)) {
                        $patchSize = [long](Get-Item $patchAssetPath).Length
                        $maxWorthwhile = [long]([math]::Floor($gzSize * $MaxPatchRatio))
                        if ($patchSize -gt 0 -and $patchSize -lt $maxWorthwhile) {
                            $patchSha = (Get-FileHash -Path $patchAssetPath -Algorithm SHA256).Hash.ToLowerInvariant()
                            $patchUrl = "https://github.com/$Repo/releases/download/$tag/$patchAssetName"

                            $patchList = New-Object System.Collections.Generic.List[object]
                            $patchList.Add([ordered]@{
                                fromSha256 = $prevSha
                                toSha256   = $hash
                                toSize     = $size
                                size       = $patchSize
                                sha256     = $patchSha
                                url        = $patchUrl
                            })

                            $prevHistory = Convert-PrevPatchesToList -PrevEntry $prevSamePath
                            if ($prevHistory.Count -gt 0) {
                                $keptHistory = Select-UsefulPatchHistory -PrevPatchesList $prevHistory -AnchorToSha $prevSha -LatestPatchSize $patchSize -FullGzSize $gzSize -MaxExtraHops ($MaxPatchChainHops - 1)
                                foreach ($oldPatch in $keptHistory) {
                                    $patchList.Add($oldPatch)
                                }
                            }

                            $entry["patches"] = @($patchList.ToArray())
                            $assetsToUpload.Add($patchAssetPath)
                            $uploadBytes += $patchSize
                            $fileDeltaCost = $patchSize
                            $patchCount++
                            Write-Host ("    Патч готов: {0:N2} МБ (вместо {1:N2} МБ gz, цепочка: {2} ш.)" -f ($patchSize / 1MB), ($gzSize / 1MB), $patchList.Count) -ForegroundColor Green
                        } else {
                            Remove-Item $patchAssetPath -Force -ErrorAction SilentlyContinue
                            Write-Host ("    Патч невыгоден ({0:N2} МБ vs {1:N2} МБ gz) — пропущен." -f ($patchSize / 1MB), ($gzSize / 1MB)) -ForegroundColor DarkGray
                        }
                    } else {
                        Remove-Item $patchAssetPath -Force -ErrorAction SilentlyContinue
                        Write-Host "    Предупреждение: FbtDiffTool вернул ошибку ($diffOut) — патч пропущен." -ForegroundColor Yellow
                    }
                }
            }
        }

        $deltaUpdateBytes += $fileDeltaCost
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
$manifestJson = $manifestObj | ConvertTo-Json -Depth 6
[System.IO.File]::WriteAllText($manifestPath, $manifestJson, (New-Object System.Text.UTF8Encoding($false)))
$assetsToUpload.Add($manifestPath)

Write-Host ""
Write-Host "Релиз $tag готов:" -ForegroundColor Green
Write-Host "  Файлов всего: $($manifestFiles.Count) (новых/изменённых: $newCount, переиспользовано: $reusedCount, бинарных патчей: $patchCount)"
if ($patchCount -gt 0) {
    Write-Host ("  Обновление с прошлого релиза: {0:N2} МБ (вместо {1:N2} МБ полных .gz)" -f ($deltaUpdateBytes / 1MB), ($fullChangedGzBytes / 1MB)) -ForegroundColor Cyan
}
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

# 7. Refresh local base-file cache for next release (keep only current release hashes)
Write-Host "Обновление локального кеша базовых файлов..." -ForegroundColor DarkGray
foreach ($kv in $currentCacheTargets.GetEnumerator()) {
    $dst = Join-Path $cacheDir $kv.Key
    if (-not (Test-Path $dst)) {
        Copy-Item $kv.Value $dst -Force
    }
}
foreach ($oldCached in Get-ChildItem $cacheDir -File -ErrorAction SilentlyContinue) {
    if (-not $currentCacheTargets.ContainsKey($oldCached.Name.ToLowerInvariant())) {
        Remove-Item $oldCached.FullName -Force -ErrorAction SilentlyContinue
    }
}

Remove-Item $stagingDir -Recurse -Force

# 8. Mark the top PatchNotesPanel entry as released so the next balance/mechanics edit automatically starts a new patch.
$patchNotesPath = Join-Path $repoRoot "Assets\Fbt\View\PatchNotesPanel.cs"
if (Test-Path $patchNotesPath) {
    $patchNotesText = [System.IO.File]::ReadAllText($patchNotesPath, [System.Text.Encoding]::UTF8)
    $updatedPatchNotes = [regex]::Replace(
        $patchNotesText,
        'internal\s+const\s+bool\s+LatestPatchReleased\s*=\s*false\s*;',
        'internal const bool LatestPatchReleased = true;',
        1
    )
    if ($updatedPatchNotes -ne $patchNotesText) {
        [System.IO.File]::WriteAllText($patchNotesPath, $updatedPatchNotes, (New-Object System.Text.UTF8Encoding($false)))
        Write-Host "PatchNotesPanel.LatestPatchReleased -> true (следующая правка баланса автоматически откроет новый патч)." -ForegroundColor Cyan
    }
}

Write-Host "Готово! Релиз $tag опубликован: https://github.com/$Repo/releases/tag/$tag" -ForegroundColor Green
Write-Host "Файл для друзей (один раз): $launcherExe" -ForegroundColor Green
