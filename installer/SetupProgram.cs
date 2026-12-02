using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ScreenBrightnessSetup
{
    internal static class SetupProgram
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
            bool silent = false;
            bool noLaunch = false;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                if (a == "--silent" || a == "/s" || a == "-s") silent = true;
                if (a == "--nolaunch") noLaunch = true;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string installDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs",
                AppName);
            string targetExe = Path.Combine(installDir, "ScreenBrightness.exe");

            if (!silent)
            {
                string msg =
                    "【重要声明：非通用软件】\n" +
                    "本工具为个人定制屏幕亮度托盘小工具（针对 Windows 10 x64 + 支持 DDC/CI VCP 0x10 的显示器，如 Lenovo Y27q-30），并非适用于所有电脑和显示器的通用软件。\n\n" +
                    "即将安装到 C 盘标准软件目录：\n" +
                    installDir + "\n\n" +
                    "安装内容：\n" +
                    "• 释放主程序 ScreenBrightness.exe 与卸载脚本\n" +
                    "• 创建「开始菜单」快捷方式\n" +
                    "• 注册 Windows「应用和功能」卸载项\n" +
                    "• 安装完成后自动启动托盘图标\n\n" +
                    "是否继续安装？";

                DialogResult dr = MessageBox.Show(
                    msg,
                    DisplayName + " v" + Version + " 安装程序",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information);

                if (dr != DialogResult.Yes) return 0;
            }

            try
            {
                StopRunningInstances();

                if (!Directory.Exists(installDir))
                {
                    Directory.CreateDirectory(installDir);
                }

                ExtractResource("ScreenBrightness.exe", targetExe);
                ExtractResource("README.md", Path.Combine(installDir, "README.md"));

                string uninstallBat = Path.Combine(installDir, "uninstall.bat");
                WriteUninstallScript(uninstallBat, installDir);

                CreateStartMenuShortcut(targetExe, installDir);
                RegisterUninstallEntry(installDir, targetExe, uninstallBat);
                UpdateAutoStartIfPresent(targetExe);

                if (!noLaunch)
                {
                    ProcessStartInfo psi = new ProcessStartInfo(targetExe);
                    psi.WorkingDirectory = installDir;
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                }

                if (!silent)
                {
                    MessageBox.Show(
                        "安装完成！\n\n安装路径：\n" + installDir + "\n\n程序已在右下角系统托盘启动。",
                        DisplayName + " 安装成功",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                return 0;
            }
            catch (Exception ex)
            {
                if (!silent)
                {
                    MessageBox.Show(
                        "安装过程中发生错误：\n" + ex.Message,
                        DisplayName + " 安装失败",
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
            Thread.Sleep(250);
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
            string script =
                "@echo off\r\n" +
                "chcp 65001 >nul\r\n" +
                "echo 正在卸载 ScreenBrightness...\r\n" +
                "taskkill /F /IM ScreenBrightness.exe >nul 2>&1\r\n" +
                "timeout /t 1 /nobreak >nul\r\n" +
                "reg delete \"HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Run\" /v \"ScreenBrightnessTray\" /f >nul 2>&1\r\n" +
                "reg delete \"HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\ScreenBrightness\" /f >nul 2>&1\r\n" +
                "del /f /q \"%APPDATA%\\Microsoft\\Windows\\Start Menu\\Programs\\ScreenBrightness.lnk\" >nul 2>&1\r\n" +
                "echo 已移除快捷方式与注册表项，正在清理程序目录...\r\n" +
                "start \"\" /b cmd /c \"ping 127.0.0.1 -n 2 >nul & rmdir /s /q \"" + installDir + "\"\"\r\n" +
                "exit /b 0\r\n";

            File.WriteAllText(batPath, script, new UTF8Encoding(false));
        }

        private static void CreateStartMenuShortcut(string targetExe, string workDir)
        {
            try
            {
                string programsDir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                string lnkPath = Path.Combine(programsDir, AppName + ".lnk");
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;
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
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { DisplayName });
                scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { targetExe + ",0" });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);

                Marshal.ReleaseComObject(shortcut);
                Marshal.ReleaseComObject(shell);
            }
            catch { }
        }

        private static void RegisterUninstallEntry(string installDir, string targetExe, string uninstallBat)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallKeyPath))
            {
                if (key == null) return;
                key.SetValue("DisplayName", DisplayName);
                key.SetValue("DisplayVersion", Version);
                key.SetValue("Publisher", Publisher);
                key.SetValue("InstallLocation", installDir);
                key.SetValue("DisplayIcon", targetExe);
                key.SetValue("UninstallString", "cmd.exe /c \"" + uninstallBat + "\"");
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                key.SetValue("EstimatedSize", 64, RegistryValueKind.DWord);
            }
        }

        private static void UpdateAutoStartIfPresent(string targetExe)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    object existing = key.GetValue(RunValueName);
                    if (existing != null && !string.IsNullOrEmpty(existing.ToString()))
                    {
                        key.SetValue(RunValueName, "\"" + targetExe + "\"");
                    }
                }
            }
            catch { }
        }
    }
}
