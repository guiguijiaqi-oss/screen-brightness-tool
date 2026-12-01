using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace ScreenBrightness
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int dwProcessId);

        private const int ATTACH_PARENT_PROCESS = -1;

        [STAThread]
        private static int Main(string[] args)
        {
            // Optional headless CLI commands (--probe / --set <0-100> / --delta <+N/-N>)
            if (args != null && args.Length > 0)
            {
                return RunCli(args);
            }

            try { SetProcessDPIAware(); } catch { }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, "Local\\ScreenBrightnessTrayTool_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayAppContext());
            }
            return 0;
        }

        private static int RunCli(string[] args)
        {
            AttachConsole(ATTACH_PARENT_PROCESS);
            string cmd = args[0].ToLowerInvariant();
            string outFile = null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--out") outFile = args[i + 1];
            }

            using (MonitorController ctrl = new MonitorController())
            {
                ctrl.RefreshMonitors();
                System.Text.StringBuilder sb = new System.Text.StringBuilder();

                if (cmd == "--probe" || cmd == "--get")
                {
                    sb.AppendLine("Monitors=" + ctrl.Monitors.Count);
                    for (int i = 0; i < ctrl.Monitors.Count; i++)
                    {
                        MonitorItem m = ctrl.Monitors[i];
                        sb.AppendLine(string.Format("[{0}] Name={1} Backend={2} Brightness={3}% (Range {4}-{5})",
                            i, m.Name, m.Backend, m.CurrentPercent, m.MinValue, m.MaxValue));
                    }
                    WriteCliOutput(sb.ToString(), outFile);
                    return ctrl.Monitors.Count > 0 ? 0 : 2;
                }
                else if (cmd == "--set" && args.Length >= 2)
                {
                    int target;
                    if (!int.TryParse(args[1], out target) || target < 0 || target > 100)
                    {
                        WriteCliOutput("Invalid brightness value (0-100).", outFile);
                        return 1;
                    }
                    bool allOk = ctrl.Monitors.Count > 0;
                    for (int i = 0; i < ctrl.Monitors.Count; i++)
                    {
                        bool ok = ctrl.Monitors[i].ApplyBrightnessSync(target);
                        if (!ok) allOk = false;
                        sb.AppendLine(string.Format("[{0}] {1} -> {2}% ok={3}", i, ctrl.Monitors[i].Name, target, ok));
                    }
                    WriteCliOutput(sb.ToString(), outFile);
                    return allOk ? 0 : 2;
                }
                else if (cmd == "--delta" && args.Length >= 2)
                {
                    int delta;
                    if (!int.TryParse(args[1], out delta))
                    {
                        WriteCliOutput("Invalid delta integer.", outFile);
                        return 1;
                    }
                    bool allOk = ctrl.Monitors.Count > 0;
                    for (int i = 0; i < ctrl.Monitors.Count; i++)
                    {
                        int target = ctrl.Monitors[i].CurrentPercent + delta;
                        if (target < 0) target = 0;
                        if (target > 100) target = 100;
                        bool ok = ctrl.Monitors[i].ApplyBrightnessSync(target);
                        if (!ok) allOk = false;
                        sb.AppendLine(string.Format("[{0}] {1} -> {2}% ok={3}", i, ctrl.Monitors[i].Name, target, ok));
                    }
                    WriteCliOutput(sb.ToString(), outFile);
                    return allOk ? 0 : 2;
                }
            }
            return 0;
        }

        private static void WriteCliOutput(string text, string outFile)
        {
            if (!string.IsNullOrEmpty(outFile))
            {
                File.WriteAllText(outFile, text);
            }
            try { Console.Write(text); } catch { }
        }
    }
}
