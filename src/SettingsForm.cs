using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace QuickSnap
{
    internal sealed class SettingsForm : Form
    {
        private readonly AppConfig _working;

        private TextBox _folderBox;
        private CheckBox _dateSubfolderCheck;

        private TextBox _fullHotkeyBox;
        private TextBox _regionHotkeyBox;
        private TextBox _repeatHotkeyBox;
        private TextBox _windowHotkeyBox;
        private TextBox _undoHotkeyBox;

        private TextBox _prefixBox;
        private ComboBox _formatCombo;
        private ComboBox _namingCombo;
        private ComboBox _delayCombo;
        private ComboBox _opacityCombo;

        private CheckBox _allMonitorsCheck;
        private CheckBox _clipboardCheck;
        private CheckBox _toastCheck;
        private CheckBox _annotationCheck;
        private CheckBox _pinTopMostCheck;
        private CheckBox _autoDockCheck;
        private CheckBox _autoStartCheck;

        public AppConfig ResultConfig
        {
            get { return _working; }
        }

        public SettingsForm(AppConfig current)
        {
            _working = current.Clone();

            Text = "QuickSnap 设置";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            BackColor = Color.FromArgb(24, 28, 36);
            ForeColor = Color.FromArgb(243, 244, 246);
            Font = new Font("Microsoft YaHei UI", 9f);
            ClientSize = new Size(520, 642);

            BuildLayout();
        }

        private void BuildLayout()
        {
            int y = 16;
            int labelX = 20;
            int inputX = 138;
            int inputW = 358;

            AddLabel("保存文件夹", labelX, y + 4);
            _folderBox = CreateTextBox(inputX, y, 278, _working.SaveFolder);
            Button browseBtn = CreateButton("选择...", inputX + 286, y - 1, 72, 26, Color.FromArgb(55, 65, 81));
            browseBtn.Click += OnBrowseFolder;
            Controls.Add(_folderBox);
            Controls.Add(browseBtn);
            y += 34;

            _dateSubfolderCheck = CreateCheckBox("按日期自动建立子目录（例如 2026-12-26）", inputX, y, _working.UseDateSubfolder);
            Controls.Add(_dateSubfolderCheck);
            y += 32;

            AddSectionDivider("全局快捷键（点击输入框后直接按组合键修改）", labelX, y);
            y += 24;

            AddLabel("一键全屏", labelX, y + 4);
            _fullHotkeyBox = CreateHotkeyBox(inputX, y, 154, _working.FullScreenModifiers, _working.FullScreenKey, 0);
            Controls.Add(_fullHotkeyBox);

            AddLabel("框选区域", inputX + 166, y + 4);
            _regionHotkeyBox = CreateHotkeyBox(inputX + 230, y, 128, _working.RegionModifiers, _working.RegionKey, 1);
            Controls.Add(_regionHotkeyBox);
            y += 36;

            AddLabel("重复上次选区", labelX, y + 4);
            _repeatHotkeyBox = CreateHotkeyBox(inputX, y, 154, _working.RepeatRegionModifiers, _working.RepeatRegionKey, 2);
            Controls.Add(_repeatHotkeyBox);

            AddLabel("活动窗口", inputX + 166, y + 4);
            _windowHotkeyBox = CreateHotkeyBox(inputX + 230, y, 128, _working.ActiveWindowModifiers, _working.ActiveWindowKey, 3);
            Controls.Add(_windowHotkeyBox);
            y += 36;

            AddLabel("撤回上一张", labelX, y + 4);
            _undoHotkeyBox = CreateHotkeyBox(inputX, y, inputW, _working.UndoModifiers, _working.UndoKey, 4);
            Controls.Add(_undoHotkeyBox);
            y += 38;

            AddSectionDivider("文件格式与外观", labelX, y);
            y += 24;

            AddLabel("文件前缀", labelX, y + 4);
            _prefixBox = CreateTextBox(inputX, y, 134, _working.FilePrefix);
            Controls.Add(_prefixBox);

            AddLabel("图片格式", inputX + 156, y + 4);
            _formatCombo = CreateComboBox(inputX + 226, y, 132);
            _formatCombo.Items.Add("PNG (无损)");
            _formatCombo.Items.Add("JPG (轻量)");
            _formatCombo.SelectedIndex = string.Equals(_working.ImageFormat, "jpg", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            Controls.Add(_formatCombo);
            y += 36;

            AddLabel("命名规则", labelX, y + 4);
            _namingCombo = CreateComboBox(inputX, y, inputW);
            _namingCombo.Items.Add("时间戳 (例如 shot_20261226_101530.png)");
            _namingCombo.Items.Add("递增序号 (例如 shot_0001.png)");
            _namingCombo.SelectedIndex = string.Equals(_working.NamingMode, "sequence", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            Controls.Add(_namingCombo);
            y += 36;

            AddLabel("延时秒数", labelX, y + 4);
            _delayCombo = CreateComboBox(inputX, y, 134);
            _delayCombo.Items.Add("3 秒倒计时");
            _delayCombo.Items.Add("5 秒倒计时");
            _delayCombo.SelectedIndex = (_working.DelaySeconds == 5) ? 1 : 0;
            Controls.Add(_delayCombo);

            AddLabel("悬浮透明度", inputX + 156, y + 4);
            _opacityCombo = CreateComboBox(inputX + 230, y, 128);
            _opacityCombo.Items.Add("100% (不透明)");
            _opacityCombo.Items.Add("95% (推荐)");
            _opacityCombo.Items.Add("85% (半透明)");
            _opacityCombo.Items.Add("75% (轻透)");
            _opacityCombo.SelectedIndex = OpacityToIndex(_working.ToolbarOpacityPercent);
            Controls.Add(_opacityCombo);
            y += 40;

            _pinTopMostCheck = CreateCheckBox("📌 始终固定在最前面（不管点击哪个窗口，悬浮条都保持可见）", labelX, y, _working.PinAlwaysOnTop);
            Controls.Add(_pinTopMostCheck);
            y += 28;

            _clipboardCheck = CreateCheckBox("📋 截图后自动复制到剪贴板（微信/QQ/网页可直接 Ctrl+V 粘贴发给别人）", labelX, y, _working.CopyToClipboard);
            Controls.Add(_clipboardCheck);
            y += 28;

            _allMonitorsCheck = CreateCheckBox("一键全屏时截取所有显示器（否则仅主屏）", labelX, y, _working.CaptureAllMonitors);
            Controls.Add(_allMonitorsCheck);
            y += 28;

            _toastCheck = CreateCheckBox("静默保存后在右下角显示轻提示（不抢焦点）", labelX, y, _working.ShowToast);
            Controls.Add(_toastCheck);
            y += 28;

            _annotationCheck = CreateCheckBox("框选松开后默认进入微调与标注模式（不勾选时按住 Shift 临时进入）", labelX, y, _working.EnableAnnotationMode);
            Controls.Add(_annotationCheck);
            y += 28;

            _autoDockCheck = CreateCheckBox("悬浮条拖到屏幕边缘时自动贴边隐藏（关闭则始终完整显示）", labelX, y, _working.AutoDockEdge);
            Controls.Add(_autoDockCheck);
            y += 28;

            _autoStartCheck = CreateCheckBox("开机自动启动（静默隐藏到系统托盘，快捷键随时可用）", labelX, y, _working.StartWithWindows);
            Controls.Add(_autoStartCheck);
            y += 38;

            Button shortcutBtn = CreateButton("创建桌面快捷方式", labelX, y, 134, 32, Color.FromArgb(45, 53, 68));
            shortcutBtn.Click += OnCreateShortcutClicked;

            Button cancelBtn = CreateButton("取消", 326, y, 80, 32, Color.FromArgb(55, 65, 81));
            cancelBtn.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

            Button saveBtn = CreateButton("保存设置", 416, y, 80, 32, Color.FromArgb(37, 99, 235));
            saveBtn.Click += OnSaveClicked;

            Controls.Add(shortcutBtn);
            Controls.Add(cancelBtn);
            Controls.Add(saveBtn);
        }

        private void OnCreateShortcutClicked(object sender, EventArgs e)
        {
            string shortcutPath;
            string error;
            if (DesktopShortcutHelper.CreateDesktopShortcut(out shortcutPath, out error))
            {
                MessageBox.Show(this, "已在桌面创建快捷方式：\n" + shortcutPath, "创建成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show(this, "创建桌面快捷方式失败：\n" + error, "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static int OpacityToIndex(int pct)
        {
            if (pct >= 98) return 0;
            if (pct >= 90) return 1;
            if (pct >= 80) return 2;
            return 3;
        }

        private static int IndexToOpacity(int idx)
        {
            if (idx == 0) return 100;
            if (idx == 1) return 96;
            if (idx == 2) return 85;
            return 75;
        }

        private void AddSectionDivider(string title, int x, int y)
        {
            Label lbl = new Label();
            lbl.Text = title;
            lbl.Font = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Bold);
            lbl.ForeColor = Color.FromArgb(147, 197, 253);
            lbl.AutoSize = true;
            lbl.Location = new Point(x, y);
            Controls.Add(lbl);
        }

        private void AddLabel(string text, int x, int y)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.AutoSize = true;
            lbl.Location = new Point(x, y);
            lbl.ForeColor = Color.FromArgb(209, 213, 219);
            Controls.Add(lbl);
        }

        private TextBox CreateTextBox(int x, int y, int width, string value)
        {
            TextBox tb = new TextBox();
            tb.Location = new Point(x, y);
            tb.Width = width;
            tb.Text = value;
            tb.BackColor = Color.FromArgb(35, 41, 54);
            tb.ForeColor = Color.White;
            tb.BorderStyle = BorderStyle.FixedSingle;
            return tb;
        }

        private ComboBox CreateComboBox(int x, int y, int width)
        {
            ComboBox cb = new ComboBox();
            cb.Location = new Point(x, y);
            cb.Width = width;
            cb.DropDownStyle = ComboBoxStyle.DropDownList;
            cb.BackColor = Color.FromArgb(35, 41, 54);
            cb.ForeColor = Color.White;
            cb.FlatStyle = FlatStyle.Flat;
            return cb;
        }

        private CheckBox CreateCheckBox(string text, int x, int y, bool isChecked)
        {
            CheckBox chk = new CheckBox();
            chk.Text = text;
            chk.Location = new Point(x, y);
            chk.AutoSize = true;
            chk.Checked = isChecked;
            chk.ForeColor = Color.FromArgb(229, 231, 235);
            return chk;
        }

        private Button CreateButton(string text, int x, int y, int width, int height, Color bg)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Location = new Point(x, y);
            btn.Size = new Size(width, height);
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.BackColor = bg;
            btn.ForeColor = Color.White;
            btn.Cursor = Cursors.Hand;
            return btn;
        }

        private TextBox CreateHotkeyBox(int x, int y, int width, uint modifiers, Keys key, int slotIndex)
        {
            TextBox tb = CreateTextBox(x, y, width, AppConfig.FormatHotkey(modifiers, key));
            tb.ReadOnly = true;
            tb.Cursor = Cursors.Hand;
            tb.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;

                Keys keyCode = e.KeyCode;
                if (keyCode == Keys.ControlKey || keyCode == Keys.ShiftKey || keyCode == Keys.Menu
                    || keyCode == Keys.LWin || keyCode == Keys.RWin || keyCode == Keys.Escape)
                {
                    return;
                }

                uint mods = NativeMethods.MOD_NONE;
                if (e.Control) mods |= NativeMethods.MOD_CONTROL;
                if (e.Alt) mods |= NativeMethods.MOD_ALT;
                if (e.Shift) mods |= NativeMethods.MOD_SHIFT;

                bool isFunctionKey = keyCode >= Keys.F1 && keyCode <= Keys.F12;
                if (mods == NativeMethods.MOD_NONE && !isFunctionKey && keyCode != Keys.PrintScreen)
                {
                    return;
                }

                if (slotIndex == 0) { _working.FullScreenModifiers = mods; _working.FullScreenKey = keyCode; }
                else if (slotIndex == 1) { _working.RegionModifiers = mods; _working.RegionKey = keyCode; }
                else if (slotIndex == 2) { _working.RepeatRegionModifiers = mods; _working.RepeatRegionKey = keyCode; }
                else if (slotIndex == 3) { _working.ActiveWindowModifiers = mods; _working.ActiveWindowKey = keyCode; }
                else if (slotIndex == 4) { _working.UndoModifiers = mods; _working.UndoKey = keyCode; }

                tb.Text = AppConfig.FormatHotkey(mods, keyCode);
            };
            return tb;
        }

        private void OnBrowseFolder(object sender, EventArgs e)
        {
            string picked = FolderPickerHelper.PickFolder(this, _folderBox.Text, "选择截图保存文件夹");
            if (!string.IsNullOrEmpty(picked))
            {
                _folderBox.Text = picked;
            }
        }

        private void OnSaveClicked(object sender, EventArgs e)
        {
            string folder = _folderBox.Text.Trim();
            if (folder.Length == 0)
            {
                MessageBox.Show(this, "保存文件夹不能为空。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Dictionary<string, bool> uniqueKeys = new Dictionary<string, bool>();
            string[] hotkeys = new string[]
            {
                AppConfig.FormatHotkey(_working.FullScreenModifiers, _working.FullScreenKey),
                AppConfig.FormatHotkey(_working.RegionModifiers, _working.RegionKey),
                AppConfig.FormatHotkey(_working.RepeatRegionModifiers, _working.RepeatRegionKey),
                AppConfig.FormatHotkey(_working.ActiveWindowModifiers, _working.ActiveWindowKey),
                AppConfig.FormatHotkey(_working.UndoModifiers, _working.UndoKey)
            };

            for (int i = 0; i < hotkeys.Length; i++)
            {
                if (uniqueKeys.ContainsKey(hotkeys[i]))
                {
                    MessageBox.Show(this, "存在重复的全局快捷键（" + hotkeys[i] + "），请修改后再保存。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                uniqueKeys[hotkeys[i]] = true;
            }

            _working.SetSaveFolder(folder);
            _working.UseDateSubfolder = _dateSubfolderCheck.Checked;
            _working.FilePrefix = AppConfig.SanitizePrefix(_prefixBox.Text);
            _working.ImageFormat = _formatCombo.SelectedIndex == 1 ? "jpg" : "png";
            _working.NamingMode = _namingCombo.SelectedIndex == 1 ? "sequence" : "timestamp";
            _working.DelaySeconds = _delayCombo.SelectedIndex == 1 ? 5 : 3;
            _working.ToolbarOpacityPercent = IndexToOpacity(_opacityCombo.SelectedIndex);
            _working.PinAlwaysOnTop = _pinTopMostCheck.Checked;
            _working.CaptureAllMonitors = _allMonitorsCheck.Checked;
            _working.CopyToClipboard = _clipboardCheck.Checked;
            _working.ShowToast = _toastCheck.Checked;
            _working.EnableAnnotationMode = _annotationCheck.Checked;
            _working.AutoDockEdge = _autoDockCheck.Checked;
            _working.StartWithWindows = _autoStartCheck.Checked;

            StartupHelper.SetAutoStart(_working.StartWithWindows);

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
