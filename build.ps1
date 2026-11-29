[CmdletBinding()]
param(
    [switch]$Test
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path

# NOTE: keep this file ASCII-only: Windows PowerShell 5.1 reads .ps1 files as ANSI
# unless they have a BOM, so non-ASCII text here would be corrupted at runtime.

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) { throw "C# compiler not found: $csc" }
$fw = Split-Path -Parent $csc

$refNames = @('System.dll', 'System.Core.dll', 'System.Windows.Forms.dll', 'System.Drawing.dll', 'System.Web.Extensions.dll', 'System.IO.Compression.dll')
$refs = @()
foreach ($n in $refNames) {
    $p = Join-Path $fw $n
    if (-not (Test-Path -LiteralPath $p)) { throw "Missing reference assembly: $p" }
    $refs += $p
}

$commonSources = @('Models.cs', 'BanDatabase.cs', 'ReplayParser.cs', 'Theme.cs', 'DarkControls.cs', 'VehicleNames.cs', 'OujParser.cs', 'OujPowerService.cs', 'SqliteBanReader.cs', 'BanUpdater.cs', 'VehicleInfoService.cs', 'BoxPower.cs', 'OfficialPrefetch.cs', 'OujHtmlCache.cs') | ForEach-Object { Join-Path $root "src\$_" }
foreach ($s in $commonSources) { if (-not (Test-Path -LiteralPath $s)) { throw "Missing source file: $s" } }

$cscArgs = New-Object System.Collections.Generic.List[string]
$cscArgs.Add('/nologo')
$cscArgs.Add('/codepage:65001')
$cscArgs.Add('/optimize+')
$cscArgs.Add('/platform:anycpu')
foreach ($r in $refs) { $cscArgs.Add('/r:' + $r) }

if ($Test) {
    $outDir = Join-Path $root 'test'
    if (-not (Test-Path -LiteralPath $outDir)) { New-Item -ItemType Directory -Path $outDir | Out-Null }
    $out = Join-Path $outDir 'harness.exe'
    $testResource = Join-Path $root 'data\bans.tsv.gz'
    if (Test-Path -LiteralPath $testResource) {
        $cscArgs.Add('/resource:' + $testResource + ',BanData.bans.tsv.gz')
    }
    $testVehicles = Join-Path $root 'data\vehicles.tsv.gz'
    if (Test-Path -LiteralPath $testVehicles) {
        $cscArgs.Add('/resource:' + $testVehicles + ',VehicleData.vehicles.tsv.gz')
    }
    $cscArgs.Add('/target:exe')
    $cscArgs.Add('/main:WotBanMonitor.Harness')
    $cscArgs.Add('/out:' + $out)
    $testSources = $commonSources | Where-Object { $_ -notmatch 'OfficialPrefetch.cs' }
    $cscArgs.AddRange([string[]]$testSources)
    $cscArgs.Add((Join-Path $root 'src\Harness.cs'))
    & $csc $cscArgs
    if ($LASTEXITCODE -ne 0) { throw "Compile failed, csc exit code $LASTEXITCODE" }
    Write-Host "OK -> $out" -ForegroundColor Green
    return
}

$distDir = Join-Path $root 'dist'
if (-not (Test-Path -LiteralPath $distDir)) { New-Item -ItemType Directory -Path $distDir | Out-Null }
# Keep the compile-time output name ASCII; the launcher script renames it to the
# localized file name (csc.exe chokes on non-ANSI /out: paths).
$out = Join-Path $distDir 'WotBanMonitor.exe'
$cscArgs.Add('/target:winexe')
$cscArgs.Add('/win32manifest:' + (Join-Path $root 'app.manifest'))
$icon = Join-Path $root 'app.ico'
if (Test-Path -LiteralPath $icon) { $cscArgs.Add('/win32icon:' + $icon) }

$resource = Join-Path $root 'data\bans.tsv.gz'
if (-not (Test-Path -LiteralPath $resource)) { throw "Missing embedded ban data: $resource" }
$cscArgs.Add('/resource:' + $resource + ',BanData.bans.tsv.gz')
$vehicles = Join-Path $root 'data\vehicles.tsv.gz'
if (-not (Test-Path -LiteralPath $vehicles)) { throw "Missing embedded vehicle data: $vehicles" }
$cscArgs.Add('/resource:' + $vehicles + ',VehicleData.vehicles.tsv.gz')
$maps = Join-Path $root 'data\maps.bin.gz'
if (-not (Test-Path -LiteralPath $maps)) { throw "Missing embedded map thumbnails: $maps" }
$cscArgs.Add('/resource:' + $maps + ',MapData.maps.bin.gz')
    $wn8 = Join-Path $root 'data\wn8exp.json.gz'
    if (-not (Test-Path -LiteralPath $wn8)) { throw "Missing WN8 expected data: $wn8" }
    $cscArgs.Add('/resource:' + $wn8 + ',Wn8Data.wn8exp.json.gz')
    $wnx = Join-Path $root 'data\wnxexp.tsv.gz'
    if (-not (Test-Path -LiteralPath $wnx)) { throw "Missing WNX expected data: $wnx" }
    $cscArgs.Add('/resource:' + $wnx + ',WnxData.wnxexp.tsv.gz')
$cscArgs.Add('/out:' + $out)
$cscArgs.AddRange([string[]]$commonSources)
$cscArgs.Add((Join-Path $root 'src\MapThumbs.cs'))
$cscArgs.Add((Join-Path $root 'src\AchievementsForm.cs'))
$cscArgs.Add((Join-Path $root 'src\MyAccountForm.cs'))
$cscArgs.Add((Join-Path $root 'src\BanPlayerSearchForm.cs'))
$cscArgs.Add((Join-Path $root 'src\PlayerLookupForm.cs'))
$cscArgs.Add((Join-Path $root 'src\OujBattleService.cs'))
    $cscArgs.Add((Join-Path $root 'src\Wn8Calculator.cs'))
$cscArgs.Add((Join-Path $root 'src\BattleHistoryForm.cs'))
    $cscArgs.Add((Join-Path $root 'src\TankEncounterForm.cs'))
    $cscArgs.Add((Join-Path $root 'src\ReplayCache.cs'))
$cscArgs.Add((Join-Path $root 'src\Program.cs'))

& $csc $cscArgs
if ($LASTEXITCODE -ne 0) { throw "Compile failed, csc exit code $LASTEXITCODE" }
Write-Host "OK -> $out" -ForegroundColor Green
Write-Host ("Size: {0:N1} MB" -f ((Get-Item -LiteralPath $out).Length / 1MB))











