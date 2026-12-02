param(
    [string]$Version = "1.1.0"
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

# 2. Build Admin UAC Setup EXE (installs to C:\Program Files\ScreenBrightness + Desktop shortcut + Auto-Start)
$pfSetupExe = Join-Path $dist ("ScreenBrightness-Setup-ProgramFiles-v{0}-win-x64.exe" -f $Version)
$pfSetupSrc = Join-Path $root "installer\InstallToProgramFiles.cs"
$adminManifest = Join-Path $root "installer\admin.manifest"

Write-Host "正在编译 Program Files 版一键安装包 $pfSetupExe ..."
& $csc /nologo /target:winexe /optimize+ /platform:x64 /utf8output `
    /out:$pfSetupExe `
    /win32manifest:$adminManifest `
    /resource:"$mainExe,ScreenBrightness.exe" `
    /resource:"$readme,README.md" `
    /reference:System.dll `
    /reference:System.Windows.Forms.dll `
    $pfSetupSrc
if ($LASTEXITCODE -ne 0) { throw "Program Files 安装包编译失败" }

# 3. Build Per-User (No-UAC) Setup EXE (installs to %LOCALAPPDATA%\Programs\ScreenBrightness)
$userSetupExe = Join-Path $dist ("ScreenBrightness-Setup-User-v{0}-win-x64.exe" -f $Version)
$userSetupSrc = Join-Path $root "installer\SetupProgram.cs"
$userManifest = Join-Path $root "installer\setup.manifest"

Write-Host "正在编译用户目录免 UAC 安装包 $userSetupExe ..."
& $csc /nologo /target:winexe /optimize+ /platform:x64 /utf8output `
    /out:$userSetupExe `
    /win32manifest:$userManifest `
    /resource:"$mainExe,ScreenBrightness.exe" `
    /resource:"$readme,README.md" `
    /reference:System.dll `
    /reference:System.Windows.Forms.dll `
    $userSetupSrc
if ($LASTEXITCODE -ne 0) { throw "用户目录安装包编译失败" }

# 4. Build portable ZIP bundle (ensure CRLF on batch files)
$stageDir = Join-Path $dist "stage"
New-Item -ItemType Directory -Path $stageDir | Out-Null
Copy-Item $mainExe $stageDir
Copy-Item $readme $stageDir
foreach ($batName in @("install.bat", "uninstall.bat")) {
    $srcBat = Join-Path $root ("installer\" + $batName)
    $dstBat = Join-Path $stageDir $batName
    $txt = [System.IO.File]::ReadAllText($srcBat, [System.Text.Encoding]::UTF8) -replace "`r?`n", "`r`n"
    [System.IO.File]::WriteAllText($dstBat, $txt, (New-Object System.Text.UTF8Encoding($false)))
}

$zipPath = Join-Path $dist ("ScreenBrightness-v{0}-win-x64.zip" -f $Version)
Compress-Archive -Path "$stageDir\*" -DestinationPath $zipPath -Force
Remove-Item -Recurse -Force $stageDir

# 5. Write SHA256SUMS.txt
$hashes = @($pfSetupExe, $userSetupExe, $zipPath) | ForEach-Object {
    $h = (Get-FileHash -Algorithm SHA256 $_).Hash.ToLowerInvariant()
    "{0}  {1}" -f $h, (Split-Path -Leaf $_)
}
$sumPath = Join-Path $dist "SHA256SUMS.txt"
[System.IO.File]::WriteAllLines($sumPath, $hashes, (New-Object System.Text.UTF8Encoding($false)))

Write-Host "=== 打包完成 ==="
Get-ChildItem $dist | Select-Object Name, @{N="KB";E={[Math]::Round($_.Length/1KB,1)}} | Format-Table -AutoSize
Get-Content $sumPath
