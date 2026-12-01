param(
    [string]$Version = "1.0.0"
)
$ErrorActionPreference = "Stop"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "未找到 Windows 内置 C# 编译器: $csc"
}

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$dist = Join-Path $root "dist"
if (Test-Path $dist) { Remove-Item -Recurse -Force $dist }
New-Item -ItemType Directory -Path $dist | Out-Null

# 1. Build main executable
& powershell -ExecutionPolicy Bypass -File (Join-Path $root "build.ps1")
if ($LASTEXITCODE -ne 0) { throw "主程序编译失败" }

$mainExe = Join-Path $root "ScreenBrightness.exe"
$readme = Join-Path $root "README.md"

# 2. Build self-contained Setup EXE embedding ScreenBrightness.exe & README.md
$setupExe = Join-Path $dist ("ScreenBrightness-Setup-v{0}-win-x64.exe" -f $Version)
$setupSrc = Join-Path $root "installer\SetupProgram.cs"
$setupManifest = Join-Path $root "installer\setup.manifest"

Write-Host "正在编译一键安装包 $setupExe ..."
& $csc /nologo /target:winexe /optimize+ /platform:x64 /utf8output `
    /out:$setupExe `
    /win32manifest:$setupManifest `
    /resource:"$mainExe,ScreenBrightness.exe" `
    /resource:"$readme,README.md" `
    /reference:System.dll `
    /reference:System.Windows.Forms.dll `
    $setupSrc

if ($LASTEXITCODE -ne 0) { throw "安装包编译失败" }

# 3. Build portable ZIP bundle
$stageDir = Join-Path $dist "stage"
New-Item -ItemType Directory -Path $stageDir | Out-Null
Copy-Item $mainExe $stageDir
Copy-Item $readme $stageDir
Copy-Item (Join-Path $root "installer\install.bat") $stageDir
Copy-Item (Join-Path $root "installer\uninstall.bat") $stageDir

$zipPath = Join-Path $dist ("ScreenBrightness-v{0}-win-x64.zip" -f $Version)
Compress-Archive -Path "$stageDir\*" -DestinationPath $zipPath -Force
Remove-Item -Recurse -Force $stageDir

# 4. Write SHA256SUMS.txt
$hashes = @($setupExe, $zipPath) | ForEach-Object {
    $h = (Get-FileHash -Algorithm SHA256 $_).Hash.ToLowerInvariant()
    "{0}  {1}" -f $h, (Split-Path -Leaf $_)
}
$sumPath = Join-Path $dist "SHA256SUMS.txt"
[System.IO.File]::WriteAllLines($sumPath, $hashes, (New-Object System.Text.UTF8Encoding($false)))

Write-Host "=== 打包完成 ==="
Get-ChildItem $dist | Select-Object Name, @{N="KB";E={[Math]::Round($_.Length/1KB,1)}} | Format-Table -AutoSize
Get-Content $sumPath
