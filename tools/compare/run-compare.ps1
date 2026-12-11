# Runs the JS (Beta 6) and the C# simulation on the same scenario and compares them turn by turn.
# Usage (from the repo folder):  powershell -File tools\compare\run-compare.ps1 [-Seed 12345] [-Years 25]
param([int]$Seed = 12345, [int]$Years = 25, [string]$Out = "$env:TEMP\airline-compare")
$ErrorActionPreference = "Continue"
$root = Resolve-Path "$PSScriptRoot\..\.."
New-Item -ItemType Directory -Force $Out | Out-Null
$dotnet = "C:\Program Files\dotnet\dotnet.exe"
if (Get-Command dotnet -ErrorAction SilentlyContinue) { $dotnet = "dotnet" }
& $dotnet build -c Release -v q "$root\tools\SimCompare\SimCompare.csproj" | Select-String " error "
$js = Start-Job { param($r, $s, $y, $o) node "$r\tools\compare\run-js.js" $s $y "$o\js.jsonl" 2>&1 | Select-Object -Last 1 } -ArgumentList $root, $Seed, $Years, $Out
$sw = [Diagnostics.Stopwatch]::StartNew()
& "$root\tools\SimCompare\bin\Release\net10.0\SimCompare.exe" $Seed $Years "$Out\cs.jsonl" 2>&1 | Out-Null
$cs = $sw.Elapsed.TotalSeconds
Receive-Job $js -Wait | Out-Null
$all = $sw.Elapsed.TotalSeconds
"C# took {0:N0} s; JS finished after {1:N0} s" -f $cs, $all
node "$root\tools\compare\compare.js" "$Out\js.jsonl" "$Out\cs.jsonl"
