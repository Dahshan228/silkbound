# Publishes the release's two launchers, standalone single files (no .NET install needed on the player's PC):
#   SilkboundLauncher.exe          (win-x64, this project)
#   SilkboundLauncher-linux-x64    (Launcher.Linux, the same page in the player's browser)
$ErrorActionPreference = 'Stop'
$outDir = Join-Path $PSScriptRoot 'publish'
if (Test-Path $outDir) { Remove-Item $outDir -Recurse -Force }

function Publish-Launcher([string]$Project, [string]$Runtime, [string]$Out) {
    dotnet publish $Project `
        -c Release `
        -r $Runtime `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:AllowedReferenceRelatedFileExtensions=none `
        -p:DebugType=none `
        -p:DebugSymbols=false `
        -o $Out
    if ($LASTEXITCODE -ne 0) { throw "publish failed: $Project" }
}

Publish-Launcher (Join-Path $PSScriptRoot 'SilkboundLauncher.csproj') 'win-x64' $outDir
$exe = Join-Path $outDir 'SilkboundLauncher.exe'
"published $exe ($([math]::Round((Get-Item $exe).Length / 1MB, 1)) MB)"

$linuxOut = Join-Path $outDir 'linux'
Publish-Launcher (Join-Path (Split-Path $PSScriptRoot) 'Launcher.Linux\SilkboundLauncher.Linux.csproj') 'linux-x64' $linuxOut
$linux = Join-Path $outDir 'SilkboundLauncher-linux-x64'
Move-Item (Join-Path $linuxOut 'SilkboundLauncher') $linux
Remove-Item $linuxOut -Recurse -Force
"published $linux ($([math]::Round((Get-Item $linux).Length / 1MB, 1)) MB)"
