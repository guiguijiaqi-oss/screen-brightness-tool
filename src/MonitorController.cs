using System;
using System.Collections.Generic;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;

namespace ScreenBrightness
{
    public enum ControlBackend
    {
        DdcVcp,
        DdcHighLevel,
        Wmi
    }

    public class MonitorItem : IDisposable
    {
        public string Id;
        public string Name;
        public string DeviceName;
        public bool IsPrimary;
        public ControlBackend Backend;
        public IntPtr PhysicalHandle;
        public bool HasPhysicalHandle;
        public int MinValue;
        public int MaxValue;
        public int CurrentPercent;
        public bool IsAvailable;

        // Coalescing async write state & DDC/CI bus pacing
        private readonly object _writeLock = new object();
        private readonly object _ddcLock = new object();
        private DateTime _lastDdcUtc = DateTime.MinValue;
        private int _pendingPercent = -1;
        private bool _workerRunning = false;
        private bool _disposed = false;

        internal void MarkDdcUsed()
        {
            lock (_ddcLock)
            {
                _lastDdcUtc = DateTime.UtcNow;
            }
        }

        private void WaitDdcCooldown(int minIntervalMs)
        {
            double elapsed = (DateTime.UtcNow - _lastDdcUtc).TotalMilliseconds;
            if (elapsed < minIntervalMs)
            {
                int waitMs = (int)Math.Ceiling(minIntervalMs - elapsed);
                if (waitMs > 0) Thread.Sleep(waitMs);
            }
        }

        public void SetBrightnessAsync(int percent)
        {
            if (percent < 0) percent = 0;
            if (percent > 100) percent = 100;
            CurrentPercent = percent;

            lock (_writeLock)
            {
                if (_disposed) return;
                _pendingPercent = percent;
                if (!_workerRunning)
                {
                    _workerRunning = true;
                    ThreadPool.QueueUserWorkItem(ProcessWriteQueue);
                }
            }
        }

        private void ProcessWriteQueue(object state)
        {
            while (true)
            {
                int target;
                lock (_writeLock)
                {
                    if (_disposed || _pendingPercent < 0)
                    {
                        _workerRunning = false;
                        return;
                    }
                    target = _pendingPercent;
                    _pendingPercent = -1;
                }

                ApplyBrightnessSync(target);
                // Pace consecutive writes so DDC/CI I2C controller never drops commands
                Thread.Sleep(85);
            }
        }

        public bool ApplyBrightnessSync(int percent)
        {
            if (percent < 0) percent = 0;
            if (percent > 100) percent = 100;
            CurrentPercent = percent;

            lock (_writeLock)
            {
                if (_disposed) return false;
            }

            if (Backend == ControlBackend.Wmi)
            {
                return MonitorController.SetWmiBrightness(Id, (byte)percent);
            }

            if (!HasPhysicalHandle) return false;

            int range = MaxValue - MinValue;
            uint rawVal = (uint)(MinValue + (int)Math.Round(percent * range / 100.0));
            int[] retryDelays = new int[] { 100, 180, 260 };

            lock (_ddcLock)
            {
                for (int attempt = 0; attempt < retryDelays.Length; attempt++)
                {
                    WaitDdcCooldown(90);

                    bool ok = false;
                    if (Backend == ControlBackend.DdcVcp)
                    {
                        ok = NativeMonitor.SetVCPFeature(PhysicalHandle, 0x10, rawVal);
                        if (!ok)
                        {
                            Thread.Sleep(90);
                            ok = NativeMonitor.SetMonitorBrightness(PhysicalHandle, rawVal);
                        }
                    }
                    else if (Backend == ControlBackend.DdcHighLevel)
                    {
                        ok = NativeMonitor.SetMonitorBrightness(PhysicalHandle, rawVal);
                        if (!ok)
                        {
                            Thread.Sleep(90);
                            ok = NativeMonitor.SetVCPFeature(PhysicalHandle, 0x10, rawVal);
                        }
                    }

                    _lastDdcUtc = DateTime.UtcNow;
                    if (ok) return true;
                    Thread.Sleep(retryDelays[attempt]);
                }
            }
            return false;
        }

