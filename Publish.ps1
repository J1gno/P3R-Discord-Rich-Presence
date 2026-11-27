<#
.SYNOPSIS
    Builds and packages p3rpc.rpc for Reloaded-II, GitHub Releases, and GameBanana 1-Click Install.
.DESCRIPTION
    Publishes a Release build into an isolated temp folder and runs Reloaded.Publisher.exe
    to produce the GameBanana 1-click package + p3rpc.rpc.ReleaseMetadata.json in Publish/ToUpload/GameBanana.
#>
[cmdletbinding()]
param (
    [string]$ProjectPath = "p3rpc.rpc/p3rpc.rpc.csproj",
    [string]$PackageName = "p3rpc.rpc",
    [string]$PublishOutputDir = "Publish/ToUpload",
    [string]$ChangelogPath = "",
    [switch]$BuildR2R
)

$ErrorActionPreference = "Stop"
Split-Path $MyInvocation.MyCommand.Path | Push-Location
try {
    [Environment]::CurrentDirectory = $PWD
    $publishBuildDir = "Publish/Builds/CurrentVersion"
    $tempBuildDir = "Publish/Builds/TempBuild"
    $gameBananaOutDir = "$PublishOutputDir/GameBanana"
    $reloadedToolsDir = "Publish/Tools/Reloaded-Tools"
    $reloadedPublisher = "$reloadedToolsDir/Reloaded.Publisher.exe"

    if (-not (Test-Path $reloadedPublisher)) {
        Write-Host "Downloading Reloaded-II Publisher Tools..."
        $tmpZip = Join-Path ([System.IO.Path]::GetTempPath()) "Reloaded-Tools.zip"
        Invoke-WebRequest -Uri "https://github.com/Reloaded-Project/Reloaded-II/releases/latest/download/Tools.zip" -OutFile $tmpZip
        New-Item -ItemType Directory -Force -Path $reloadedToolsDir | Out-Null
        Expand-Archive -LiteralPath $tmpZip -DestinationPath $reloadedToolsDir -Force
        Remove-Item $tmpZip -ErrorAction SilentlyContinue
    }

    Remove-Item $publishBuildDir, $tempBuildDir, $gameBananaOutDir -Recurse -Force -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force -Path $publishBuildDir, $gameBananaOutDir | Out-Null

    dotnet restore $ProjectPath
    if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed." }

    if ($BuildR2R) {
        dotnet publish $ProjectPath -c Release -r win-x64 --self-contained false -o "$publishBuildDir/x64" /p:PublishReadyToRun=true /p:OutputPath="$PWD/$tempBuildDir/x64"
        if ($LASTEXITCODE -ne 0) { throw "dotnet publish (R2R) failed." }
        Move-Item "$publishBuildDir/x64/ModConfig.json" "$publishBuildDir/ModConfig.json" -Force
        if (Test-Path "$publishBuildDir/x64/Preview.png") {
            Move-Item "$publishBuildDir/x64/Preview.png" "$publishBuildDir/Preview.png" -Force
        }
    } else {
        dotnet publish $ProjectPath -c Release --self-contained false -o $publishBuildDir /p:OutputPath="$PWD/$tempBuildDir"
        if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }
    }

    Remove-Item $tempBuildDir -Recurse -Force -ErrorAction SilentlyContinue
    Get-ChildItem $publishBuildDir -Include *.pdb, *.xml, *.exe -Recurse | Remove-Item -Force -ErrorAction SilentlyContinue

    $pubArgs = @(
        "--modfolder", $publishBuildDir,
        "--packagename", $PackageName,
        "--outputfolder", $gameBananaOutDir,
        "--publishtarget", "GameBanana"
    )
    if ($ChangelogPath) {
        $pubArgs += @("--changelogpath", [System.IO.Path]::GetFullPath($ChangelogPath))
    }

    # Reloaded.Publisher.exe targets .NET 5; allow roll-forward onto installed .NET 8/9/10 runtimes.
    $prevRollForward = $env:DOTNET_ROLL_FORWARD
    $env:DOTNET_ROLL_FORWARD = "Major"
    try {
        & $reloadedPublisher @pubArgs
        if ($LASTEXITCODE -ne 0) { throw "Reloaded.Publisher.exe failed with exit code $LASTEXITCODE." }
    } finally {
        $env:DOTNET_ROLL_FORWARD = $prevRollForward
    }

    Write-Host "Release package ready in: $gameBananaOutDir"
} finally {
    Pop-Location
}
