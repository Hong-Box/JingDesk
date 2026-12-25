$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$cc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if(!(Test-Path -LiteralPath $cc)){throw 'Requires Windows .NET Framework 4.8 development compiler'}
if(!(Test-Path -LiteralPath "src\desk.ico")){& .\generate-logo.ps1}
& $cc /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /win32manifest:src\app.manifest /win32icon:src\desk.ico "/out:简境桌面.exe" src\*.cs
if($LASTEXITCODE){throw 'Build failed'}
Write-Host "Built 简境桌面.exe"