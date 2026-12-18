[CmdletBinding()]
param([Parameter(Mandatory)][string]$OutputDirectory)

$ErrorActionPreference = 'Stop'
$output = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $output -Force | Out-Null
$framework = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$generator = Join-Path $output 'PaneProgressAssets.exe'
& $compiler /nologo /target:exe /optimize+ /platform:x64 "/out:$generator" /reference:System.Drawing.dll `
    (Join-Path $PSScriptRoot 'PaneProgressRenderer.cs') (Join-Path $PSScriptRoot 'PaneProgressAssets.cs')
if ($LASTEXITCODE -ne 0) { throw 'Progress asset compilation failed.' }
$sheet = Join-Path $output 'PaneProgressFrames.bmp'
& $generator $sheet
if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $sheet)) { throw 'Progress asset rendering failed.' }
$sheet
