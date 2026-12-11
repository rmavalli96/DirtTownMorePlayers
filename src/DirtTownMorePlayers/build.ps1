$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$outExe = Join-Path $repoRoot "DirtTownMorePlayers.exe"
$fwDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"

$cscCandidates = @(
    "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe",
    (Join-Path $fwDir "csc.exe")
)
$csc = $cscCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) { throw "No C# compiler found." }

$sources = Get-ChildItem -Path $PSScriptRoot -Filter "*.cs" | Select-Object -ExpandProperty FullName
$manifest = Join-Path $PSScriptRoot "app.manifest"

& $csc `
    /nologo `
    /target:winexe `
    /platform:x64 `
    /optimize+ `
    "/out:$outExe" `
    "/win32manifest:$manifest" `
    "/reference:$(Join-Path $fwDir 'System.dll')" `
    "/reference:$(Join-Path $fwDir 'System.Core.dll')" `
    "/reference:$(Join-Path $fwDir 'System.Drawing.dll')" `
    "/reference:$(Join-Path $fwDir 'System.Windows.Forms.dll')" `
    $sources

if ($LASTEXITCODE -ne 0) {
    throw "csc failed with exit code $LASTEXITCODE"
}
Write-Host "Built $outExe using $csc"
