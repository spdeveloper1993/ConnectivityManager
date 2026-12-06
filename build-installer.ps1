# Builds ConnectivityManager-Setup.exe  (run on Windows with the .NET 8 SDK installed)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$pub = Join-Path $PSScriptRoot 'installer\publish'
$wv  = Join-Path $PSScriptRoot 'installer\MicrosoftEdgeWebview2Setup.exe'

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw ".NET 8 SDK not found. Install it from https://dotnet.microsoft.com/download/dotnet/8.0 and run this again."
}

Write-Host "[1/4] Publishing the app (self-contained, so target PCs need no .NET)..." -ForegroundColor Cyan
if (Test-Path $pub) { Remove-Item $pub -Recurse -Force }
# Single-file: the app's own code lives inside the .exe, so Smart App Control has no unsigned
# ConnectivityManager.dll to block. Only Microsoft-signed native DLLs stay beside it.
dotnet publish ConnectivityManager.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=none -p:GenerateDocumentationFile=false -o $pub
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }
Get-ChildItem $pub -Filter *.xml | Remove-Item -Force

Write-Host "[2/4] Getting the WebView2 runtime installer (bundled so URL tabs work on any PC)..." -ForegroundColor Cyan
if (-not (Test-Path $wv)) {
    try { Invoke-WebRequest 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' -OutFile $wv -UseBasicParsing }
    catch { Write-Warning "Could not download it ($($_.Exception.Message)). The installer will be built without it." }
}

Write-Host "[3/4] Looking for Inno Setup..." -ForegroundColor Cyan
function Find-Iscc {
    $c = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
           "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe")
    $c | Where-Object { Test-Path $_ } | Select-Object -First 1
}
$iscc = Find-Iscc
if (-not $iscc -and (Get-Command winget -ErrorAction SilentlyContinue)) {
    Write-Host "Installing Inno Setup with winget..."
    winget install --id JRSoftware.InnoSetup -e --silent --accept-package-agreements --accept-source-agreements
    $iscc = Find-Iscc
}

if ($iscc) {
    Write-Host "[4/4] Building the installer..." -ForegroundColor Cyan
    & $iscc (Join-Path $PSScriptRoot 'installer\ConnectivityManager.iss')
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed" }
    $out = Join-Path $PSScriptRoot 'installer\Output\ConnectivityManager-Setup.exe'
    Write-Host "`nDone: $out" -ForegroundColor Green
    Start-Process explorer.exe (Split-Path $out)
} else {
    Write-Warning "Inno Setup not found - making a portable zip instead."
    Write-Warning "For a real installer, install Inno Setup 6 (https://jrsoftware.org/isdl.php) and run this script again."
    $zip = Join-Path $PSScriptRoot 'installer\ConnectivityManager-portable.zip'
    if (Test-Path $zip) { Remove-Item $zip -Force }
    Compress-Archive -Path "$pub\*" -DestinationPath $zip
    Write-Host "`nDone: $zip (unzip anywhere and run ConnectivityManager.exe)" -ForegroundColor Green
}
