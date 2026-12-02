param(
    [switch]$RunTests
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

if ($RunTests) {
    $testSources = @(Get-ChildItem -Path (Join-Path $root "src\Protocol"), (Join-Path $root "src\Hid"), (Join-Path $root "src\Storage"), (Join-Path $root "src\UI") -Filter "*.cs" -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName })
    $testSources += (Join-Path $root "tests\ProtocolTests.cs")
    $outExe = Join-Path $dist "ProtocolTests.exe"
    $mouseRes = Join-Path $root "assets\mouse.png"
    & $csc /nologo /warnaserror /out:$outExe /r:System.Web.Extensions.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /resource:"$mouseRes,JDM11Control.mouse.png" $testSources
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    & $outExe
    exit $LASTEXITCODE
}

$appSources = @(Get-ChildItem -Path (Join-Path $root "src") -Filter "*.cs" -Recurse | ForEach-Object { $_.FullName })
$outApp = Join-Path $dist "JDM11Control.exe"
$mouseRes = Join-Path $root "assets\mouse.png"

& $csc /nologo /optimize+ /warnaserror /target:winexe /out:$outApp `
    /r:System.Windows.Forms.dll `
    /r:System.Drawing.dll `
    /r:System.Web.Extensions.dll `
    /resource:"$mouseRes,JDM11Control.mouse.png" `
    $appSources

if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host "Built single portable executable: $outApp"
Get-Item $outApp | Select-Object Name, Length, LastWriteTime
