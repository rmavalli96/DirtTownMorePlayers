$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$outExe = Join-Path $repoRoot "DirtTownMorePlayers.exe"
$fwDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"

# Prefer a Roslyn csc from any Visual Studio edition (BuildTools, Community, Professional, Enterprise),
# newest first. The .NET Framework's own csc.exe only knows C# 5 and cannot build this source.
$vsRoslyn = @("C:\Program Files\Microsoft Visual Studio", "C:\Program Files (x86)\Microsoft Visual Studio") |
    Where-Object { Test-Path $_ } |
    ForEach-Object { Get-ChildItem $_ -Directory } |
    Sort-Object Name -Descending |
    ForEach-Object { Get-ChildItem $_.FullName -Directory } |
    ForEach-Object { Join-Path $_.FullName "MSBuild\Current\Bin\Roslyn\csc.exe" }
$cscCandidates = @($vsRoslyn) + @((Join-Path $fwDir "csc.exe"))
$csc = $cscCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if ($csc -eq (Join-Path $fwDir "csc.exe")) { Write-Warning "Only the C# 5 compiler was found; install Visual Studio Build Tools if the build fails." }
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
