<#
  Baut den MouseAssist-Installer (V01): App eigenständig (ohne installiertes .NET), Dienst als einzelne EXE, MSI pro
  Benutzer. Ausgabe: installer\out\MouseAssist-<Version>.msi.

  Empfängeradresse für Rückmeldungen (nie einchecken): -SupportAddress, sonst Umgebungsvariable
  MOUSEASSIST_SUPPORT_ADDRESS, sonst installer\support-address.txt (in .gitignore). Ohne Adresse: Rückmeldungen nur
  als Datei. Die Adresse wird verschleiert eingebettet (Storage.Support.SupportAddress, gleiches Verfahren wie unten).
#>
param(
    [string]$Version = '0.1.0',
    [string]$SupportAddress
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$out = Join-Path $PSScriptRoot 'out'
$app = Join-Path $out 'app'
$agent = Join-Path $out 'agent'

if (-not $SupportAddress) { $SupportAddress = $env:MOUSEASSIST_SUPPORT_ADDRESS }
$addressFile = Join-Path $PSScriptRoot 'support-address.txt'
if (-not $SupportAddress -and (Test-Path $addressFile)) { $SupportAddress = (Get-Content $addressFile -Raw).Trim() }

$token = ''
if ($SupportAddress) {
    $key = [byte[]](0x5A, 0x13, 0xC7, 0x2E, 0x91, 0x4B, 0xE8, 0x06, 0x7D, 0xB2, 0x39, 0xF4, 0x60, 0x0D, 0xA5, 0x88)
    $bytes = [Text.Encoding]::UTF8.GetBytes($SupportAddress)
    for ($i = 0; $i -lt $bytes.Length; $i++) {
        $bytes[$i] = $bytes[$i] -bxor $key[$i % $key.Length] -bxor (($i * 31) -band 0xFF)
    }
    $token = [Convert]::ToBase64String($bytes)
    Write-Host 'Empfänger für Rückmeldungen: hinterlegt (verschleiert).'
} else {
    Write-Warning 'Keine Empfängeradresse: Rückmeldungen können nur als Datei gespeichert werden.'
}

if (Test-Path $out) { Remove-Item $out -Recurse -Force }

$common = @('-c', 'Release', '-r', 'win-x64', '--self-contained', "-p:Version=$Version", '-p:SatelliteResourceLanguages=de')
dotnet publish (Join-Path $root 'src\MouseAssist.App') @common -o $app "-p:SupportToken=$token" -p:ValidateExecutableReferencesMatchSelfContained=false
if ($LASTEXITCODE) { throw 'Veröffentlichen der App fehlgeschlagen.' }
dotnet publish (Join-Path $root 'src\MouseAssist.Agent') @common -o $agent -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishReadyToRun=true
if ($LASTEXITCODE) { throw 'Veröffentlichen des Dienstes fehlgeschlagen.' }

# Dienst als einzelne, vorkompilierte EXE (ReadyToRun: keine JIT-Pausen im Hook beim Start) neben die App; die Begleitdateien des mitgebauten Dienstes entfallen.
foreach ($name in 'MouseAssist.Agent.dll', 'MouseAssist.Agent.deps.json', 'MouseAssist.Agent.runtimeconfig.json', 'MouseAssist.Agent.pdb') {
    $path = Join-Path $app $name
    if (Test-Path $path) { Remove-Item $path }
}
Copy-Item (Join-Path $agent 'MouseAssist.Agent.exe') $app -Force

dotnet build (Join-Path $PSScriptRoot 'MouseAssist.Installer.wixproj') -c Release "-p:ProductVersion=$Version" "-p:AppDir=$app" -o $out
if ($LASTEXITCODE) { throw 'Bauen des Installers fehlgeschlagen.' }

$msi = Join-Path $out "MouseAssist-$Version.msi"
Write-Host "Fertig: $msi ($([math]::Round((Get-Item $msi).Length / 1MB, 1)) MB)"
