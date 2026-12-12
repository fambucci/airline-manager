# Builds the shareable game: builds\AirlineManager-Windows.zip. Run from anywhere.
# Needs Godot's Windows export template in %APPDATA%\Godot\export_templates\4.8.stable.mono
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
$godot = 'C:\Godot\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe'
$out = "$root\builds\AirlineManager"; $zip = "$root\builds\AirlineManager-Windows.zip"
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
if (Test-Path $zip) { Remove-Item $zip -Force }
New-Item -ItemType Directory -Force "$out\licences" | Out-Null
New-Item -ItemType File -Force "$root\builds\.gdignore" | Out-Null

$ErrorActionPreference = 'Continue'
& $godot --headless --path $root --export-release Windows "$out\AirlineManager.exe"
if ($LASTEXITCODE -ne 0 -or -not (Test-Path "$out\AirlineManager.exe")) { Write-Host 'EXPORT FAILED'; exit 1 }
& $godot --headless --path $root --script "$PSScriptRoot\licences.gd" -- "$out\licences\Godot.txt"
$ErrorActionPreference = 'Stop'

# the game's data stays in plain files next to the .exe, so it can be modded
Copy-Item "$root\data" $out -Recurse
Copy-Item "$root\mods" $out -Recurse
Get-ChildItem $out -Recurse -Force -Include *.import, .gdignore | Remove-Item -Force
Copy-Item "$root\CREDITS.md" $out
Copy-Item "$PSScriptRoot\README.txt" $out
Copy-Item "$root\assets\fonts\OFL.txt" "$out\licences\Inter-font.txt"
Copy-Item 'C:\Program Files\dotnet\LICENSE.txt' "$out\licences\DotNet.txt"
Copy-Item 'C:\Program Files\dotnet\ThirdPartyNotices.txt' "$out\licences\DotNet-third-party.txt"
Compress-Archive -Path $out -DestinationPath $zip
Write-Host ("DONE {0} ({1:N0} MB)" -f $zip, ((Get-Item $zip).Length / 1MB))
