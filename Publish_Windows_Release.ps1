<#
.SYNOPSIS
  Deprem Güvenlik Simülasyonu için Unity, Visual Studio ve .NET SDK kurulumu gerektirmeyen
  taşınabilir Windows x64 (self-contained) dağıtım klasörünü oluşturur.

.NOTES
  - Self-contained win-x64 yayınlama ilk çalıştırmada Microsoft .NET win-x64 runtime paketini
    NuGet üzerinden indirebilir (internet bağlantısı gerekir).
  - Önce Unity Editor üzerinden File > Build Settings > Windows x64 Build alınarak
    'DepremGuvenlikSimulasyonu\Builds\DepremGuvenlikSimulasyonu.exe' (ve tüm *_Data/dll dosyaları)
    üretilmelidir. Bu betik sahte/boş exe oluşturmaz.
#>
param(
    [string]$UnityBuildDir = "c:\Users\Lenovo\Desktop\UnityDepremProjesi\DepremGuvenlikSimulasyonu\Builds",
    [string]$OutputDir = "c:\Users\Lenovo\Desktop\UnityDepremProjesi\Release_Dist\DepremGuvenlikSimulasyonu_Win64"
)

$ErrorActionPreference = "Stop"
$root = "c:\Users\Lenovo\Desktop\UnityDepremProjesi"

Write-Host "=== 1/4 Dağıtım klasörü hazırlanıyor: $OutputDir ==="
New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $OutputDir "Proxy") -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $OutputDir "Game") -Force | Out-Null

Write-Host "=== 2/4 DepremSimulasyonuLauncher (win-x64 self-contained) yayınlanıyor ==="
dotnet publish (Join-Path $root "DepremSimulasyonuLauncher\DepremSimulasyonuLauncher.csproj") `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false `
    -o $OutputDir

Write-Host "=== 3/4 GeminiDialogueProxy (win-x64 self-contained) yayınlanıyor ==="
dotnet publish (Join-Path $root "GeminiDialogueProxy\GeminiDialogueProxy.csproj") `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false `
    -o (Join-Path $OutputDir "Proxy")

# Kılavuzu kopyala
Copy-Item -Path (Join-Path $root "BENI_OKU.txt") -Destination (Join-Path $OutputDir "BENI_OKU.txt") -Force

Write-Host "=== 4/4 Unity Windows x64 Build dosyaları kontrol ediliyor ==="
$unityExe = Join-Path $UnityBuildDir "DepremGuvenlikSimulasyonu.exe"
if (Test-Path $unityExe) {
    Copy-Item -Path (Join-Path $UnityBuildDir "*") -Destination (Join-Path $OutputDir "Game") -Recurse -Force
    Write-Host "TAMAMLANDI: Taşınabilir paket hazır -> $OutputDir"
} else {
    Write-Warning "Unity Windows x64 Build henüz bulunamadı: $unityExe"
    Write-Warning "Sahte/boş exe oluşturulmadı. Unity'den File > Build Settings > Windows x64 Build alıp '$UnityBuildDir' içine çıkardıktan sonra bu betiği tekrar çalıştırın."
}