        public bool RefreshBrightness()
        {
            if (Backend == ControlBackend.Wmi)
            {
                int val;
                if (MonitorController.GetWmiBrightness(Id, out val))
                {
                    CurrentPercent = val;
                    return true;
                }
                return false;
            }

            if (!HasPhysicalHandle) return false;

            lock (_ddcLock)
            {
                WaitDdcCooldown(90);
                if (Backend == ControlBackend.DdcVcp)
                {
                    uint vct, cur, max;
                    bool ok = NativeMonitor.GetVCPFeatureAndVCPFeatureReply(PhysicalHandle, 0x10, out vct, out cur, out max);
                    _lastDdcUtc = DateTime.UtcNow;
                    if (ok)
                    {
                        MinValue = 0;
                        MaxValue = max > 0 ? (int)max : 100;
                        CurrentPercent = MaxValue > 0 ? (int)Math.Round(cur * 100.0 / MaxValue) : (int)cur;
                        return true;
                    }
                }
                else if (Backend == ControlBackend.DdcHighLevel)
                {
                    uint min, cur, max;
                    bool ok = NativeMonitor.GetMonitorBrightness(PhysicalHandle, out min, out cur, out max);
                    _lastDdcUtc = DateTime.UtcNow;
                    if (ok)
                    {
                        MinValue = (int)min;
                        MaxValue = (int)max;
                        int range = MaxValue - MinValue;
                        CurrentPercent = range > 0 ? (int)Math.Round((cur - min) * 100.0 / range) : (int)cur;
                        return true;
                    }
                }
            }
            return false;
        }

        public string BackendLabel
        {
            get
            {
                if (Backend == ControlBackend.DdcVcp) return "DDC/CI 硬件";
                if (Backend == ControlBackend.DdcHighLevel) return "DDC/CI 硬件";
                return "WMI 内置屏";
            }
        }

        public void Dispose()
        {
            lock (_writeLock)
            {
                _disposed = true;
                _pendingPercent = -1;
            }
            if (HasPhysicalHandle)
            {
                try
                {
                    NativeMonitor.DestroyPhysicalMonitor(PhysicalHandle);
                }
                catch { }
                HasPhysicalHandle = false;
                PhysicalHandle = IntPtr.Zero;
            }
        }
    }

    internal static class NativeMonitor
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        public struct MONITORINFOEX
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szDevice;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct PHYSICAL_MONITOR
        {
            public IntPtr hPhysicalMonitor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szPhysicalMonitorDescription;
        }

        public delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

