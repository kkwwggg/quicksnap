using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace QuickSnap
{
    internal sealed class FloatingToolbarForm : Form
    {
        private const int HOTKEY_ID_FULLSCREEN = 1001;
        private const int HOTKEY_ID_REGION = 1002;

        private const int EXPANDED_WIDTH = 446;
        private const int COMPACT_WIDTH = 228;
        private const int BAR_HEIGHT = 44;

        private AppConfig _config;
        private Icon _appIcon;
        private NotifyIcon _trayIcon;
        private ToolTip _toolTip;
        private int _sessionCount;
        private bool _isCompact;
        private bool _isCapturing;
        private bool _forceExit;

        private Label _gripLabel;
        private Button _folderBtn;
        private Button _regionBtn;
        private Button _fullBtn;
        private Button _countBtn;
        private Button _settingsBtn;
        private Button _compactBtn;
        private Button _trayBtn;
        private Button _closeBtn;

        private MenuItem _trayFolderItem;
        private MenuItem _trayFullItem;
        private MenuItem _trayRegionItem;

        public FloatingToolbarForm(AppConfig config)
        {
            _config = config;
            _appIcon = IconFactory.CreateAppIcon();

            FormBorderStyle = FormBorderStyle.None;
            TopMost = true;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(24, 28, 36);
            ForeColor = Color.White;
            Icon = _appIcon;
            Text = "QuickSnap 快截";
            Size = new Size(EXPANDED_WIDTH, BAR_HEIGHT);

            _toolTip = new ToolTip();
            _toolTip.InitialDelay = 250;
            _toolTip.AutoPopDelay = 8000;

            BuildControls();
            BuildTrayIcon();
            PositionInitialLocation();
            RefreshLabels();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_TOPMOST;
                return cp;
            }
        }

        private void BuildControls()
        {
            _gripLabel = new Label();
            _gripLabel.Text = "⋮⋮";
            _gripLabel.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            _gripLabel.ForeColor = Color.FromArgb(107, 114, 128);
            _gripLabel.TextAlign = ContentAlignment.MiddleCenter;
            _gripLabel.Size = new Size(24, BAR_HEIGHT);
            _gripLabel.Location = new Point(2, 0);
            _gripLabel.Cursor = Cursors.SizeAll;
            _gripLabel.MouseDown += OnDragMouseDown;
            Controls.Add(_gripLabel);

            _folderBtn = CreateToolbarButton("选择文件夹", Color.FromArgb(38, 44, 58), Color.FromArgb(52, 60, 78));
            _folderBtn.Size = new Size(124, 28);
            _folderBtn.Location = new Point(28, 8);
            _folderBtn.TextAlign = ContentAlignment.MiddleLeft;
            _folderBtn.Padding = new Padding(4, 0, 4, 0);
            _folderBtn.Click += delegate { SelectSaveFolder(); };
            _folderBtn.MouseUp += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Right)
                {
                    OpenSaveFolder();
                }
            };
            Controls.Add(_folderBtn);

            _regionBtn = CreateToolbarButton("框选", Color.FromArgb(37, 99, 235), Color.FromArgb(59, 130, 246));
            _regionBtn.Size = new Size(56, 28);
            _regionBtn.Location = new Point(158, 8);
            _regionBtn.Click += delegate { TriggerRegionCapture(false); };
            Controls.Add(_regionBtn);

            _fullBtn = CreateToolbarButton("全屏", Color.FromArgb(5, 150, 105), Color.FromArgb(16, 185, 129));
            _fullBtn.Size = new Size(56, 28);
            _fullBtn.Location = new Point(220, 8);
            _fullBtn.Click += delegate { TriggerFullScreenCapture(false); };
            Controls.Add(_fullBtn);

            _countBtn = CreateToolbarButton("0 张", Color.FromArgb(31, 37, 48), Color.FromArgb(47, 55, 71));
            _countBtn.Size = new Size(54, 28);
            _countBtn.Location = new Point(282, 8);
            _countBtn.ForeColor = Color.FromArgb(147, 197, 253);
            _countBtn.Click += delegate { OpenSaveFolder(); };
            Controls.Add(_countBtn);

            _settingsBtn = CreateIconButton("⚙", 342);
            _settingsBtn.Click += delegate { OpenSettings(); };
            Controls.Add(_settingsBtn);

            _compactBtn = CreateIconButton("◂", 368);
            _compactBtn.Click += delegate { ToggleCompactMode(); };
            Controls.Add(_compactBtn);

            _trayBtn = CreateIconButton("—", 394);
            _trayBtn.Click += delegate { HideToTray(); };
            Controls.Add(_trayBtn);

            _closeBtn = CreateIconButton("×", 418);
            _closeBtn.FlatAppearance.MouseOverBackColor = Color.FromArgb(185, 28, 28);
            _closeBtn.Click += delegate { ExitApplication(); };
            Controls.Add(_closeBtn);

            MouseDown += OnDragMouseDown;
        }

        private Button CreateToolbarButton(string text, Color normalBg, Color hoverBg)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold);
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = hoverBg;
            btn.FlatAppearance.MouseDownBackColor = normalBg;
            btn.BackColor = normalBg;
            btn.ForeColor = Color.White;
            btn.Cursor = Cursors.Hand;
            btn.TabStop = false;
            return btn;
        }

        private Button CreateIconButton(string symbol, int x)
        {
            Button btn = new Button();
            btn.Text = symbol;
            btn.Font = new Font("Segoe UI Symbol", 9.5f, FontStyle.Regular);
            btn.Size = new Size(24, 28);
            btn.Location = new Point(x, 8);
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(55, 65, 81);
            btn.BackColor = Color.Transparent;
            btn.ForeColor = Color.FromArgb(180, 188, 200);
            btn.Cursor = Cursors.Hand;
            btn.TabStop = false;
            return btn;
        }

        private void BuildTrayIcon()
        {
            ContextMenu menu = new ContextMenu();

            _trayFullItem = new MenuItem("全屏截图", delegate { TriggerFullScreenCapture(true); });
            _trayRegionItem = new MenuItem("框选截图", delegate { TriggerRegionCapture(true); });
            _trayFolderItem = new MenuItem("切换保存文件夹...", delegate { SelectSaveFolder(); });
            MenuItem openFolderItem = new MenuItem("打开保存文件夹", delegate { OpenSaveFolder(); });
            MenuItem toggleBarItem = new MenuItem("显示 / 隐藏悬浮工具条", delegate { ToggleToolbarVisibility(); });
            MenuItem settingsItem = new MenuItem("设置...", delegate { OpenSettings(); });
            MenuItem exitItem = new MenuItem("退出 QuickSnap", delegate { ExitApplication(); });

            menu.MenuItems.Add(_trayFullItem);
            menu.MenuItems.Add(_trayRegionItem);
            menu.MenuItems.Add("-");
            menu.MenuItems.Add(_trayFolderItem);
            menu.MenuItems.Add(openFolderItem);
            menu.MenuItems.Add("-");
            menu.MenuItems.Add(toggleBarItem);
            menu.MenuItems.Add(settingsItem);
            menu.MenuItems.Add("-");
            menu.MenuItems.Add(exitItem);

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = _appIcon;
            _trayIcon.Text = "QuickSnap 快速截图工具";
            _trayIcon.ContextMenu = menu;
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate { ToggleToolbarVisibility(); };
        }

        private void PositionInitialLocation()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            if (_config.ToolbarX >= 0 && _config.ToolbarY >= 0)
            {
                Rectangle virtualRect = SystemInformation.VirtualScreen;
                int x = Math.Max(virtualRect.Left, Math.Min(_config.ToolbarX, virtualRect.Right - Width));
                int y = Math.Max(virtualRect.Top, Math.Min(_config.ToolbarY, virtualRect.Bottom - Height));
                Location = new Point(x, y);
            }
            else
            {
                Location = new Point(work.Right - Width - 24, work.Top + 20);
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            RegisterAllHotkeys(false);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ApplyRoundedRegion();
            EnsureFolderExistsSilently();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ApplyRoundedRegion();
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            if (Visible && WindowState == FormWindowState.Normal)
            {
                _config.ToolbarX = Left;
                _config.ToolbarY = Top;
            }
        }

        private void ApplyRoundedRegion()
        {
            using (GraphicsPath path = IconFactory.CreateRoundedRect(new Rectangle(0, 0, Width, Height), 10))
            {
                Region oldRegion = Region;
                Region = new Region(path);
                if (oldRegion != null)
                {
                    oldRegion.Dispose();
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = IconFactory.CreateRoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), 10))
            using (Pen borderPen = new Pen(Color.FromArgb(60, 70, 88), 1.5f))
            {
                e.Graphics.DrawPath(borderPen, path);
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == HOTKEY_ID_FULLSCREEN)
                {
                    TriggerFullScreenCapture(true);
                }
                else if (id == HOTKEY_ID_REGION)
                {
                    TriggerRegionCapture(true);
                }
                return;
            }

            base.WndProc(ref m);
        }

        private void RegisterAllHotkeys(bool notifyOnFailure)
        {
            UnregisterAllHotkeys();

            bool fullOk = NativeMethods.RegisterHotKey(
                Handle,
                HOTKEY_ID_FULLSCREEN,
                _config.FullScreenModifiers | NativeMethods.MOD_NOREPEAT,
                (uint)_config.FullScreenKey);

            bool regionOk = NativeMethods.RegisterHotKey(
                Handle,
                HOTKEY_ID_REGION,
                _config.RegionModifiers | NativeMethods.MOD_NOREPEAT,
                (uint)_config.RegionKey);

            if ((!fullOk || !regionOk) && (notifyOnFailure || _config.ShowToast))
            {
                string failed = !fullOk && !regionOk
                    ? "全屏与框选快捷键已被其他软件占用"
                    : (!fullOk ? "全屏快捷键已被占用" : "框选快捷键已被占用");
                ToastForm.ShowMessage(failed, "请点击 ⚙ 修改全局快捷键", true);
            }
        }

        private void UnregisterAllHotkeys()
        {
            if (IsHandleCreated)
            {
                NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_FULLSCREEN);
                NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_REGION);
            }
        }

        private void OnDragMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                NativeMethods.ReleaseCapture();
                NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, new IntPtr(NativeMethods.HTCAPTION), IntPtr.Zero);
                _config.Save();
            }
        }

        private void ToggleCompactMode()
        {
            _isCompact = !_isCompact;
            if (_isCompact)
            {
                _folderBtn.Visible = false;
                _countBtn.Visible = false;
                _settingsBtn.Visible = false;
                _trayBtn.Visible = false;

                _regionBtn.Location = new Point(28, 8);
                _fullBtn.Location = new Point(90, 8);
                _compactBtn.Location = new Point(154, 8);
                _compactBtn.Text = "▸";
                _closeBtn.Location = new Point(182, 8);
                Width = COMPACT_WIDTH;
            }
            else
            {
                _folderBtn.Visible = true;
                _countBtn.Visible = true;
                _settingsBtn.Visible = true;
                _trayBtn.Visible = true;

                _regionBtn.Location = new Point(158, 8);
                _fullBtn.Location = new Point(220, 8);
                _compactBtn.Location = new Point(368, 8);
                _compactBtn.Text = "◂";
                _closeBtn.Location = new Point(418, 8);
                Width = EXPANDED_WIDTH;
            }

            RefreshLabels();
            Invalidate();
        }

        private void RefreshLabels()
        {
            string folderDisplay = GetFolderShortName(_config.SaveFolder);
            _folderBtn.Text = "📁 " + folderDisplay;
            _countBtn.Text = string.Format("{0} 张", _sessionCount);

            string fullHot = AppConfig.FormatHotkey(_config.FullScreenModifiers, _config.FullScreenKey);
            string regionHot = AppConfig.FormatHotkey(_config.RegionModifiers, _config.RegionKey);

            _toolTip.SetToolTip(_folderBtn, "保存目录: " + _config.SaveFolder + "\n左键切换文件夹 · 右键在资源管理器打开");
            _toolTip.SetToolTip(_regionBtn, "鼠标框选区域截图 (" + regionHot + ")");
            _toolTip.SetToolTip(_fullBtn, "一键全屏静默截图 (" + fullHot + ")");
            _toolTip.SetToolTip(_countBtn, "本次已保存 " + _sessionCount + " 张 · 点击打开保存文件夹");
            _toolTip.SetToolTip(_settingsBtn, "打开设置（快捷键 / 格式 / 命名规则）");
            _toolTip.SetToolTip(_compactBtn, _isCompact ? "展开完整工具条" : "收起为迷你按钮");
            _toolTip.SetToolTip(_trayBtn, "隐藏到系统托盘（快捷键继续生效）");
            _toolTip.SetToolTip(_closeBtn, "退出 QuickSnap");

            _trayFullItem.Text = string.Format("全屏截图 ({0})", fullHot);
            _trayRegionItem.Text = string.Format("框选截图 ({0})", regionHot);
            _trayFolderItem.Text = string.Format("切换目录 ({0})...", folderDisplay);
        }

        private static string GetFolderShortName(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return "选择文件夹";
            }

            string trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string name = Path.GetFileName(trimmed);
            if (string.IsNullOrEmpty(name))
            {
                name = trimmed;
            }
            if (name.Length > 10)
            {
                return name.Substring(0, 9) + "…";
            }
            return name;
        }

        private void EnsureFolderExistsSilently()
        {
            try
            {
                if (!string.IsNullOrEmpty(_config.SaveFolder) && !Directory.Exists(_config.SaveFolder))
                {
                    Directory.CreateDirectory(_config.SaveFolder);
                }
            }
            catch
            {
            }
        }

        private void SelectSaveFolder()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "选择截图保存文件夹（之后所有截屏都将直接存入此目录）";
                dialog.ShowNewFolderButton = true;
                if (!string.IsNullOrEmpty(_config.SaveFolder) && Directory.Exists(_config.SaveFolder))
                {
                    dialog.SelectedPath = _config.SaveFolder;
                }

                if (dialog.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(dialog.SelectedPath))
                {
                    _config.SaveFolder = dialog.SelectedPath;
                    _config.Save();
                    RefreshLabels();
                    if (_config.ShowToast)
                    {
                        ToastForm.ShowMessage("已切换保存目录", _config.SaveFolder, false);
                    }
                }
            }
        }

        private void OpenSaveFolder()
        {
            try
            {
                EnsureFolderExistsSilently();
                Process.Start("explorer.exe", "\"" + _config.SaveFolder + "\"");
            }
            catch (Exception ex)
            {
                ToastForm.ShowMessage("无法打开文件夹", ex.Message, true);
            }
        }

        private void TriggerFullScreenCapture(bool fromHotkey)
        {
            if (_isCapturing)
            {
                return;
            }

            _isCapturing = true;
            bool wasVisible = Visible;

            try
            {
                if (wasVisible)
                {
                    NativeMethods.ShowWindow(Handle, NativeMethods.SW_HIDE);
                    Application.DoEvents();
                    Thread.Sleep(fromHotkey ? 80 : 120);
                }

                using (Bitmap bmp = ScreenCapturer.CaptureFullScreen(_config.CaptureAllMonitors))
                {
                    CaptureResult saved = ScreenCapturer.SaveBitmap(bmp, _config);
                    OnCaptureSaved(saved);
                }
            }
            catch (Exception ex)
            {
                ToastForm.ShowMessage("全屏截图失败", ex.Message, true);
            }
            finally
            {
                if (wasVisible && !IsDisposed)
                {
                    NativeMethods.ShowWindow(Handle, NativeMethods.SW_SHOWNOACTIVATE);
                }
                _isCapturing = false;
            }
        }

        private void TriggerRegionCapture(bool fromHotkey)
        {
            if (_isCapturing)
            {
                return;
            }

            _isCapturing = true;
            bool wasVisible = Visible;

            try
            {
                if (wasVisible)
                {
                    NativeMethods.ShowWindow(Handle, NativeMethods.SW_HIDE);
                    Application.DoEvents();
                    Thread.Sleep(fromHotkey ? 80 : 120);
                }

                Rectangle virtualBounds = SystemInformation.VirtualScreen;
                using (Bitmap desktop = ScreenCapturer.CaptureVirtualDesktop())
                using (RegionOverlayForm overlay = new RegionOverlayForm(desktop, virtualBounds))
                {
                    if (overlay.ShowDialog() == DialogResult.OK && overlay.CapturedRegion != null)
                    {
                        using (Bitmap cropped = overlay.CapturedRegion)
                        {
                            CaptureResult saved = ScreenCapturer.SaveBitmap(cropped, _config);
                            OnCaptureSaved(saved);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ToastForm.ShowMessage("框选截图失败", ex.Message, true);
            }
            finally
            {
                if (wasVisible && !IsDisposed)
                {
                    NativeMethods.ShowWindow(Handle, NativeMethods.SW_SHOWNOACTIVATE);
                }
                _isCapturing = false;
            }
        }

        private void OnCaptureSaved(CaptureResult saved)
        {
            _sessionCount++;
            RefreshLabels();

            if (_config.ShowToast)
            {
                string title = string.Format("✓ 已保存 ({0}×{1})", saved.Width, saved.Height);
                string detail = string.Format("{0}  →  {1}", saved.FileName, GetFolderShortName(_config.SaveFolder));
                ToastForm.ShowMessage(title, detail, false);
            }
        }

        private void OpenSettings()
        {
            UnregisterAllHotkeys();
            try
            {
                using (SettingsForm form = new SettingsForm(_config))
                {
                    if (form.ShowDialog(this) == DialogResult.OK)
                    {
                        _config = form.ResultConfig;
                        _config.Save();
                        RefreshLabels();
                    }
                }
            }
            finally
            {
                RegisterAllHotkeys(true);
            }
        }

        private void HideToTray()
        {
            Hide();
            if (_config.ShowToast)
            {
                ToastForm.ShowMessage("QuickSnap 已最小化到托盘", "全局快捷键继续生效，双击托盘图标可恢复悬浮条", false);
            }
        }

        private void ToggleToolbarVisibility()
        {
            if (Visible)
            {
                Hide();
            }
            else
            {
                Show();
                TopMost = true;
                BringToFront();
            }
        }

        private void ExitApplication()
        {
            _forceExit = true;
            _config.Save();
            UnregisterAllHotkeys();
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
            }
            Close();
            Application.Exit();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_forceExit && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }

            _config.Save();
            UnregisterAllHotkeys();
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_trayIcon != null) _trayIcon.Dispose();
                if (_toolTip != null) _toolTip.Dispose();
                if (_appIcon != null) _appIcon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
