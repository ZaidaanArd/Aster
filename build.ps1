param(
    [switch]$Release,
    [switch]$Publish,
    [switch]$Test,
    [switch]$Installer
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$dotnet = Join-Path $env:LOCALAPPDATA "Microsoft\dotnet\dotnet.exe"

if (-not (Test-Path $dotnet)) {
    $dotnet = "dotnet"
} else {
    $env:DOTNET_ROOT = Split-Path $dotnet
}

$project = Join-Path $root "src\DynamicIsland\DynamicIsland.csproj"
$tests = Join-Path $root "tests\DynamicIsland.Tests\DynamicIsland.Tests.csproj"

# Self-contained single file; only English WPF resources (saves ~5 MB of localized satellites).
$publishArgs = @(
    "-c", "Release", "-r", "win-x64", "--self-contained", "true",
    "-p:PublishSingleFile=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true",
    "-p:SatelliteResourceLanguages=en",
    "-p:DebugType=None", "-p:DebugSymbols=false"
)

if ($Test) {
    & $dotnet test $tests
    exit $LASTEXITCODE
}

if ($Installer) {
    # Inside the installer the exe is stored uncompressed: Inno's LZMA shrinks the download,
    # and the installed app starts faster and uses roughly half the memory of a compressed bundle.
    $payload = Join-Path $root "dist\installer-payload"
    & $dotnet publish $project @publishArgs "-p:EnableCompressionInSingleFile=false" -o $payload
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    $version = ([xml](Get-Content $project)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
    $iscc = @(
        (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe"),
        (Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe"),
        (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe")
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $iscc) {
        throw "Inno Setup 6 not found. Install it with: winget install JRSoftware.InnoSetup"
    }

    & $iscc "/DAppVersion=$version" "/DSourceDir=$payload" (Join-Path $root "installer\Aster.iss")
    exit $LASTEXITCODE
}

if ($Publish) {
    # Portable exe stays compressed so the single file is small.
    & $dotnet publish $project @publishArgs "-p:EnableCompressionInSingleFile=true" -o (Join-Path $root "dist")
} else {
    $configuration = if ($Release) { "Release" } else { "Debug" }
    & $dotnet build $project -c $configuration
}
