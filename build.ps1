$ErrorActionPreference = "Stop"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "未找到 Windows 内置 C# 编译器: $csc"
}

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$outExe = Join-Path $root "ScreenBrightness.exe"
$sources = @(
    (Join-Path $root "src\MonitorController.cs"),
    (Join-Path $root "src\AppSettings.cs"),
    (Join-Path $root "src\FlyoutForm.cs"),
    (Join-Path $root "src\TrayAppContext.cs"),
    (Join-Path $root "src\Program.cs")
)

Write-Host "正在编译 ScreenBrightness.exe ..."
& $csc /nologo /target:winexe /optimize+ /platform:x64 /utf8output `
    /out:$outExe `
    /reference:System.dll `
    /reference:System.Core.dll `
    /reference:System.Drawing.dll `
    /reference:System.Windows.Forms.dll `
    /reference:System.Management.dll `
    $sources

if ($LASTEXITCODE -ne 0) {
    throw "编译失败 (ExitCode=$LASTEXITCODE)"
}

$fi = Get-Item $outExe
Write-Host ("编译成功: {0} ({1:N1} KB)" -f $fi.FullName, ($fi.Length / 1KB))
