# Builds dist-lite\MyCalendar-Setup-<version>.exe. Needs only Windows and NSIS (https://nsis.sourceforge.io).
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$version = (Get-Content VERSION -Raw).Trim()
$sdkVersion = '1.0.4370.26'
$sdkHash = '1C0DACAC84B70109B3FD42F90C53A0BA942ABC3A87590D7A4E0CCD86E4A06CF4'
$out = 'dist-lite'
$app = "$out\app"
$sdk = "$out\webview2-$sdkVersion"

if (Test-Path $app) { Remove-Item $app -Recurse -Force }
New-Item -ItemType Directory -Force $app | Out-Null

# 1. WebView2 SDK (three small DLLs) from NuGet
if (-not (Test-Path "$sdk\lib")) {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $zip = "$out\webview2.zip"
    Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$sdkVersion/microsoft.web.webview2.$sdkVersion.nupkg" -OutFile $zip -UseBasicParsing
    if ((Get-FileHash $zip).Hash -ne $sdkHash) { throw 'WebView2 SDK download does not match the expected checksum.' }
    Expand-Archive $zip $sdk -Force
    Remove-Item $zip
}
Copy-Item "$sdk\lib\net462\Microsoft.Web.WebView2.Core.dll", "$sdk\lib\net462\Microsoft.Web.WebView2.WinForms.dll", "$sdk\runtimes\win-x64\native\WebView2Loader.dll", "$sdk\LICENSE.txt", index.html $app
Rename-Item "$app\LICENSE.txt" 'LICENSE.WebView2.txt'

# 2. Compile with the C# compiler that comes with Windows
"static class BuildInfo { public const string Version = `"$version.0`"; }" | Set-Content "$out\BuildInfo.cs" -Encoding UTF8
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ `
    /out:"$app\MyCalendar.exe" /win32icon:build\icon.ico `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    /r:"$app\Microsoft.Web.WebView2.Core.dll" /r:"$app\Microsoft.Web.WebView2.WinForms.dll" `
    src\App.cs "$out\BuildInfo.cs"
if ($LASTEXITCODE) { throw 'Compile failed.' }

# 3. Installer
$nsis = @(
    (Get-Command makensis -ErrorAction SilentlyContinue).Source
    "${env:ProgramFiles(x86)}\NSIS\makensis.exe"
    (Get-ChildItem "$env:LOCALAPPDATA\electron-builder\Cache\nsis-*\*\makensis.exe" -ErrorAction SilentlyContinue | Select-Object -First 1).FullName
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $nsis) { throw 'NSIS not found. Install it from https://nsis.sourceforge.io' }
& $nsis /V2 "/DVERSION=$version" "/DROOT=$PSScriptRoot" installer.nsi
if ($LASTEXITCODE) { throw 'Installer build failed.' }

Get-Item "$out\MyCalendar-Setup-$version.exe" | ForEach-Object { '{0}  {1:N0} KB' -f $_.Name, ($_.Length / 1KB) }
