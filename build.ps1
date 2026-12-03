# Builds ORTS Consist Maker Utility with the C# compiler that ships with Windows (.NET Framework 4.8).
# Output: build\ORTS Consist Maker Utility.exe  (single file; logo, icon and theme are embedded)
param([string]$Out = (Join-Path $PSScriptRoot 'build'))
$ErrorActionPreference = 'Stop'
$fw  = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wpf = "$fw\WPF"
$src = Join-Path $PSScriptRoot 'src'
$assets = Join-Path $PSScriptRoot 'assets'
New-Item -ItemType Directory -Force $Out | Out-Null
$files = Get-ChildItem $src -Filter *.cs | ForEach-Object { $_.FullName }
$csargs = @(
  '/nologo', '/codepage:65001', '/target:winexe', '/platform:anycpu', '/optimize+', '/debug-', '/nowarn:1591',
  "/out:$(Join-Path $Out 'ORTS Consist Maker Utility.exe')",
  "/win32icon:$(Join-Path $assets 'app.ico')",
  "/r:$wpf\PresentationCore.dll", "/r:$wpf\PresentationFramework.dll", "/r:$wpf\WindowsBase.dll",
  '/r:System.Xaml.dll', '/r:System.Xml.dll', '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll', '/r:System.Windows.Forms.dll', '/r:Microsoft.VisualBasic.dll', '/r:System.Core.dll',
  "/resource:$(Join-Path $src 'Theme.xaml'),ConsistMaker.Theme.xaml",
  "/resource:$(Join-Path $assets 'logo.png'),ConsistMaker.logo.png"
) + $files
& "$fw\csc.exe" @csargs
if ($LASTEXITCODE -eq 0) { New-Item -ItemType Directory -Force (Join-Path $Out 'Help') | Out-Null; Copy-Item (Join-Path $assets 'help\*') (Join-Path $Out 'Help') -Force }
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
Get-Item (Join-Path $Out 'ORTS Consist Maker Utility.exe') | Select-Object FullName, Length, LastWriteTime
