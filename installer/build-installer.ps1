param(
    [string]$InnoCompiler = (Join-Path $PSScriptRoot '.tools\InnoSetup\ISCC.exe')
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
$dotnet = Join-Path $projectRoot '.dotnet\dotnet.exe'
if (-not (Test-Path -LiteralPath $dotnet)) {
    $dotnet = (Get-Command dotnet -CommandType Application -ErrorAction Stop).Source
}
$project = Join-Path $projectRoot 'src\HaruCalendar\HaruCalendar.csproj'
$payload = Join-Path $projectRoot 'artifacts\VEGA-installer-payload'
$script = Join-Path $PSScriptRoot 'VEGA.iss'
$iconScript = Join-Path $PSScriptRoot 'build-icon.ps1'

if (-not (Test-Path -LiteralPath $InnoCompiler)) {
    throw "Inno Setup compiler not found: $InnoCompiler"
}

$env:DOTNET_CLI_HOME = Join-Path $projectRoot '.dotnet-cli-home'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

& $iconScript

& $dotnet restore $project -r win-x64 --configfile (Join-Path $projectRoot 'NuGet.Config')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& $dotnet publish $project `
    -c Release `
    -r win-x64 `
    --self-contained true `
    --no-restore `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -o $payload
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& $InnoCompiler $script
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$setup = Get-Item -LiteralPath (Join-Path $projectRoot 'artifacts\github-release\v0.2.8-preview\VEGA-Setup-0.2.8-preview.exe')
$hash = (Get-FileHash -LiteralPath $setup.FullName -Algorithm SHA256).Hash
[IO.File]::WriteAllText(($setup.FullName + '.sha256'), "$hash  $($setup.Name)" + [Environment]::NewLine)
