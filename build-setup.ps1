# Builds ORTS Consist Maker Utility and its installer: dist\ORTS-Consist-Maker-Utility-Setup-<version>.exe, plus
# dist\ORTS-Consist-Maker-Utility-Setup.exe (same file, fixed name, so the GitHub "latest" download link always works).
# Needs: Windows 10/11 (.NET Framework 4.8 + its C# compiler are built in) and Inno Setup 6 (jrsoftware.org).
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'build.ps1') | Out-Null
& (Join-Path $PSScriptRoot 'installer\make-wizard-images.ps1') | Out-Null
$iss = Join-Path $PSScriptRoot 'installer\ConsistMaker.iss'
$version = ([regex]::Match((Get-Content $iss -Raw), '#define AppVersion "([^"]+)"')).Groups[1].Value
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Inno Setup 6 not found. Install it from https://jrsoftware.org/isinfo.php" }
& $iscc /Q $iss
if ($LASTEXITCODE -ne 0) { throw "Installer build failed" }
$setup = Join-Path $PSScriptRoot "dist\ORTS-Consist-Maker-Utility-Setup-$version.exe"
Copy-Item $setup (Join-Path $PSScriptRoot 'dist\ORTS-Consist-Maker-Utility-Setup.exe') -Force
Get-Item $setup, (Join-Path $PSScriptRoot 'dist\ORTS-Consist-Maker-Utility-Setup.exe') | Select-Object FullName, Length
