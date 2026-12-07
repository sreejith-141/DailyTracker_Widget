$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$fx = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$wpf = "$fx\WPF"
$csc = "$fx\csc.exe"

if (-not (Test-Path $csc)) {
    throw "C# compiler not found at $csc"
}

$outExe = Join-Path $root "DailyPulseWidget.exe"

$sources = @(
    (Join-Path $root "src\Models.cs"),
    (Join-Path $root "src\StreakEngine.cs"),
    (Join-Path $root "src\StorageService.cs"),
    (Join-Path $root "src\WidgetWindow.cs"),
    (Join-Path $root "src\Program.cs")
)

$refs = @(
    "/r:$wpf\PresentationFramework.dll",
    "/r:$wpf\PresentationCore.dll",
    "/r:$wpf\WindowsBase.dll",
    "/r:$fx\System.Xaml.dll",
    "/r:$fx\System.Runtime.Serialization.dll",
    "/r:$fx\System.Windows.Forms.dll",
    "/r:$fx\System.Drawing.dll"
)

& $csc /nologo /target:winexe /optimize+ "/out:$outExe" @refs @sources
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

Write-Host "Built $outExe successfully."
