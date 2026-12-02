using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ScreenBrightnessAdminSetup
{
    internal static class InstallToProgramFiles
    {
        private const string AppName = "ScreenBrightness";
        private const string DisplayName = "ScreenBrightness（非通用个人亮度工具）";
        private const string Version = "1.1.0";
        private const string Publisher = "guiguijiaqi-oss";
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "ScreenBrightnessTray";
        private const string UninstallKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ScreenBrightness";

        [STAThread]
        private static int Main(string[] args)
        {
            string testDir = null;
            bool silent = false;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                if (a == "--silent" || a == "/s" || a == "-s") silent = true;
                if (a == "--test-dir" && i + 1 < args.Length) testDir = args[i + 1];
            }
            bool isTest = !string.IsNullOrEmpty(testDir);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string installDir = isTest
                ? testDir
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), AppName);
            string targetExe = Path.Combine(installDir, "ScreenBrightness.exe");
            string readmePath = Path.Combine(installDir, "README.md");
            string uninstallBat = Path.Combine(installDir, "uninstall.bat");

            if (!isTest && !silent)
            {
                string confirmMsg =
                    "【重要声明：非通用软件】\n" +
                    "本工具为个人定制屏幕亮度托盘小工具（针对 Windows 10 x64 + 支持 DDC/CI VCP 0x10 的显示器，如 Lenovo Y27q-30），并非适用于所有电脑和显示器的通用软件。\n\n" +
                    "即将以管理员权限安装到：\n" +
                    installDir + "\n\n" +
                    "安装内容：\n" +
                    "• 释放主程序 ScreenBrightness.exe 与卸载脚本\n" +
                    "• 创建桌面快捷方式（屏幕亮度调节.lnk）与开始菜单快捷方式\n" +
                    "• 开启开机自动启动并注册 Windows「应用和功能」卸载项\n" +
                    "• 自动清理旧版用户目录副本并启动托盘程序\n\n" +
                    "是否继续安装？";

                DialogResult dr = MessageBox.Show(
                    confirmMsg,
                    DisplayName + " v" + Version + "（Program Files 安装程序）",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information);

                if (dr != DialogResult.Yes) return 0;
            }

            try
            {
                if (!isTest)
                {
                    StopRunningInstances();
                }

                if (!Directory.Exists(installDir))
                {
                    Directory.CreateDirectory(installDir);
                }

                ExtractResource("ScreenBrightness.exe", targetExe);
                ExtractResource("README.md", readmePath);
                WriteUninstallScript(uninstallBat, installDir);

                if (isTest)
                {
                    string testLnk = Path.Combine(installDir, "屏幕亮度调节.lnk");
                    CreateShortcut(testLnk, targetExe, installDir, DisplayName);
                    if (!File.Exists(targetExe) || !File.Exists(uninstallBat) || !File.Exists(testLnk))
                    {
                        return 2;
                    }
                    return 0;
                }

                // 1. Desktop shortcut
                string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                string desktopLnk = Path.Combine(desktopDir, "屏幕亮度调节.lnk");
                CreateShortcut(desktopLnk, targetExe, installDir, DisplayName);

                // 2. Start Menu shortcut
                string startMenuDir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                string startMenuLnk = Path.Combine(startMenuDir, AppName + ".lnk");
                CreateShortcut(startMenuLnk, targetExe, installDir, DisplayName);

                // 3. Enable Auto-Start (HKCU Run) pointing to C:\Program Files\ScreenBrightness\ScreenBrightness.exe
                using (RegistryKey runKey = Registry.CurrentUser.CreateSubKey(RunKeyPath))
                {
                    if (runKey != null)
                    {
                        runKey.SetValue(RunValueName, "\"" + targetExe + "\"");
                    }
                }

                // 4. Register Uninstall entry
                using (RegistryKey unKey = Registry.CurrentUser.CreateSubKey(UninstallKeyPath))
                {
                    if (unKey != null)
                    {
                        unKey.SetValue("DisplayName", DisplayName);
                        unKey.SetValue("DisplayVersion", Version);
                        unKey.SetValue("Publisher", Publisher);
                        unKey.SetValue("InstallLocation", installDir);
                        unKey.SetValue("DisplayIcon", targetExe);
                        unKey.SetValue("UninstallString", "cmd.exe /c \"" + uninstallBat + "\"");
                        unKey.SetValue("NoModify", 1, RegistryValueKind.DWord);
                        unKey.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                        unKey.SetValue("EstimatedSize", 64, RegistryValueKind.DWord);
                    }
                }

                // 5. Remove old LocalAppData\Programs copy if present
                string oldDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Programs",
                    AppName);
                try
                {
                    if (Directory.Exists(oldDir))
                    {
                        Directory.Delete(oldDir, true);
                    }
                }
                catch { }

                // 6. Launch ScreenBrightness.exe
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo(targetExe);
                    psi.WorkingDirectory = installDir;
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                }
                catch { }

                if (!silent)
                {
                    MessageBox.Show(
                        "全部配置已完成！\n\n" +
                        "• 软件位置：" + targetExe + "\n" +
                        "• 桌面快捷方式：" + desktopLnk + "\n" +
                        "• 开机自动启动：已开启\n" +
                        "• 状态：已在右下角系统托盘启动",
                        "ScreenBrightness v" + Version + " 安装完成",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }

                return 0;
            }
            catch (Exception ex)
            {
                if (!isTest)
                {
                    MessageBox.Show(
                        "安装失败：\n" + ex.Message + "\n\n" + ex.StackTrace,
                        "ScreenBrightness 安装错误",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
                return 1;
            }
        }

        private static void StopRunningInstances()
        {
            Process[] procs = Process.GetProcessesByName("ScreenBrightness");
            for (int i = 0; i < procs.Length; i++)
            {
                try
                {
                    procs[i].Kill();
                    procs[i].WaitForExit(3000);
                }
                catch { }
            }
            Thread.Sleep(300);
        }

        private static void ExtractResource(string resourceName, string outputPath)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream stream = asm.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                {
                    throw new InvalidOperationException("缺少内嵌资源: " + resourceName);
                }
                using (FileStream fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write))
                {
                    stream.CopyTo(fs);
                }
            }
        }

        private static void WriteUninstallScript(string batPath, string installDir)
        {
            // Pure ASCII + CRLF batch script to avoid any cmd.exe encoding/LF issues
            StringBuilder sb = new StringBuilder();
            sb.Append("@echo off\r\n");
            sb.Append("net session >nul 2>&1\r\n");
            sb.Append("if %errorlevel% neq 0 (\r\n");
            sb.Append("  powershell -NoProfile -Command \"Start-Process -FilePath '%~f0' -Verb RunAs\"\r\n");
            sb.Append("  exit /b 0\r\n");
            sb.Append(")\r\n");
            sb.Append("taskkill /F /IM ScreenBrightness.exe >nul 2>&1\r\n");
            sb.Append("timeout /t 1 /nobreak >nul\r\n");
            sb.Append("reg delete \"HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Run\" /v \"ScreenBrightnessTray\" /f >nul 2>&1\r\n");
            sb.Append("reg delete \"HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\ScreenBrightness\" /f >nul 2>&1\r\n");
            sb.Append("del /f /q \"%APPDATA%\\Microsoft\\Windows\\Start Menu\\Programs\\ScreenBrightness.lnk\" >nul 2>&1\r\n");
            sb.Append("powershell -NoProfile -Command \"Remove-Item -LiteralPath (Join-Path ([Environment]::GetFolderPath('Desktop')) '屏幕亮度调节.lnk') -Force -ErrorAction SilentlyContinue\"\r\n");
            sb.Append("start \"\" /b cmd /c \"ping 127.0.0.1 -n 2 >nul & rmdir /s /q \\\"" + installDir + "\\\"\"\r\n");
            sb.Append("exit /b 0\r\n");

            File.WriteAllText(batPath, sb.ToString(), new UTF8Encoding(false));
        }

        private static void CreateShortcut(string lnkPath, string targetExe, string workDir, string description)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) throw new InvalidOperationException("无法创建 WScript.Shell COM 对象");

            object shell = Activator.CreateInstance(shellType);
            object shortcut = shellType.InvokeMember(
                "CreateShortcut",
                BindingFlags.InvokeMethod,
                null,
                shell,
                new object[] { lnkPath });

            Type scType = shortcut.GetType();
            scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetExe });
            scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workDir });
            scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description });
            scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { targetExe + ",0" });
            scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);

            Marshal.ReleaseComObject(shortcut);
            Marshal.ReleaseComObject(shell);
        }
    }
}
