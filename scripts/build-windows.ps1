<#
.SYNOPSIS
    Builds the Windows app (#302) as a zip to unpack and run: artifacts/windows/activity-tracker-v<version>-windows.zip

.DESCRIPTION
    Same script locally and in the release pipeline. Needs Windows. The zip holds a plain exe and everything it needs
    (no installer): unpack it anywhere and run ActivityTracker.Desktop.exe.

.EXAMPLE
    ./scripts/build-windows.ps1
    ./scripts/build-windows.ps1 -InstallDependencies   # CI runners: installs the maui-windows workload first
#>
[CmdletBinding()]
param(
    [switch] $InstallDependencies
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "src/ActivityTracker.Desktop/ActivityTracker.Desktop.csproj"
$output = Join-Path $root "artifacts/windows"
$publish = Join-Path $output "publish"

function Step([string] $name) { Write-Host "`n==> $name" -ForegroundColor Cyan }

function Invoke-Native {
    $exe = $args[0]
    $rest = @($args | Select-Object -Skip 1)
    & $exe @rest
    if ($LASTEXITCODE -ne 0) { throw "$exe $($rest -join ' ') failed with exit code $LASTEXITCODE" }
}

$version = ([xml](Get-Content (Join-Path $root "Directory.Build.props"))).Project.PropertyGroup.VersionPrefix

if ($InstallDependencies) {
    Step "Installing the maui-windows workload"
    Invoke-Native dotnet workload install maui-windows
}

Step "Publishing the Windows app $version"
if (Test-Path $output) { Remove-Item $output -Recurse -Force }
Invoke-Native dotnet publish $project -c Release -o $publish

Step "Zipping"
$zip = Join-Path $output "activity-tracker-v$version-windows.zip"
Compress-Archive -Path (Join-Path $publish "*") -DestinationPath $zip
Write-Host "Windows app: $zip" -ForegroundColor Green
