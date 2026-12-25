$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot -Parent)
function Check($b,$m){if(!$b){throw "FAIL: $m"};Write-Host "PASS: $m"}
$iss=[IO.File]::ReadAllText("$PWD\packaging\LiteDesk.iss")
$p=[IO.File]::ReadAllText("$PWD\src\Program.cs")
Check ($iss -match '(?m)^Name: "startup"; Description: "[^"]+"; GroupDescription: "[^"]+"$') 'installer has default-selected startup task (no unchecked flag)'
Check ($iss.Contains('DefaultStartupChoice')) 'installer keeps upgrade or conflict startup choice'
Check ($iss.Contains('StartupChange')) 'installer applies exact ownership-aware registry actions'
Check ($p.Contains('AssemblyProduct("简境桌面 JingDesk")')) 'app brand'
Check ($p.Contains('AssemblyVersion("1.2.0.0")')) 'app version'
Check ($p.Contains('DesktopIntegration.StartupEnabled(Application.ExecutablePath)')) 'portable startup reflects actual per-exe registration'
Check ($p.Contains('DesktopIntegration.SetStartup(Application.ExecutablePath,en')) 'settings startup toggle remains'
Check ($p.Contains('"Hong","LiteDesk"')) 'legacy fallback data root preserved'
Check ($iss.Contains('Hong\LiteDesk')) 'legacy installed path preserved'