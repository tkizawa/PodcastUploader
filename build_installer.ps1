param(
    [ValidateSet("x64", "arm64", "all")]
    [string]$Architecture
)

$ErrorActionPreference = "Stop"

# スクリプトディレクトリの確実な取得
$scriptDir = $PSScriptRoot
if (-not $scriptDir) {
    $scriptDir = Split-Path -Parent -Path $MyInvocation.MyCommand.Definition
    if (-not $scriptDir) {
        $scriptDir = (Get-Location).Path
    }
}

# プロジェクト情報およびバージョンの取得
$projPath = Join-Path $scriptDir "PodcastUploader.csproj"
[xml]$projXml = Get-Content $projPath
$versionNode = $projXml.SelectSingleNode("//Version")
$version = if ($versionNode) { $versionNode.InnerText } else { $null }
if (-not $version) {
    $fileVersionNode = $projXml.SelectSingleNode("//FileVersion")
    $version = if ($fileVersionNode) { $fileVersionNode.InnerText } else { "1.0.0.0" }
}

# 出力先ディレクトリ (規約: .\Installer)
$installerDir = Join-Path $scriptDir "Installer"

# 対象アーキテクチャの決定 (指定がなければ実行環境に合わせる)
$targetArchs = if ($Architecture -eq "all") {
    @("x64", "arm64")
} elseif ($Architecture) {
    @($Architecture)
} else {
    $currentArch = if ([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture -eq [System.Runtime.InteropServices.Architecture]::Arm64) { "arm64" } else { "x64" }
    @($currentArch)
}

Write-Host "=== PodcastUploader スタンドアロンインストーラー作成 (v$version) ===" -ForegroundColor Cyan

# 出力先ディレクトリ (規約: .\Installer)
if (-not (Test-Path $installerDir)) {
    New-Item -ItemType Directory -Path $installerDir | Out-Null
}

# Inno Setup コンパイラの検出
Write-Host "Checking for Inno Setup Compiler..." -ForegroundColor Green
$innoCandidates = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe"
)

$innoSetupPath = $null
foreach ($cand in $innoCandidates) {
    if (Test-Path $cand) {
        $innoSetupPath = $cand
        break
    }
}

if (-not $innoSetupPath) {
    Write-Host "Inno Setup Compiler not found. Attempting to install via winget..." -ForegroundColor Yellow
    winget install --id JRSoftware.InnoSetup -e --accept-source-agreements --accept-package-agreements
    Start-Sleep -Seconds 3

    foreach ($cand in $innoCandidates) {
        if (Test-Path $cand) {
            $innoSetupPath = $cand
            break
        }
    }

    if (-not $innoSetupPath) {
        Write-Error "Failed to locate or install Inno Setup. Please install Inno Setup 6 manually."
        exit 1
    }
}

Write-Host "Inno Setup Compiler found: $innoSetupPath" -ForegroundColor Gray

$issFile = Join-Path $scriptDir "installer.iss"
if (-not (Test-Path $issFile)) {
    Write-Error "Installer script not found: $issFile"
    exit 1
}

$builtFiles = @()

foreach ($arch in $targetArchs) {
    Write-Host ""
    Write-Host "--------------------------------------------------" -ForegroundColor Cyan
    Write-Host "Building & Packaging for Architecture: $arch" -ForegroundColor Cyan
    Write-Host "--------------------------------------------------" -ForegroundColor Cyan

    Write-Host "Publishing PodcastUploader for win-$arch..." -ForegroundColor Green
    dotnet publish "$projPath" -c Release -r "win-$arch" --self-contained true

    if ($LASTEXITCODE -ne 0) {
        Write-Error "Failed to publish PodcastUploader for win-$arch."
        exit $LASTEXITCODE
    }

    $publishDir = Join-Path $scriptDir "bin\Release\net10.0-windows\win-$arch\publish"
    if (-not (Test-Path $publishDir)) {
        # フォールバック (プラットフォーム構成によるパス違いへの対応)
        $publishDir = Join-Path $scriptDir "bin\$arch\Release\net10.0-windows\win-$arch\publish"
    }

    if (-not (Test-Path $publishDir)) {
        Write-Error "Publish directory not found: $publishDir"
        exit 1
    }

    $outputBaseFilename = "PodcastUploader_Setup_v${version}_$arch"

    Write-Host "Compiling Installer using Inno Setup ($outputBaseFilename.exe)..." -ForegroundColor Green
    & "$innoSetupPath" "/DMyAppVersion=$version" "/DMyAppArch=$arch" "/DMyOutputDir=$installerDir" "/DMyOutputFilename=$outputBaseFilename" "/DMySourceDir=$publishDir" "$issFile"

    if ($LASTEXITCODE -ne 0) {
        Write-Error "Failed to compile the installer for win-$arch."
        exit $LASTEXITCODE
    }

    $targetExe = Join-Path $installerDir "$outputBaseFilename.exe"
    if (Test-Path $targetExe) {
        $fileInfo = Get-Item $targetExe
        $hashInfo = Get-FileHash -Path $targetExe -Algorithm SHA256
        $sizeMB = [math]::Round($fileInfo.Length / 1MB, 2)
        $builtFiles += [PSCustomObject]@{
            Arch     = $arch
            Path     = $fileInfo.FullName
            FileName = $fileInfo.Name
            SizeMB   = $sizeMB
            SizeByte = $fileInfo.Length
            SHA256   = $hashInfo.Hash
        }
    } else {
        Write-Warning "Output file not found: $targetExe"
    }
}

Write-Host ""
Write-Host "==================================================" -ForegroundColor Green
Write-Host "すべてのインストーラーの作成が完了しました" -ForegroundColor Green
Write-Host "==================================================" -ForegroundColor Green
foreach ($item in $builtFiles) {
    Write-Host "[$($item.Arch)] $($item.FileName)" -ForegroundColor Yellow
    Write-Host "  パス:    $($item.Path)" -ForegroundColor White
    Write-Host "  サイズ:  $($item.SizeMB) MB ($($item.SizeByte) bytes)" -ForegroundColor White
    Write-Host "  SHA256:  $($item.SHA256)" -ForegroundColor White
}
