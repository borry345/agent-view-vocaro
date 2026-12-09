<#
  Builds the distributable folder (TECH_SPEC F16 deployment layout):
    <Output>\agentview.exe            self-contained single-file WPF app (native libraries stay next to the exe, no trimming)
    <Output>\*.dll                    native libraries not bundled (IncludeNativeLibrariesForSelfExtract=false)
    <Output>\assets\                  sprites and UI images (placeholders are generated at runtime when PNGs are missing)
    <Output>\data-reference\          reference copies of the default data and schemas (never read by the app)
    <Output>\hook\agentview-hook.exe  hook writer (plan 1 NativeAOT; -HookMode SingleFile = plan 2)
  Usage: powershell -NoProfile -File publish.ps1 [-Output <folder>] [-HookMode Aot|SingleFile]
  Measurement of the result (extraction, size, start time) is M22.
#>
param(
    [string]$Output = (Join-Path $PSScriptRoot "publish\agentview"),
    [ValidateSet("Aot", "SingleFile")][string]$HookMode = "Aot"
)

$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

# M14: the NativeAOT toolchain locates the C++ linker through vswhere, which lives in the VS Installer folder; shells such as
# Git Bash do not define ProgramFiles(x86). Both are fixed for this process only.
$programFilesX86 = [Environment]::GetEnvironmentVariable("ProgramFiles(x86)")
if ([string]::IsNullOrEmpty($programFilesX86)) {
    $programFilesX86 = "C:\Program Files (x86)"
    [Environment]::SetEnvironmentVariable("ProgramFiles(x86)", $programFilesX86, "Process")
}
$vsInstaller = Join-Path $programFilesX86 "Microsoft Visual Studio\Installer"
if ((Test-Path $vsInstaller) -and (($env:PATH -split ';') -notcontains $vsInstaller)) {
    $env:PATH = $vsInstaller + ";" + $env:PATH
}

function Invoke-Step([string]$Name, [string[]]$Arguments) {
    Write-Host "== $Name"
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$Name failed with exit code $LASTEXITCODE."
    }
}

if (Test-Path $Output) {
    Remove-Item -Recurse -Force $Output
}

Invoke-Step "publish app" @(
    "publish", "src/AgentView.App/AgentView.App.csproj",
    "-c", "Release", "-r", "win-x64", "--self-contained", "true",
    "-p:PublishSingleFile=true", "-p:IncludeNativeLibrariesForSelfExtract=false", "-p:PublishTrimmed=false",
    "-o", $Output)

Invoke-Step "publish hook ($HookMode)" @(
    "publish", "src/AgentView.Hook/AgentView.Hook.csproj",
    "-c", "Release", "-r", "win-x64", "-p:AgentViewHookMode=$HookMode",
    "-o", (Join-Path $Output "hook"))

$expected = @(
    (Join-Path $Output "agentview.exe"),
    (Join-Path $Output "hook\agentview-hook.exe"),
    (Join-Path $Output "data-reference")
)
foreach ($path in $expected) {
    if (-not (Test-Path $path)) {
        throw "Missing in the output: $path"
    }
}

if (-not (Test-Path (Join-Path $Output "assets"))) {
    # No PNG assets yet: create the folder so the documented layout exists; the app generates placeholders.
    New-Item -ItemType Directory -Path (Join-Path $Output "assets") | Out-Null
}

Write-Host "== done: $Output"
Get-ChildItem $Output | Select-Object Name, Length | Format-Table -AutoSize
