[CmdletBinding()]
param([Parameter(Mandatory)][string]$CompilerPath,
      [Parameter(Mandatory)][string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$area = [IO.Path]::GetFullPath($OutputDirectory)
$allowed = [IO.Path]::GetFullPath((Join-Path $repo 'artifacts')).TrimEnd('\') + '\'
if (-not $area.StartsWith($allowed, [StringComparison]::OrdinalIgnoreCase)) { throw 'Use an isolated artifacts output directory.' }
New-Item -ItemType Directory -Path $area -Force | Out-Null
$production = [IO.File]::ReadAllText((Join-Path $repo 'scripts/PaneInstaller.iss'))
$dirs = [regex]::Match($production, '(?ms)^\[Dirs\]\s*(.*?)^\[Files\]').Groups[1].Value.Trim()
if (-not $dirs.Contains('uninsalwaysuninstall')) { throw 'Production empty-folder cleanup rule missing.' }
$payload = Join-Path $area 'owned-marker.txt'
'Owned fixture file' | Set-Content -LiteralPath $payload
function Run-Bounded([string]$Exe, [string[]]$Arguments) {
    $p = Start-Process -FilePath $Exe -ArgumentList $Arguments -WindowStyle Hidden -PassThru
    if (-not $p.WaitForExit(20000)) { $p.Kill(); throw 'Folder cleanup fixture timed out.' }
    if ($p.ExitCode -ne 0) { throw "Folder fixture exited $($p.ExitCode)." }
}
foreach ($case in @('existing-empty', 'new-folder', 'unrelated-file')) {
    $target = Join-Path $area $case
    if (Test-Path -LiteralPath $target) { throw 'Use a fresh fixture directory.' }
    if ($case -ne 'new-folder') { New-Item -ItemType Directory -Path $target | Out-Null }
    if ($case -eq 'unrelated-file') { 'Keep me' | Set-Content -LiteralPath (Join-Path $target 'user-note.txt') }
    $script = @"
[Setup]
AppId=PaneFolderCleanupFixture-$case
AppName=Pane folder cleanup fixture
AppVersion=1.0
DefaultDirName=$target
PrivilegesRequired=lowest
CreateUninstallRegKey=no
Uninstallable=yes
DisableProgramGroupPage=yes
OutputDir=$area
OutputBaseFilename=fixture-$case
[Dirs]
$dirs
[Files]
Source: "$payload"; DestDir: "{app}"
"@
    $iss = Join-Path $area "$case.iss"
    $script | Set-Content -LiteralPath $iss -Encoding utf8
    & $CompilerPath /Q $iss
    if ($LASTEXITCODE -ne 0) { throw 'Folder fixture compilation failed.' }
    Run-Bounded (Join-Path $area "fixture-$case.exe") @('/VERYSILENT','/SUPPRESSMSGBOXES','/SP-','/NORESTART')
    Run-Bounded (Join-Path $target 'unins000.exe') @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART')
    # The uninstaller removes its copied executable and directory after exiting.
    $until = [DateTime]::UtcNow.AddSeconds(5)
    while ([DateTime]::UtcNow -lt $until -and (Test-Path -LiteralPath (Join-Path $target 'unins000.exe'))) {
        Start-Sleep -Milliseconds 100
    }
    if ($case -eq 'unrelated-file') {
        if (-not (Test-Path -LiteralPath (Join-Path $target 'user-note.txt')) -or
            (Test-Path -LiteralPath (Join-Path $target 'owned-marker.txt'))) { throw 'Unrelated-file preservation failed.' }
    } elseif (Test-Path -LiteralPath $target) { throw "Empty folder survived: $case" }
    "PASS: $case"
}
