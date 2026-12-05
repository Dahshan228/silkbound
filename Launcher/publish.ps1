# Publishes a standalone win-x64 single-file SilkboundLauncher.exe (no .NET install needed on the friend's PC).
$ErrorActionPreference = 'Stop'
$outDir = Join-Path $PSScriptRoot 'publish'
if (Test-Path $outDir) { Remove-Item $outDir -Recurse -Force }
dotnet publish (Join-Path $PSScriptRoot 'SilkboundLauncher.csproj') `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:AllowedReferenceRelatedFileExtensions=none `
    -p:DebugType=none `
    -p:DebugSymbols=false `
    -o $outDir
if ($LASTEXITCODE -ne 0) { throw 'publish failed' }
$exe = Join-Path $outDir 'SilkboundLauncher.exe'
"published $exe ($([math]::Round((Get-Item $exe).Length / 1MB, 1)) MB)"
