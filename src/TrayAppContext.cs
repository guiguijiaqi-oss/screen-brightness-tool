using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ScreenBrightness
{
    public class TrayAppContext : ApplicationContext
    {
        private readonly MonitorController _controller;
        private readonly AppSettings _settings;
        private readonly FlyoutForm _flyout;
        private readonly NotifyIcon _trayIcon;
        private readonly ContextMenuStrip _menu;
        private Icon _currentIcon;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public TrayAppContext()
        {
            _settings = AppSettings.Load();
            _controller = new MonitorController();
            _controller.RefreshMonitors();

            _flyout = new FlyoutForm(_controller, _settings);
            _flyout.BrightnessUpdated += delegate { UpdateTrayVisuals(); };

            _menu = BuildContextMenu();

            _trayIcon = new NotifyIcon();
            _trayIcon.ContextMenuStrip = _menu;
            _trayIcon.Visible = true;
            _trayIcon.MouseUp += OnTrayMouseUp;

            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            UpdateTrayVisuals();
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category == UserPreferenceCategory.General || e.Category == UserPreferenceCategory.Color)
            {
                if (_flyout != null && _flyout.IsHandleCreated)
                {
                    _flyout.BeginInvoke((MethodInvoker)delegate { UpdateTrayVisuals(); });
                }
                else
                {
                    UpdateTrayVisuals();
                }
            }
        }

        private void OnTrayMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (_flyout.Visible)
                {
                    _flyout.HideFlyout();
                }
                else
                {
                    // Avoid immediate re-open when clicking tray icon caused Deactivate hide
                    if ((DateTime.UtcNow - _flyout.LastHiddenUtc).TotalMilliseconds < 220)
                    {
                        return;
                    }
                    _flyout.ShowFlyout();
                }
            }
        }

        private ContextMenuStrip BuildContextMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();

            ToolStripMenuItem openItem = new ToolStripMenuItem("打开亮度滑块面板");
            openItem.Font = new Font(openItem.Font, FontStyle.Bold);
            openItem.Click += delegate { _flyout.ShowFlyout(); };
            menu.Items.Add(openItem);

            menu.Items.Add(new ToolStripSeparator());

            // Quick Presets
            for (int i = 0; i < _settings.Presets.Count; i++)
            {
                int idx = i;
                PresetItem p = _settings.Presets[i];
                ToolStripMenuItem item = new ToolStripMenuItem(string.Format("{0} {1} ({2}%)", p.Icon, p.Name, p.Brightness));
                item.Click += delegate
                {
                    _flyout.ApplyBrightnessToAll(_settings.Presets[idx].Brightness);
                };
                menu.Items.Add(item);
            }

            menu.Items.Add(new ToolStripSeparator());

            // Wheel step submenu
            ToolStripMenuItem stepMenu = new ToolStripMenuItem("滚轮调节步进");
            int[] steps = new int[] { 2, 5, 10 };
            for (int i = 0; i < steps.Length; i++)
            {
                int stepVal = steps[i];
                ToolStripMenuItem sItem = new ToolStripMenuItem(stepVal + "%");
                sItem.Checked = (_settings.WheelStep == stepVal);
                sItem.Click += delegate
                {
                    _settings.WheelStep = stepVal;
                    _settings.Save();
                    foreach (ToolStripMenuItem sibling in stepMenu.DropDownItems)
                    {
                        sibling.Checked = (sibling.Text == stepVal + "%");
                    }
                };
                stepMenu.DropDownItems.Add(sItem);
            }
            menu.Items.Add(stepMenu);

            // Refresh monitors
            ToolStripMenuItem refreshItem = new ToolStripMenuItem("刷新显示器列表");
            refreshItem.Click += delegate
            {
                _controller.RefreshMonitors();
                _flyout.RebuildMonitorCards();
                UpdateTrayVisuals();
            };
            menu.Items.Add(refreshItem);

            // Auto-start toggle
            ToolStripMenuItem autoStartItem = new ToolStripMenuItem("开机自动启动");
            autoStartItem.Checked = AppSettings.IsAutoStartEnabled();
            autoStartItem.Click += delegate
            {
                bool next = !autoStartItem.Checked;
                AppSettings.SetAutoStart(next, Application.ExecutablePath);
                autoStartItem.Checked = AppSettings.IsAutoStartEnabled();
            };
            menu.Items.Add(autoStartItem);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem exitItem = new ToolStripMenuItem("退出");
            exitItem.Click += delegate { ExitThread(); };
            menu.Items.Add(exitItem);

            // Update preset labels dynamically before opening menu
            menu.Opening += delegate
            {
                for (int i = 0; i < _settings.Presets.Count; i++)
                {
                    int menuIdx = 2 + i;
                    if (menuIdx < menu.Items.Count)
                    {
                        PresetItem p = _settings.Presets[i];
                        menu.Items[menuIdx].Text = string.Format("{0} {1} ({2}%)", p.Icon, p.Name, p.Brightness);
                    }
                }
            };

            return menu;
        }

        private void UpdateTrayVisuals()
        {
            int pct = _controller.Monitors.Count > 0 ? _controller.Monitors[0].CurrentPercent : 50;
            string name = _controller.Monitors.Count > 0 ? _controller.Monitors[0].Name : "未检测到显示器";

            string tip = string.Format("屏幕亮度: {0}% ({1})", pct, name);
            if (tip.Length > 63) tip = tip.Substring(0, 63);
            _trayIcon.Text = tip;

            Icon nextIcon = CreateSunIcon(pct);
            Icon oldIcon = _currentIcon;
            _currentIcon = nextIcon;
            _trayIcon.Icon = nextIcon;
            if (oldIcon != null)
            {
                DestroyIcon(oldIcon.Handle);
                oldIcon.Dispose();
            }
        }

        private static bool IsTaskbarLightTheme()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("SystemUsesLightTheme");
                        if (val != null)
                        {
                            return Convert.ToInt32(val) != 0;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        private static bool HasFontFamily(string familyName)
        {
            try
            {
                FontFamily[] families = FontFamily.Families;
                for (int i = 0; i < families.Length; i++)
                {
                    if (string.Equals(families[i].Name, familyName, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static Icon CreateSunIcon(int percent)
        {
            // Match exact native Windows taskbar small icon pixel size (16px @100%, 20px @125%, 24px @150%, 32px @200%)
            int size = Math.Max(16, SystemInformation.SmallIconSize.Width);
            Color fg = IsTaskbarLightTheme() ? Color.FromArgb(255, 24, 24, 24) : Color.White;

            using (Bitmap bmp = new Bitmap(size, size))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);

                // Prefer official Windows 10/11 system icon font ("Segoe MDL2 Assets" U+E706 Brightness)
                // for 100% consistent stroke weight, pixel grid alignment, and style with Wi-Fi & Speaker icons
                string iconFont = HasFontFamily("Segoe Fluent Icons")
                    ? "Segoe Fluent Icons"
                    : (HasFontFamily("Segoe MDL2 Assets") ? "Segoe MDL2 Assets" : null);

                if (iconFont != null)
                {
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    using (Font f = new Font(iconFont, (float)size, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (SolidBrush br = new SolidBrush(fg))
                    using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
                    {
                        sf.Alignment = StringAlignment.Center;
                        sf.LineAlignment = StringAlignment.Center;
                        g.DrawString("\uE706", f, br, new RectangleF(0, 0, size, size), sf);
                    }
                }
                else
                {
                    // Fallback crisp monochrome vector sun
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    float cx = size / 2.0f;
                    float cy = size / 2.0f;
                    float stroke = Math.Max(1.2f, size / 14.0f);
                    using (Pen pen = new Pen(fg, stroke))
                    {
                        float rRing = size * 0.21f;
                        g.DrawEllipse(pen, cx - rRing, cy - rRing, rRing * 2f, rRing * 2f);
                        float rIn = size * 0.31f;
                        float rOut = size * 0.46f;
                        for (int i = 0; i < 8; i++)
                        {
                            double rad = i * Math.PI / 4.0;
                            g.DrawLine(pen,
                                cx + (float)(Math.Cos(rad) * rIn),
                                cy + (float)(Math.Sin(rad) * rIn),
                                cx + (float)(Math.Cos(rad) * rOut),
                                cy + (float)(Math.Sin(rad) * rOut));
                        }
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                return Icon.FromHandle(hIcon);
            }
        }

        protected override void ExitThreadCore()
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            if (_currentIcon != null)
            {
                DestroyIcon(_currentIcon.Handle);
                _currentIcon.Dispose();
                _currentIcon = null;
            }
            _flyout.Dispose();
            _controller.Dispose();
            base.ExitThreadCore();
        }
    }
}
