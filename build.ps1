param(
    [string]$SteamApps = 'D:/steam/steamapps',
    [string]$Dotnet,
    [string]$Godot,
    [string]$OriginalArtJar,
    [switch]$SmokeTest
)

$ErrorActionPreference = 'Stop'
if (!$Dotnet) {
    $Dotnet = (Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue |
        Select-Object -First 1).Source
    if (!$Dotnet) {
        $Dotnet = Join-Path $env:TEMP 'lex-dotnet9/dotnet.exe'
    }
}
if (!$Godot) {
    $Godot = Join-Path $env:TEMP 'lex-godot/Godot_v4.5.1-stable_win64_console.exe'
}
if (!(Get-Command $Dotnet -ErrorAction SilentlyContinue)) {
    throw 'Install .NET 9 or pass its executable with -Dotnet.'
}
if (!(Get-Command $Godot -ErrorAction SilentlyContinue)) {
    throw 'Pass the Godot 4.5.1 console executable with -Godot.'
}

$output = if ($SmokeTest) { 'dist-smoke' } else { 'dist' }
$dist = Join-Path $PSScriptRoot $output
& $Dotnet build "$PSScriptRoot/LexNinjaHextech.csproj" -c Release "-p:SteamApps=$SteamApps" "-p:HextechSmokeTest=$($SmokeTest.IsPresent)"
if ($LASTEXITCODE -ne 0) { throw 'C# build failed.' }

if (!$OriginalArtJar) {
    $OriginalArtJar = Join-Path $SteamApps 'workshop/content/646570/3468618252/ninja.jar'
}
$packArgs = @("$dist/LexNinjaHextech.pck")
if (Test-Path -LiteralPath $OriginalArtJar -PathType Leaf) {
    $packArgs += (Resolve-Path -LiteralPath $OriginalArtJar).Path
    Write-Host 'Packing original and bundled fallback art.'
} else {
    Write-Host 'Packing bundled fallback art.'
}
$packCache = Join-Path $PSScriptRoot 'assets/.godot'
New-Item -ItemType Directory -Path $packCache -Force | Out-Null
& $Godot --headless --log-file "$packCache/pack.log" --path "$PSScriptRoot/assets" --script pack.gd -- @packArgs
if ($LASTEXITCODE -ne 0) { throw 'Godot PCK creation failed.' }
Copy-Item -LiteralPath "$PSScriptRoot/LexNinjaHextech.json" -Destination $dist
