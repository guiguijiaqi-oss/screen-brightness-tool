using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ScreenBrightness
{
    public class FluentSlider : Control
    {
        private int _value = 50;
        private bool _dragging = false;
        private bool _hovering = false;

        public event EventHandler ValueChanged;

        public int Value
        {
            get { return _value; }
            set
            {
                int clamped = value;
                if (clamped < 0) clamped = 0;
                if (clamped > 100) clamped = 100;
                if (_value != clamped)
                {
                    _value = clamped;
                    Invalidate();
                    if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
                }
            }
        }

        public void SetValueSilent(int value)
        {
            int clamped = value;
            if (clamped < 0) clamped = 0;
            if (clamped > 100) clamped = 100;
            if (_value != clamped)
            {
                _value = clamped;
                Invalidate();
            }
        }

        public FluentSlider()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Height = 32;
        }

        private int TrackLeft { get { return 12; } }
        private int TrackRight { get { return Width - 12; } }
        private int TrackWidth { get { return Math.Max(10, TrackRight - TrackLeft); } }

        private void UpdateFromMouseX(int x)
        {
            double ratio = (double)(x - TrackLeft) / TrackWidth;
            if (ratio < 0.0) ratio = 0.0;
            if (ratio > 1.0) ratio = 1.0;
            Value = (int)Math.Round(ratio * 100.0);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                Capture = true;
                UpdateFromMouseX(e.X);
                Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging)
            {
                UpdateFromMouseX(e.X);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_dragging)
            {
                _dragging = false;
                Capture = false;
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hovering = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hovering = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int cy = Height / 2;
            int trackH = 6;
            int trackY = cy - trackH / 2;
            int left = TrackLeft;
            int w = TrackWidth;
            float thumbX = left + (float)(w * _value / 100.0);

            // Background track
            using (GraphicsPath bgPath = CreateRoundRect(left, trackY, w, trackH, 3))
            using (SolidBrush bgBrush = new SolidBrush(Color.FromArgb(62, 62, 72)))
            {
                g.FillPath(bgBrush, bgPath);
            }

            // Active warm-gold fill
            float activeW = Math.Max(0, thumbX - left);
            if (activeW > 1f)
            {
                using (GraphicsPath fillPath = CreateRoundRect(left, trackY, activeW, trackH, 3))
                using (LinearGradientBrush fillBrush = new LinearGradientBrush(
                    new PointF(left, trackY),
                    new PointF(left + w, trackY),
                    Color.FromArgb(245, 166, 35),
                    Color.FromArgb(255, 214, 79)))
                {
                    g.FillPath(fillBrush, fillPath);
                }
            }

            // Thumb outer ring + inner bright core
            float outerR = _dragging ? 10.5f : (_hovering ? 10.0f : 9.0f);
            float innerR = _dragging ? 5.2f : (_hovering ? 6.0f : 5.5f);

            using (SolidBrush shadowBrush = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
            {
                g.FillEllipse(shadowBrush, thumbX - outerR - 1, cy - outerR + 1, (outerR + 1) * 2, (outerR + 1) * 2);
            }
            using (SolidBrush outerBrush = new SolidBrush(Color.FromArgb(52, 52, 60)))
            using (Pen rimPen = new Pen(Color.FromArgb(95, 95, 108), 1.2f))
            {
                g.FillEllipse(outerBrush, thumbX - outerR, cy - outerR, outerR * 2, outerR * 2);
                g.DrawEllipse(rimPen, thumbX - outerR, cy - outerR, outerR * 2, outerR * 2);
            }
            using (SolidBrush innerBrush = new SolidBrush(Color.FromArgb(255, 206, 68)))
            {
                g.FillEllipse(innerBrush, thumbX - innerR, cy - innerR, innerR * 2, innerR * 2);
            }
        }

        private static GraphicsPath CreateRoundRect(float x, float y, float w, float h, float r)
        {
            GraphicsPath path = new GraphicsPath();
            float d = r * 2f;
            if (w < d) d = w;
            if (h < d) d = h;
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    public class PresetButton : Control
    {
        public int PresetIndex;
        public string IconText;
        public string LabelText;
        public int BrightnessValue;
        public bool IsActive;

        private bool _hover;
        private bool _pressed;

        public event EventHandler PresetClicked;
        public event EventHandler SaveCurrentRequested;

        public PresetButton()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            _pressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _pressed = true;
                Invalidate();
            }
            else if (e.Button == MouseButtons.Right)
            {
                if (SaveCurrentRequested != null) SaveCurrentRequested(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && _pressed)
            {
                _pressed = false;
                Invalidate();
                if (ClientRectangle.Contains(e.Location) && PresetClicked != null)
                {
                    PresetClicked(this, EventArgs.Empty);
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Color bg;
            Color border;
            Color titleColor;
            Color subColor;

            if (IsActive)
            {
                bg = _hover ? Color.FromArgb(74, 62, 34) : Color.FromArgb(62, 52, 30);
                border = Color.FromArgb(245, 185, 50);
                titleColor = Color.FromArgb(255, 224, 120);
                subColor = Color.FromArgb(245, 198, 86);
            }
            else if (_pressed)
            {
                bg = Color.FromArgb(58, 58, 68);
                border = Color.FromArgb(92, 92, 108);
                titleColor = Color.White;
                subColor = Color.FromArgb(190, 190, 204);
            }
            else if (_hover)
            {
                bg = Color.FromArgb(52, 52, 62);
                border = Color.FromArgb(84, 84, 98);
                titleColor = Color.White;
                subColor = Color.FromArgb(180, 180, 196);
            }
            else
            {
                bg = Color.FromArgb(40, 40, 48);
                border = Color.FromArgb(60, 60, 72);
                titleColor = Color.FromArgb(232, 232, 240);
                subColor = Color.FromArgb(150, 150, 166);
            }

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = CreateRoundRect(rect.X, rect.Y, rect.Width, rect.Height, 8f))
            using (SolidBrush br = new SolidBrush(bg))
            using (Pen pen = new Pen(border, 1.1f))
            {
                g.FillPath(br, path);
                g.DrawPath(pen, path);
            }

            using (Font fTitle = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold))
            using (Font fSub = new Font("Segoe UI", 8.2f, FontStyle.Regular))
            using (SolidBrush tb = new SolidBrush(titleColor))
            using (SolidBrush sb = new SolidBrush(subColor))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString(IconText + " " + LabelText, fTitle, tb, new RectangleF(0, 4, Width, Height * 0.5f), sf);
                g.DrawString(BrightnessValue + "%", fSub, sb, new RectangleF(0, Height * 0.48f, Width, Height * 0.44f), sf);
            }
        }

        private static GraphicsPath CreateRoundRect(float x, float y, float w, float h, float r)
        {
            GraphicsPath path = new GraphicsPath();
            float d = r * 2f;
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    public class FlyoutForm : Form
    {
        private const int CS_DROPSHADOW = 0x00020000;
        private readonly MonitorController _controller;
        private readonly AppSettings _settings;
        private readonly List<FluentSlider> _sliders = new List<FluentSlider>();
        private readonly List<Label> _valueLabels = new List<Label>();
        private readonly List<PresetButton> _presetButtons = new List<PresetButton>();
        private Panel _monitorsHost;
        private Panel _presetsHost;
        private Label _hintLabel;
        private DateTime _lastHiddenUtc = DateTime.MinValue;
        private bool _updatingUi = false;

        public event EventHandler BrightnessUpdated;

        public DateTime LastHiddenUtc
        {
            get { return _lastHiddenUtc; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= CS_DROPSHADOW;
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW (hide from Alt+Tab)
                return cp;
            }
        }

        public FlyoutForm(MonitorController controller, AppSettings settings)
        {
            _controller = controller;
            _settings = settings;

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Color.FromArgb(30, 30, 36);
            ForeColor = Color.White;
            Width = 360;
            Height = 250;
            DoubleBuffered = true;
            KeyPreview = true;

            BuildChrome();
            RebuildMonitorCards();
            RebuildPresetButtons();

            Deactivate += delegate
            {
                HideFlyout();
            };
        }

        private void BuildChrome()
        {
            // Header panel
            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 46;
            header.Padding = new Padding(16, 10, 12, 6);
            header.BackColor = Color.Transparent;

            Label titleIcon = new Label();
            titleIcon.Text = "\uE706";
            titleIcon.Font = new Font("Segoe MDL2 Assets", 12.0f, FontStyle.Regular);
            titleIcon.ForeColor = Color.FromArgb(245, 245, 250);
            titleIcon.AutoSize = true;
            titleIcon.Location = new Point(15, 13);
            header.Controls.Add(titleIcon);

            Label title = new Label();
            title.Text = "屏幕亮度";
            title.Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
            title.ForeColor = Color.FromArgb(245, 245, 250);
            title.AutoSize = true;
            title.Location = new Point(38, 12);
            header.Controls.Add(title);

            Button btnRefresh = CreateHeaderButton("↻", "重新读取显示器硬件亮度");
            btnRefresh.Location = new Point(Width - 68, 10);
            btnRefresh.Click += delegate
            {
                _controller.RefreshMonitors();
                RebuildMonitorCards();
                SyncActivePresetHighlight();
                if (BrightnessUpdated != null) BrightnessUpdated(this, EventArgs.Empty);
                ShowTransientHint("已重新读取显示器硬件状态");
            };
            header.Controls.Add(btnRefresh);

            Button btnClose = CreateHeaderButton("✕", "收起面板 (Esc)");
            btnClose.Location = new Point(Width - 36, 10);
            btnClose.Click += delegate { HideFlyout(); };
            header.Controls.Add(btnClose);

            // Footer hint
            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = 30;
            footer.BackColor = Color.FromArgb(24, 24, 29);

            _hintLabel = new Label();
            _hintLabel.Dock = DockStyle.Fill;
            _hintLabel.TextAlign = ContentAlignment.MiddleCenter;
            _hintLabel.Font = new Font("Microsoft YaHei UI", 7.8f);
            _hintLabel.ForeColor = Color.FromArgb(142, 142, 158);
            ResetDefaultHint();
            footer.Controls.Add(_hintLabel);

            // Presets host
            _presetsHost = new Panel();
            _presetsHost.Dock = DockStyle.Bottom;
            _presetsHost.Height = 76;
            _presetsHost.Padding = new Padding(14, 6, 14, 10);
            _presetsHost.BackColor = Color.Transparent;

            // Monitors host
            _monitorsHost = new Panel();
            _monitorsHost.Dock = DockStyle.Fill;
            _monitorsHost.Padding = new Padding(14, 4, 14, 6);
            _monitorsHost.BackColor = Color.Transparent;

            Controls.Add(_monitorsHost);
            Controls.Add(_presetsHost);
            Controls.Add(footer);
            Controls.Add(header);
        }

        private Button CreateHeaderButton(string text, string tooltip)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Size = new Size(26, 26);
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(55, 55, 66);
            btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(70, 70, 84);
            btn.BackColor = Color.Transparent;
            btn.ForeColor = Color.FromArgb(190, 190, 206);
            btn.Font = new Font("Segoe UI Symbol", 9.5f);
            btn.Cursor = Cursors.Hand;
            btn.TabStop = false;
            ToolTip tip = new ToolTip();
            tip.SetToolTip(btn, tooltip);
            return btn;
        }

        public void RebuildMonitorCards()
        {
            _monitorsHost.SuspendLayout();
            _monitorsHost.Controls.Clear();
            _sliders.Clear();
            _valueLabels.Clear();

            IList<MonitorItem> list = _controller.Monitors;
            int cardHeight = 82;
            int gap = 8;

            if (list.Count == 0)
            {
                Label empty = new Label();
                empty.Text = "未检测到支持 DDC/CI 或 WMI 的显示器\n请检查显示器 OSD 菜单中是否开启了 DDC/CI";
                empty.ForeColor = Color.FromArgb(230, 170, 90);
                empty.Font = new Font("Microsoft YaHei UI", 8.8f);
                empty.TextAlign = ContentAlignment.MiddleCenter;
                empty.Dock = DockStyle.Fill;
                _monitorsHost.Controls.Add(empty);
                Height = 46 + 86 + 76 + 30;
            }
            else
            {
                int y = 4;
                for (int i = 0; i < list.Count; i++)
                {
                    MonitorItem mon = list[i];
                    Panel card = new Panel();
                    card.Location = new Point(14, y);
                    card.Size = new Size(Width - 28, cardHeight);
                    card.BackColor = Color.FromArgb(40, 40, 48);

                    Label lblName = new Label();
                    lblName.Text = mon.Name;
                    lblName.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Bold);
                    lblName.ForeColor = Color.FromArgb(240, 240, 248);
                    lblName.Location = new Point(12, 10);
                    lblName.AutoSize = true;
                    lblName.MaximumSize = new Size(175, 22);
                    card.Controls.Add(lblName);

                    Label lblBadge = new Label();
                    lblBadge.Text = mon.BackendLabel;
                    lblBadge.Font = new Font("Microsoft YaHei UI", 7.3f);
                    lblBadge.ForeColor = Color.FromArgb(148, 210, 170);
                    lblBadge.BackColor = Color.FromArgb(32, 54, 44);
                    lblBadge.AutoSize = true;
                    lblBadge.Padding = new Padding(4, 1, 4, 1);
                    lblBadge.Location = new Point(Math.Min(195, lblName.PreferredWidth + 20), 11);
                    card.Controls.Add(lblBadge);

                    Label lblVal = new Label();
                    lblVal.Text = mon.CurrentPercent + "%";
                    lblVal.Font = new Font("Segoe UI", 13.5f, FontStyle.Bold);
                    lblVal.ForeColor = Color.FromArgb(255, 212, 82);
                    lblVal.TextAlign = ContentAlignment.MiddleRight;
                    lblVal.Size = new Size(64, 28);
                    lblVal.Location = new Point(card.Width - 74, 7);
                    card.Controls.Add(lblVal);

                    FluentSlider slider = new FluentSlider();
                    slider.Location = new Point(6, 42);
                    slider.Size = new Size(card.Width - 12, 32);
                    slider.SetValueSilent(mon.CurrentPercent);

                    MonitorItem capturedMon = mon;
                    Label capturedLbl = lblVal;
                    slider.ValueChanged += delegate
                    {
                        if (_updatingUi) return;
                        capturedLbl.Text = slider.Value + "%";
                        capturedMon.SetBrightnessAsync(slider.Value);
                        SyncActivePresetHighlight();
                        if (BrightnessUpdated != null) BrightnessUpdated(this, EventArgs.Empty);
                    };

                    card.Controls.Add(slider);
                    _monitorsHost.Controls.Add(card);
                    _sliders.Add(slider);
                    _valueLabels.Add(lblVal);

                    y += cardHeight + gap;
                }

                Height = 46 + y + 4 + 76 + 30;
            }

            _monitorsHost.ResumeLayout();
            PositionNearTray();
        }

        public void RebuildPresetButtons()
        {
            _presetsHost.SuspendLayout();
            _presetsHost.Controls.Clear();
            _presetButtons.Clear();

            Label lbl = new Label();
            lbl.Text = "一键情景预设（右键按钮可将当前亮度存为该预设）";
            lbl.Font = new Font("Microsoft YaHei UI", 7.6f);
            lbl.ForeColor = Color.FromArgb(148, 148, 164);
            lbl.Location = new Point(14, 2);
            lbl.AutoSize = true;
            _presetsHost.Controls.Add(lbl);

            int count = _settings.Presets.Count;
            int totalW = Width - 28;
            int gap = 8;
            int btnW = (totalW - gap * (count - 1)) / count;

            for (int i = 0; i < count; i++)
            {
                PresetItem p = _settings.Presets[i];
                PresetButton btn = new PresetButton();
                btn.PresetIndex = i;
                btn.IconText = p.Icon;
                btn.LabelText = p.Name;
                btn.BrightnessValue = p.Brightness;
                btn.Location = new Point(14 + i * (btnW + gap), 22);
                btn.Size = new Size(btnW, 44);

                int idx = i;
                btn.PresetClicked += delegate
                {
                    ApplyBrightnessToAll(_settings.Presets[idx].Brightness);
                    ShowTransientHint(string.Format("已切换至「{0}」预设 ({1}%)", _settings.Presets[idx].Name, _settings.Presets[idx].Brightness));
                };
                btn.SaveCurrentRequested += delegate
                {
                    if (_controller.Monitors.Count > 0)
                    {
                        int cur = _controller.Monitors[0].CurrentPercent;
                        _settings.Presets[idx].Brightness = cur;
                        _settings.Save();
                        btn.BrightnessValue = cur;
                        SyncActivePresetHighlight();
                        ShowTransientHint(string.Format("已将「{0}」预设更新为 {1}%", _settings.Presets[idx].Name, cur));
                    }
                };

                _presetsHost.Controls.Add(btn);
                _presetButtons.Add(btn);
            }

            SyncActivePresetHighlight();
            _presetsHost.ResumeLayout();
        }

        public void ApplyBrightnessToAll(int percent)
        {
            if (percent < 0) percent = 0;
            if (percent > 100) percent = 100;

            _updatingUi = true;
            for (int i = 0; i < _controller.Monitors.Count && i < _sliders.Count; i++)
            {
                _sliders[i].SetValueSilent(percent);
                _valueLabels[i].Text = percent + "%";
                _controller.Monitors[i].SetBrightnessAsync(percent);
            }
            _updatingUi = false;

            SyncActivePresetHighlight();
            if (BrightnessUpdated != null) BrightnessUpdated(this, EventArgs.Empty);
        }

        public void SyncFromController()
        {
            _updatingUi = true;
            for (int i = 0; i < _controller.Monitors.Count && i < _sliders.Count; i++)
            {
                int v = _controller.Monitors[i].CurrentPercent;
                _sliders[i].SetValueSilent(v);
                _valueLabels[i].Text = v + "%";
            }
            _updatingUi = false;
            SyncActivePresetHighlight();
        }

        private void SyncActivePresetHighlight()
        {
            int cur = _controller.Monitors.Count > 0 ? _controller.Monitors[0].CurrentPercent : -1;
            for (int i = 0; i < _presetButtons.Count; i++)
            {
                bool active = (cur >= 0 && _presetButtons[i].BrightnessValue == cur);
                if (_presetButtons[i].IsActive != active)
                {
                    _presetButtons[i].IsActive = active;
                    _presetButtons[i].Invalidate();
                }
            }
        }

        public void ShowFlyout()
        {
            // Refresh current hardware readings before displaying
            for (int i = 0; i < _controller.Monitors.Count; i++)
            {
                _controller.Monitors[i].RefreshBrightness();
            }
            SyncFromController();
            ResetDefaultHint();
            PositionNearTray();
            Show();
            Activate();
        }

        public void HideFlyout()
        {
            if (Visible)
            {
                _lastHiddenUtc = DateTime.UtcNow;
                Hide();
            }
        }

        private void PositionNearTray()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            int margin = 12;
            int x = work.Right - Width - margin;
            int y = work.Bottom - Height - margin;
            if (x < work.Left + margin) x = work.Left + margin;
            if (y < work.Top + margin) y = work.Top + margin;
            Location = new Point(x, y);
        }

        private void ResetDefaultHint()
        {
            if (_hintLabel != null)
            {
                _hintLabel.Text = string.Format("滚轮 ±{0}% · Shift+滚轮 ±1% · 右键托盘可设开机自启", _settings.WheelStep);
            }
        }

        private void ShowTransientHint(string msg)
        {
            if (_hintLabel != null)
            {
                _hintLabel.Text = msg;
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_controller.Monitors.Count == 0) return;

            int step = (ModifierKeys & Keys.Shift) == Keys.Shift ? 1 : _settings.WheelStep;
            int delta = e.Delta > 0 ? step : -step;
            int target = _controller.Monitors[0].CurrentPercent + delta;
            ApplyBrightnessToAll(target);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                HideFlyout();
            }
            else if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Right)
            {
                if (_controller.Monitors.Count > 0)
                {
                    int step = e.Shift ? 1 : _settings.WheelStep;
                    ApplyBrightnessToAll(_controller.Monitors[0].CurrentPercent + step);
                }
            }
            else if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Left)
            {
                if (_controller.Monitors.Count > 0)
                {
                    int step = e.Shift ? 1 : _settings.WheelStep;
                    ApplyBrightnessToAll(_controller.Monitors[0].CurrentPercent - step);
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen borderPen = new Pen(Color.FromArgb(68, 68, 82), 1f))
            {
                e.Graphics.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
            }
        }
    }
}
