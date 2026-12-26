using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace QuickSnap
{
    internal sealed class SettingsForm : Form
    {
        private readonly AppConfig _working;

        private TextBox _folderBox;
        private TextBox _fullHotkeyBox;
        private TextBox _regionHotkeyBox;
        private ComboBox _formatCombo;
        private ComboBox _namingCombo;
        private TextBox _prefixBox;
        private CheckBox _allMonitorsCheck;
        private CheckBox _clipboardCheck;
        private CheckBox _toastCheck;

        public AppConfig ResultConfig
        {
            get { return _working; }
        }

        public SettingsForm(AppConfig current)
        {
            _working = new AppConfig();
            _working.SaveFolder = current.SaveFolder;
            _working.FullScreenModifiers = current.FullScreenModifiers;
            _working.FullScreenKey = current.FullScreenKey;
            _working.RegionModifiers = current.RegionModifiers;
            _working.RegionKey = current.RegionKey;
            _working.ImageFormat = current.ImageFormat;
            _working.FilePrefix = current.FilePrefix;
            _working.NamingMode = current.NamingMode;
            _working.CaptureAllMonitors = current.CaptureAllMonitors;
            _working.CopyToClipboard = current.CopyToClipboard;
            _working.ShowToast = current.ShowToast;
            _working.ToolbarX = current.ToolbarX;
            _working.ToolbarY = current.ToolbarY;

            Text = "QuickSnap 设置";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            BackColor = Color.FromArgb(24, 28, 36);
            ForeColor = Color.FromArgb(243, 244, 246);
            Font = new Font("Microsoft YaHei UI", 9f);
            ClientSize = new Size(460, 415);

            BuildLayout();
        }

        private void BuildLayout()
        {
            int y = 18;
            int labelX = 20;
            int inputX = 130;
            int inputW = 305;

            AddLabel("保存文件夹", labelX, y + 4);
            _folderBox = CreateTextBox(inputX, y, 225, _working.SaveFolder);
            Button browseBtn = CreateButton("选择...", inputX + 233, y - 1, 72, 27, Color.FromArgb(55, 65, 81));
            browseBtn.Click += OnBrowseFolder;
            Controls.Add(_folderBox);
            Controls.Add(browseBtn);
            y += 42;

            AddLabel("全屏快捷键", labelX, y + 4);
            _fullHotkeyBox = CreateHotkeyBox(inputX, y, inputW, _working.FullScreenModifiers, _working.FullScreenKey, true);
            Controls.Add(_fullHotkeyBox);
            y += 42;

            AddLabel("框选快捷键", labelX, y + 4);
            _regionHotkeyBox = CreateHotkeyBox(inputX, y, inputW, _working.RegionModifiers, _working.RegionKey, false);
            Controls.Add(_regionHotkeyBox);
            y += 42;

            AddLabel("文件前缀", labelX, y + 4);
            _prefixBox = CreateTextBox(inputX, y, 130, _working.FilePrefix);
            Controls.Add(_prefixBox);

            AddLabel("图片格式", inputX + 145, y + 4);
            _formatCombo = CreateComboBox(inputX + 215, y, 90);
            _formatCombo.Items.Add("PNG (无损)");
            _formatCombo.Items.Add("JPG (轻量)");
            _formatCombo.SelectedIndex = string.Equals(_working.ImageFormat, "jpg", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            Controls.Add(_formatCombo);
            y += 42;

            AddLabel("命名规则", labelX, y + 4);
            _namingCombo = CreateComboBox(inputX, y, inputW);
            _namingCombo.Items.Add("时间戳 (例如 shot_20261226_101530.png)");
            _namingCombo.Items.Add("递增序号 (例如 shot_0001.png)");
            _namingCombo.SelectedIndex = string.Equals(_working.NamingMode, "sequence", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            Controls.Add(_namingCombo);
            y += 44;

            _allMonitorsCheck = CreateCheckBox("一键全屏时截取所有显示器（否则仅主屏）", labelX, y, _working.CaptureAllMonitors);
            Controls.Add(_allMonitorsCheck);
            y += 30;

            _clipboardCheck = CreateCheckBox("保存截图的同时自动复制到剪贴板", labelX, y, _working.CopyToClipboard);
            Controls.Add(_clipboardCheck);
            y += 30;

            _toastCheck = CreateCheckBox("静默保存后在右下角显示轻提示（不抢焦点）", labelX, y, _working.ShowToast);
            Controls.Add(_toastCheck);
            y += 34;

            Label hintLabel = new Label();
            hintLabel.Text = "提示：点击快捷键输入框后，直接按下新的组合键即可修改。";
            hintLabel.ForeColor = Color.FromArgb(156, 163, 175);
            hintLabel.Font = new Font("Microsoft YaHei UI", 8.2f);
            hintLabel.AutoSize = true;
            hintLabel.Location = new Point(labelX, y);
            Controls.Add(hintLabel);
            y += 34;

            Button cancelBtn = CreateButton("取消", 265, y, 80, 32, Color.FromArgb(55, 65, 81));
            cancelBtn.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

            Button saveBtn = CreateButton("保存设置", 355, y, 80, 32, Color.FromArgb(37, 99, 235));
            saveBtn.Click += OnSaveClicked;

            Controls.Add(cancelBtn);
            Controls.Add(saveBtn);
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

        private TextBox CreateHotkeyBox(int x, int y, int width, uint modifiers, Keys key, bool isFullScreen)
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

                if (isFullScreen)
                {
                    _working.FullScreenModifiers = mods;
                    _working.FullScreenKey = keyCode;
                }
                else
                {
                    _working.RegionModifiers = mods;
                    _working.RegionKey = keyCode;
                }

                tb.Text = AppConfig.FormatHotkey(mods, keyCode);
            };
            return tb;
        }

        private void OnBrowseFolder(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "选择截图保存文件夹";
                dialog.ShowNewFolderButton = true;
                if (Directory.Exists(_folderBox.Text))
                {
                    dialog.SelectedPath = _folderBox.Text;
                }

                if (dialog.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(dialog.SelectedPath))
                {
                    _folderBox.Text = dialog.SelectedPath;
                }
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

            if (_working.FullScreenModifiers == _working.RegionModifiers
                && _working.FullScreenKey == _working.RegionKey)
            {
                MessageBox.Show(this, "全屏快捷键与框选快捷键不能相同。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _working.SaveFolder = folder;
            _working.FilePrefix = AppConfig.SanitizePrefix(_prefixBox.Text);
            _working.ImageFormat = _formatCombo.SelectedIndex == 1 ? "jpg" : "png";
            _working.NamingMode = _namingCombo.SelectedIndex == 1 ? "sequence" : "timestamp";
            _working.CaptureAllMonitors = _allMonitorsCheck.Checked;
            _working.CopyToClipboard = _clipboardCheck.Checked;
            _working.ShowToast = _toastCheck.Checked;

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