        [DllImport("user32.dll")]
        public static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX lpmi);

        [DllImport("dxva2.dll", SetLastError = true)]
        public static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint pdwNumberOfPhysicalMonitors);

        [DllImport("dxva2.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint dwPhysicalMonitorArraySize, [Out] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

        [DllImport("dxva2.dll", SetLastError = true)]
        public static extern bool DestroyPhysicalMonitor(IntPtr hMonitor);

        [DllImport("dxva2.dll", SetLastError = true)]
        public static extern bool GetMonitorBrightness(IntPtr hMonitor, out uint pdwMinimumBrightness, out uint pdwCurrentBrightness, out uint pdwMaximumBrightness);

        [DllImport("dxva2.dll", SetLastError = true)]
        public static extern bool SetMonitorBrightness(IntPtr hMonitor, uint dwNewBrightness);

        [DllImport("dxva2.dll", SetLastError = true)]
        public static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr hMonitor, byte bVCPCode, out uint pvct, out uint pdwCurrentValue, out uint pdwMaximumValue);

        [DllImport("dxva2.dll", SetLastError = true)]
        public static extern bool SetVCPFeature(IntPtr hMonitor, byte bVCPCode, uint dwNewValue);
    }

    public class MonitorController : IDisposable
    {
        private readonly List<MonitorItem> _monitors = new List<MonitorItem>();

        public IList<MonitorItem> Monitors
        {
            get { return _monitors; }
        }

        public void RefreshMonitors()
        {
            ClearMonitors();

            // 1. Discover external / desktop monitors via DDC/CI (VCP 0x10 preferred, then high-level API)
            int idx = 0;
            NativeMonitor.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr hMon, IntPtr hdc, ref NativeMonitor.RECT rect, IntPtr data)
            {
                NativeMonitor.MONITORINFOEX mi = new NativeMonitor.MONITORINFOEX();
                mi.cbSize = Marshal.SizeOf(typeof(NativeMonitor.MONITORINFOEX));
                NativeMonitor.GetMonitorInfo(hMon, ref mi);
                bool isPrimary = (mi.dwFlags & 1) != 0;

                uint count;
                if (NativeMonitor.GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out count) && count > 0)
                {
                    NativeMonitor.PHYSICAL_MONITOR[] arr = new NativeMonitor.PHYSICAL_MONITOR[count];
                    if (NativeMonitor.GetPhysicalMonitorsFromHMONITOR(hMon, count, arr))
                    {
                        for (int i = 0; i < count; i++)
                        {
                            idx++;
                            IntPtr ph = arr[i].hPhysicalMonitor;
                            string desc = string.IsNullOrWhiteSpace(arr[i].szPhysicalMonitorDescription)
                                ? string.Format("显示器 {0}", idx)
                                : arr[i].szPhysicalMonitorDescription.Trim();

                            uint vct, cur, max;
                            if (NativeMonitor.GetVCPFeatureAndVCPFeatureReply(ph, 0x10, out vct, out cur, out max))
                            {
                                int maxV = max > 0 ? (int)max : 100;
                                int pct = maxV > 0 ? (int)Math.Round(cur * 100.0 / maxV) : (int)cur;
                                MonitorItem item = new MonitorItem
                                {
                                    Id = string.Format("DDC_{0}_{1}", mi.szDevice, i),
                                    Name = desc,
                                    DeviceName = mi.szDevice,
                                    IsPrimary = isPrimary,
                                    Backend = ControlBackend.DdcVcp,
                                    PhysicalHandle = ph,
                                    HasPhysicalHandle = true,
                                    MinValue = 0,
                                    MaxValue = maxV,
                                    CurrentPercent = Clamp(pct, 0, 100),
                                    IsAvailable = true
                                };
                                item.MarkDdcUsed();
                                _monitors.Add(item);
                                continue;
                            }

                            uint minB, curB, maxB;
                            if (NativeMonitor.GetMonitorBrightness(ph, out minB, out curB, out maxB))
                            {
                                int range = (int)(maxB - minB);
                                int pct = range > 0 ? (int)Math.Round((curB - minB) * 100.0 / range) : (int)curB;
                                MonitorItem item = new MonitorItem
                                {
                                    Id = string.Format("DDCH_{0}_{1}", mi.szDevice, i),
                                    Name = desc,
                                    DeviceName = mi.szDevice,
                                    IsPrimary = isPrimary,
                                    Backend = ControlBackend.DdcHighLevel,
                                    PhysicalHandle = ph,
                                    HasPhysicalHandle = true,
                                    MinValue = (int)minB,
                                    MaxValue = (int)maxB,
                                    CurrentPercent = Clamp(pct, 0, 100),
                                    IsAvailable = true
                                };
                                item.MarkDdcUsed();
                                _monitors.Add(item);
                                continue;
                            }

                            // Not controllable via DDC/CI; release handle
                            NativeMonitor.DestroyPhysicalMonitor(ph);
                        }
                    }
                }
                return true;
            }, IntPtr.Zero);

            // 2. Discover laptop built-in displays via WMI (if available)
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("root\\WMI", "SELECT InstanceName, CurrentBrightness FROM WmiMonitorBrightness"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        string inst = Convert.ToString(obj["InstanceName"]);
                        int cur = Convert.ToInt32(obj["CurrentBrightness"]);
                        _monitors.Add(new MonitorItem
                        {
                            Id = inst,
                            Name = "内置显示器",
                            DeviceName = inst,
                            IsPrimary = _monitors.Count == 0,
                            Backend = ControlBackend.Wmi,
                            PhysicalHandle = IntPtr.Zero,
                            MinValue = 0,
                            MaxValue = 100,
                            CurrentPercent = Clamp(cur, 0, 100),
                            IsAvailable = true
                        });
                    }
                }
            }
            catch
            {
                // Desktop systems typically do not implement WmiMonitorBrightness
            }
        }

        public void SetAllBrightnessAsync(int percent)
        {
            for (int i = 0; i < _monitors.Count; i++)
            {
                _monitors[i].SetBrightnessAsync(percent);
            }
        }

        public void AdjustAllBrightnessAsync(int delta)
        {
            for (int i = 0; i < _monitors.Count; i++)
            {
                int next = Clamp(_monitors[i].CurrentPercent + delta, 0, 100);
                _monitors[i].SetBrightnessAsync(next);
            }
        }

        public static bool GetWmiBrightness(string instanceName, out int brightness)
        {
            brightness = 50;
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("root\\WMI", "SELECT InstanceName, CurrentBrightness FROM WmiMonitorBrightness"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        if (string.Equals(Convert.ToString(obj["InstanceName"]), instanceName, StringComparison.OrdinalIgnoreCase))
                        {
                            brightness = Convert.ToInt32(obj["CurrentBrightness"]);
                            return true;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        public static bool SetWmiBrightness(string instanceName, byte brightness)
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        if (string.Equals(Convert.ToString(obj["InstanceName"]), instanceName, StringComparison.OrdinalIgnoreCase))
                        {
                            obj.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, brightness });
                            return true;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        private static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private void ClearMonitors()
        {
            for (int i = 0; i < _monitors.Count; i++)
            {
                _monitors[i].Dispose();
            }
            _monitors.Clear();
        }

        public void Dispose()
        {
            ClearMonitors();
        }
    }
}
