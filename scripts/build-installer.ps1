[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$SourceDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$')][string]$Version,
    [string]$CompilerPath
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$source = (Resolve-Path -LiteralPath $SourceDirectory).Path
foreach ($name in @('Pane.exe', 'Pane Runtime Setup.exe', 'THIRD_PARTY_NOTICES.md')) {
    $payload = Get-Item -LiteralPath (Join-Path $source $name) -ErrorAction Stop
    if ($payload.Length -eq 0 -or ($payload.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Invalid installer payload: $($payload.FullName)"
    }
}
if ((Get-Item -LiteralPath (Join-Path $source 'Pane.exe')).VersionInfo.ProductVersion -ne $Version) {
    throw 'The installer version must match Pane.exe ProductVersion.'
}

if (-not $CompilerPath) {
    $compilerCommand = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($compilerCommand) { $CompilerPath = $compilerCommand.Source }
    else {
        $candidates = @(
            (Join-Path $repoRoot 'artifacts\installer-tools\inno\ISCC.exe'),
            (Join-Path $env:ProgramFiles 'Inno Setup 7\ISCC.exe'),
            (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
            (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 7\ISCC.exe'),
            (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
        )
        $CompilerPath = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    }
}
if (-not $CompilerPath -or -not (Test-Path -LiteralPath $CompilerPath)) {
    throw 'Inno Setup compiler not found. Supply -CompilerPath with the path to ISCC.exe.'
}

$output = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $output -Force | Out-Null
$progressAssets = & (Join-Path $PSScriptRoot 'build-progress-assets.ps1') -OutputDirectory (Join-Path $output 'installer-assets')
& $CompilerPath /Q "/DPaneSourceDir=$source" "/DPaneOutputDir=$output" "/DPaneVersion=$Version" "/DPaneProgressAssets=$progressAssets" (Join-Path $PSScriptRoot 'PaneInstaller.iss')
if ($LASTEXITCODE -ne 0) { throw "Installer compilation failed with exit code $LASTEXITCODE." }

$installer = Join-Path $output "Pane-$Version-win-x64-Setup.exe"
if (-not (Test-Path -LiteralPath $installer) -or (Get-Item -LiteralPath $installer).Length -eq 0) {
    throw 'Installer compilation did not produce the expected executable.'
}
$hash = (Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $([IO.Path]::GetFileName($installer))" | Set-Content -LiteralPath ($installer + '.sha256') -Encoding ascii
[pscustomobject]@{ Installer = $installer; SHA256 = $hash }
