param(
    [switch]$RunTests,
    [switch]$RegenerateIcon
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$dist = Join-Path $root "dist"
if (-not (Test-Path $dist)) {
    New-Item -ItemType Directory -Force -Path $dist | Out-Null
}

$mouseRes = Join-Path $root "assets\mouse.png"
$logoRes = Join-Path $root "assets\logo.png"
$iconRes = Join-Path $root "assets\jd.ico"
$iconGen = Join-Path $root "tools\GenerateJdIcon.ps1"

if ($RegenerateIcon -or -not (Test-Path $iconRes)) {
    & powershell -ExecutionPolicy Bypass -File $iconGen -OutputIco $iconRes
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

if ($RunTests) {
    $testSources = @(Get-ChildItem -Path (Join-Path $root "src\Protocol"), (Join-Path $root "src\Hid"), (Join-Path $root "src\Storage"), (Join-Path $root "src\UI") -Filter "*.cs" -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName })
    $testSources += (Join-Path $root "installer\InstallEngine.cs")
    $testSources += (Join-Path $root "tests\ProtocolTests.cs")
    $outExe = Join-Path $dist "ProtocolTests.exe"
    & $csc /nologo /warnaserror /out:$outExe `
        /win32icon:"$iconRes" `
        /r:System.Web.Extensions.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
        /resource:"$mouseRes,JDM11Control.mouse.png" `
        /resource:"$logoRes,JDM11Control.logo.png" `
        /resource:"$iconRes,JDM11Control.jd.ico" `
        $testSources
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    & $outExe
    exit $LASTEXITCODE
}

$appSources = @(Get-ChildItem -Path (Join-Path $root "src") -Filter "*.cs" -Recurse | ForEach-Object { $_.FullName })
$outApp = Join-Path $dist "JDM11Control.exe"

& $csc /nologo /optimize+ /warnaserror /target:winexe /out:$outApp `
    /win32icon:"$iconRes" `
    /r:System.Windows.Forms.dll `
    /r:System.Drawing.dll `
    /r:System.Web.Extensions.dll `
    /resource:"$mouseRes,JDM11Control.mouse.png" `
    /resource:"$logoRes,JDM11Control.logo.png" `
    /resource:"$iconRes,JDM11Control.jd.ico" `
    $appSources

if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host "Built application executable: $outApp"

$setupSources = @(Get-ChildItem -Path (Join-Path $root "installer") -Filter "*.cs" -Recurse | ForEach-Object { $_.FullName })
$setupManifest = Join-Path $root "installer\app.manifest"
$outSetup = Join-Path $dist "JDM11ControlSetup.exe"

& $csc /nologo /optimize+ /warnaserror /target:winexe /out:$outSetup `
    /win32icon:"$iconRes" `
    /win32manifest:"$setupManifest" `
    /r:System.Windows.Forms.dll `
    /r:System.Drawing.dll `
    /resource:"$outApp,JDM11Control.Payload.exe" `
    /resource:"$iconRes,JDM11Control.jd.ico" `
    $setupSources

if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host "Built setup installer: $outSetup"
Get-Item $outApp, $outSetup | Select-Object Name, Length, LastWriteTime
