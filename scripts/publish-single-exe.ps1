param(
    [string]$Configuration = "Release",
    [string]$RuntimeIdentifier = "win-x64"
)

$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$projectPath = Join-Path $repoRoot "src\HackerNews.Windows\HackerNews.Windows.csproj"

Write-Host "Publishing single-file EXE..."
dotnet publish $projectPath `
    -c $Configuration `
    -r $RuntimeIdentifier `
    -p:Platform=x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:PublishTrimmed=false `
    -p:PublishReadyToRun=false `
    -p:EnableCompressionInSingleFile=true

$publishDir = Join-Path $repoRoot "src\HackerNews.Windows\bin\$Configuration\net8.0-windows10.0.19041.0\$RuntimeIdentifier\publish"
$exePath = Join-Path $publishDir "HackerNews.Windows.exe"

if (-not (Test-Path $exePath)) {
    throw "Expected executable not found: $exePath"
}

$releaseDir = Join-Path $repoRoot "release"
$stagingDir = Join-Path $releaseDir ".staging"
$zipName = "HackerNews.Windows-single-exe-$RuntimeIdentifier.zip"
$zipPath = Join-Path $releaseDir $zipName

New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null
if (Test-Path $stagingDir) { Remove-Item $stagingDir -Recurse -Force }
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
New-Item -ItemType Directory -Path $stagingDir | Out-Null

Copy-Item -Path $exePath -Destination (Join-Path $stagingDir "HackerNews.Windows.exe") -Force
Compress-Archive -Path (Join-Path $stagingDir "*") -DestinationPath $zipPath -CompressionLevel Optimal
Remove-Item $stagingDir -Recurse -Force

$hash = (Get-FileHash $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
$hashLine = "$hash  $zipName"
Set-Content -Path (Join-Path $releaseDir "SHA256SUMS.txt") -Value $hashLine

Write-Host "Release asset ready:"
Write-Host "  $zipPath"
Write-Host "Checksum:"
Write-Host "  $hashLine"

