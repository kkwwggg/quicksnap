using System;
using System.Collections.Generic;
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
        private enum DockEdge
        {
            None,
            Top,
            Left,
            Right
        }

        private const int HOTKEY_ID_FULLSCREEN = 1001;
        private const int HOTKEY_ID_REGION = 1002;
        private const int HOTKEY_ID_REPEAT_REGION = 1003;
        private const int HOTKEY_ID_ACTIVE_WINDOW = 1004;
        private const int HOTKEY_ID_UNDO = 1005;

        private const int EXPANDED_WIDTH = 594;
        private const int COMPACT_WIDTH = 256;
        private const int BAR_HEIGHT = 44;
        private const int DOCK_STRIP_THICKNESS = 7;

        private AppConfig _config;
        private readonly bool _startHiddenInTray;
        private readonly Stack<string> _savedHistory;

        private Icon _appIcon;
        private NotifyIcon _trayIcon;
        private ToolTip _toolTip;
        private System.Windows.Forms.Timer _dockTimer;
        private int _topMostTickCounter;

        private int _sessionCount;
        private bool _isCompact;
        private bool _isCapturing;
        private bool _pauseTopMostGuard;
        private bool _forceExit;
        private bool _initialHideDone;

        private DockEdge _dockEdge;
        private bool _isDockedHidden;
        private Point _undockedLocation;
        private Size _undockedSize;
        private int _mouseLeaveTicks;

        private Label _gripLabel;
        private Button _folderBtn;
        private Button _recentBtn;
        private Button _regionBtn;
        private Button _fullBtn;
        private Button _windowBtn;
        private Button _moreBtn;
        private Button _undoBtn;
        private Button _countBtn;
        private Button _pinBtn;
        private Button _settingsBtn;
        private Button _compactBtn;
        private Button _trayBtn;
        private Button _closeBtn;

        private MenuItem _trayFullItem;
        private MenuItem _trayRegionItem;
        private MenuItem _trayRepeatItem;
        private MenuItem _trayWindowItem;
        private MenuItem _trayCopyLastItem;
        private MenuItem _trayUndoItem;
        private MenuItem _trayPinItem;
        private MenuItem _trayRecentMenu;

        public FloatingToolbarForm(AppConfig config, bool startHiddenInTray)
        {
            _config = config;
            _startHiddenInTray = startHiddenInTray;
            _savedHistory = new Stack<string>();
            _appIcon = IconFactory.CreateAppIcon();
            _dockEdge = DockEdge.None;

            FormBorderStyle = FormBorderStyle.None;
            TopMost = _config.PinAlwaysOnTop;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(24, 28, 36);
            ForeColor = Color.White;
            Icon = _appIcon;
            Text = "QuickSnap 快截";
            Size = new Size(EXPANDED_WIDTH, BAR_HEIGHT);
            Opacity = _config.ToolbarOpacityPercent / 100.0;

            _toolTip = new ToolTip();
            _toolTip.InitialDelay = 250;
            _toolTip.AutoPopDelay = 9000;

            BuildControls();
            BuildTrayIcon();
            PositionInitialLocation();
            RefreshLabels();

            _dockTimer = new System.Windows.Forms.Timer();
            _dockTimer.Interval = 120;
            _dockTimer.Tick += OnMaintenanceTimerTick;
            _dockTimer.Start();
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
            _gripLabel.Size = new Size(22, BAR_HEIGHT);
            _gripLabel.Location = new Point(2, 0);
            _gripLabel.Cursor = Cursors.SizeAll;
            _gripLabel.MouseDown += OnDragMouseDown;
            Controls.Add(_gripLabel);

            _folderBtn = CreateToolbarButton("选择文件夹", Color.FromArgb(38, 44, 58), Color.FromArgb(52, 60, 78));
            _folderBtn.Size = new Size(116, 28);
            _folderBtn.Location = new Point(26, 8);
            _folderBtn.TextAlign = ContentAlignment.MiddleLeft;
            _folderBtn.Padding = new Padding(4, 0, 2, 0);
            _folderBtn.Click += delegate { SelectSaveFolder(); };
            _folderBtn.MouseUp += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Right)
                {
                    ShowRecentFoldersMenu(_folderBtn);
                }
            };
            Controls.Add(_folderBtn);

            _recentBtn = CreateToolbarButton("▾", Color.FromArgb(38, 44, 58), Color.FromArgb(52, 60, 78));
            _recentBtn.Size = new Size(20, 28);
            _recentBtn.Location = new Point(143, 8);
            _recentBtn.Click += delegate { ShowRecentFoldersMenu(_folderBtn); };
            Controls.Add(_recentBtn);

            _regionBtn = CreateToolbarButton("框选", Color.FromArgb(37, 99, 235), Color.FromArgb(59, 130, 246));
            _regionBtn.Size = new Size(50, 28);
            _regionBtn.Location = new Point(168, 8);
            _regionBtn.Click += delegate { TriggerRegionCapture(false); };
            Controls.Add(_regionBtn);

            _fullBtn = CreateToolbarButton("全屏", Color.FromArgb(5, 150, 105), Color.FromArgb(16, 185, 129));
            _fullBtn.Size = new Size(50, 28);
            _fullBtn.Location = new Point(223, 8);
            _fullBtn.Click += delegate { TriggerFullScreenCapture(false); };
            Controls.Add(_fullBtn);

            _windowBtn = CreateToolbarButton("窗口", Color.FromArgb(79, 70, 229), Color.FromArgb(99, 102, 241));
            _windowBtn.Size = new Size(50, 28);
            _windowBtn.Location = new Point(278, 8);
            _windowBtn.Click += delegate { TriggerActiveWindowCapture(false); };
            Controls.Add(_windowBtn);

            _moreBtn = CreateIconButton("⋯", 332);
            _moreBtn.Click += delegate { ShowMoreActionsMenu(_moreBtn); };
            Controls.Add(_moreBtn);

            _undoBtn = CreateIconButton("↶", 358);
            _undoBtn.Click += delegate { UndoLastCapture(); };
            Controls.Add(_undoBtn);

            _countBtn = CreateToolbarButton("0 张", Color.FromArgb(31, 37, 48), Color.FromArgb(47, 55, 71));
            _countBtn.Size = new Size(52, 28);
            _countBtn.Location = new Point(386, 8);
            _countBtn.ForeColor = Color.FromArgb(147, 197, 253);
            _countBtn.Click += delegate { OpenSaveFolder(); };
            Controls.Add(_countBtn);

            _pinBtn = CreateIconButton("📌", 444);
            _pinBtn.Width = 28;
            _pinBtn.Click += delegate { TogglePinAlwaysOnTop(); };
            Controls.Add(_pinBtn);

            _settingsBtn = CreateIconButton("⚙", 476);
            _settingsBtn.Click += delegate { OpenSettings(); };
            Controls.Add(_settingsBtn);

            _compactBtn = CreateIconButton("◂", 502);
            _compactBtn.Click += delegate { ToggleCompactMode(); };
            Controls.Add(_compactBtn);

            _trayBtn = CreateIconButton("—", 528);
            _trayBtn.Click += delegate { HideToTray(); };
            Controls.Add(_trayBtn);

            _closeBtn = CreateIconButton("×", 554);
            _closeBtn.FlatAppearance.MouseOverBackColor = Color.FromArgb(185, 28, 28);
            _closeBtn.Click += delegate { ExitApplication(); };
            Controls.Add(_closeBtn);

            MouseDown += OnDragMouseDown;
        }

        private Button CreateToolbarButton(string text, Color normalBg, Color hoverBg)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Font = new Font("Microsoft YaHei UI", 8.4f, FontStyle.Bold);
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
            _trayRepeatItem = new MenuItem("重复上次选区", delegate { TriggerRepeatRegionCapture(true); });
            _trayWindowItem = new MenuItem("活动窗口截图", delegate { TriggerActiveWindowCapture(true); });
            _trayCopyLastItem = new MenuItem("重新复制上一张到剪贴板", delegate { CopyLastCaptureToClipboard(); });
            _trayUndoItem = new MenuItem("撤回上一张截图（移入回收站）", delegate { UndoLastCapture(); });

            MenuItem delayMenu = new MenuItem("延时截图");
            delayMenu.MenuItems.Add(new MenuItem("3 秒后全屏截图", delegate { StartDelayedCapture(3, "全屏截图", delegate { TriggerFullScreenCapture(true); }); }));
            delayMenu.MenuItems.Add(new MenuItem("3 秒后框选截图", delegate { StartDelayedCapture(3, "框选截图", delegate { TriggerRegionCapture(true); }); }));
            delayMenu.MenuItems.Add(new MenuItem("3 秒后活动窗口截图", delegate { StartDelayedCapture(3, "窗口截图", delegate { TriggerActiveWindowCapture(true); }); }));
            delayMenu.MenuItems.Add("-");
            delayMenu.MenuItems.Add(new MenuItem("5 秒后全屏截图", delegate { StartDelayedCapture(5, "全屏截图", delegate { TriggerFullScreenCapture(true); }); }));
            delayMenu.MenuItems.Add(new MenuItem("5 秒后框选截图", delegate { StartDelayedCapture(5, "框选截图", delegate { TriggerRegionCapture(true); }); }));

            _trayPinItem = new MenuItem("固定在最前面（始终置顶）", delegate { TogglePinAlwaysOnTop(); });
            _trayRecentMenu = new MenuItem("快速切换最近文件夹");
            MenuItem pickFolderItem = new MenuItem("选择新保存文件夹...", delegate { SelectSaveFolder(); });
            MenuItem openFolderItem = new MenuItem("打开保存文件夹", delegate { OpenSaveFolder(); });
            MenuItem desktopShortcutItem = new MenuItem("在桌面创建快捷方式", delegate { CreateDesktopShortcutFromUi(); });
            MenuItem toggleBarItem = new MenuItem("显示 / 隐藏悬浮工具条", delegate { ToggleToolbarVisibility(); });
            MenuItem settingsItem = new MenuItem("设置...", delegate { OpenSettings(); });
            MenuItem exitItem = new MenuItem("退出 QuickSnap", delegate { ExitApplication(); });

            menu.MenuItems.Add(_trayFullItem);
            menu.MenuItems.Add(_trayRegionItem);
            menu.MenuItems.Add(_trayRepeatItem);
            menu.MenuItems.Add(_trayWindowItem);
            menu.MenuItems.Add(delayMenu);
            menu.MenuItems.Add(_trayCopyLastItem);
            menu.MenuItems.Add(_trayUndoItem);
            menu.MenuItems.Add("-");
            menu.MenuItems.Add(_trayPinItem);
            menu.MenuItems.Add(pickFolderItem);
            menu.MenuItems.Add(_trayRecentMenu);
            menu.MenuItems.Add(openFolderItem);
            menu.MenuItems.Add(desktopShortcutItem);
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

        private void ShowRecentFoldersMenu(Control anchor)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.BackColor = Color.FromArgb(30, 35, 46);
            menu.ForeColor = Color.White;
            menu.ShowImageMargin = false;
            menu.Closed += delegate { _pauseTopMostGuard = false; };

            ToolStripMenuItem openItem = new ToolStripMenuItem("📂 打开当前文件夹");
            openItem.ForeColor = Color.White;
            openItem.Click += delegate { OpenSaveFolder(); };
            menu.Items.Add(openItem);

            ToolStripMenuItem pickItem = new ToolStripMenuItem("📁 选择其他文件夹...");
            pickItem.ForeColor = Color.White;
            pickItem.Click += delegate { SelectSaveFolder(); };
            menu.Items.Add(pickItem);

            ToolStripMenuItem dateItem = new ToolStripMenuItem(_config.UseDateSubfolder ? "✓ 按日期自动建子目录" : "   按日期自动建子目录");
            dateItem.ForeColor = Color.FromArgb(147, 197, 253);
            dateItem.Click += delegate
            {
                _config.UseDateSubfolder = !_config.UseDateSubfolder;
                _config.Save();
                RefreshLabels();
                if (_config.ShowToast)
                {
                    ToastForm.ShowMessage(
                        _config.UseDateSubfolder ? "已开启按日期子目录归档" : "已关闭按日期子目录",
                        ScreenCapturer.GetEffectiveSaveFolder(_config),
                        false);
                }
            };
            menu.Items.Add(dateItem);

            if (_config.RecentFolders.Count > 0)
            {
                menu.Items.Add(new ToolStripSeparator());
                for (int i = 0; i < _config.RecentFolders.Count; i++)
                {
                    string folderPath = _config.RecentFolders[i];
                    bool isCurrent = string.Equals(folderPath, _config.SaveFolder, StringComparison.OrdinalIgnoreCase);
                    string label = (isCurrent ? "● " : "   ") + GetFolderShortName(folderPath) + "  (" + ShortenFullPath(folderPath) + ")";
                    ToolStripMenuItem item = new ToolStripMenuItem(label);
                    item.ForeColor = isCurrent ? Color.FromArgb(52, 211, 153) : Color.FromArgb(229, 231, 235);
                    item.Click += delegate
                    {
                        SwitchSaveFolder(folderPath);
                    };
                    menu.Items.Add(item);
                }
            }

            _pauseTopMostGuard = true;
            menu.Show(anchor, new Point(0, anchor.Height + 4));
        }

        private void ShowMoreActionsMenu(Control anchor)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.BackColor = Color.FromArgb(30, 35, 46);
            menu.ForeColor = Color.White;
            menu.ShowImageMargin = false;
            menu.Closed += delegate { _pauseTopMostGuard = false; };

            string repeatHot = AppConfig.FormatHotkey(_config.RepeatRegionModifiers, _config.RepeatRegionKey);
            ToolStripMenuItem repeatItem = new ToolStripMenuItem("🔁 重复上次选区连拍  (" + repeatHot + ")");
            repeatItem.ForeColor = Color.White;
            repeatItem.Click += delegate { TriggerRepeatRegionCapture(false); };
            menu.Items.Add(repeatItem);

            ToolStripMenuItem copyLastItem = new ToolStripMenuItem("📋 重新复制上一张截图（直接 Ctrl+V 粘贴）");
            copyLastItem.ForeColor = Color.White;
            copyLastItem.Enabled = _savedHistory.Count > 0;
            copyLastItem.Click += delegate { CopyLastCaptureToClipboard(); };
            menu.Items.Add(copyLastItem);

            menu.Items.Add(new ToolStripSeparator());

            int sec = _config.DelaySeconds;
            ToolStripMenuItem delayFull = new ToolStripMenuItem(string.Format("⏱ 延时 {0} 秒 · 全屏截图", sec));
            delayFull.ForeColor = Color.White;
            delayFull.Click += delegate { StartDelayedCapture(sec, "全屏截图", delegate { TriggerFullScreenCapture(true); }); };
            menu.Items.Add(delayFull);

            ToolStripMenuItem delayRegion = new ToolStripMenuItem(string.Format("⏱ 延时 {0} 秒 · 框选截图", sec));
            delayRegion.ForeColor = Color.White;
            delayRegion.Click += delegate { StartDelayedCapture(sec, "框选截图", delegate { TriggerRegionCapture(true); }); };
            menu.Items.Add(delayRegion);

            ToolStripMenuItem delayWindow = new ToolStripMenuItem(string.Format("⏱ 延时 {0} 秒 · 活动窗口", sec));
            delayWindow.ForeColor = Color.White;
            delayWindow.Click += delegate { StartDelayedCapture(sec, "窗口截图", delegate { TriggerActiveWindowCapture(true); }); };
            menu.Items.Add(delayWindow);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem annotateToggle = new ToolStripMenuItem(
                _config.EnableAnnotationMode
                    ? "✓ 框选后进入微调/标注模式"
                    : "   框选后进入微调/标注模式");
            annotateToggle.ForeColor = Color.FromArgb(147, 197, 253);
            annotateToggle.Click += delegate
            {
                _config.EnableAnnotationMode = !_config.EnableAnnotationMode;
                _config.Save();
                RefreshLabels();
                if (_config.ShowToast)
                {
                    ToastForm.ShowMessage(
                        _config.EnableAnnotationMode ? "已开启框选微调/标注模式" : "已切回极速松手即存模式",
                        _config.EnableAnnotationMode ? "框选松开后可调四边、画框、箭头、马赛克与文字" : "框选松开即保存（按住 Shift 松开可临时标注）",
                        false);
                }
            };
            menu.Items.Add(annotateToggle);

            ToolStripMenuItem shortcutItem = new ToolStripMenuItem("🖥️ 在桌面创建快捷方式");
            shortcutItem.ForeColor = Color.FromArgb(209, 213, 219);
            shortcutItem.Click += delegate { CreateDesktopShortcutFromUi(); };
            menu.Items.Add(shortcutItem);

            _pauseTopMostGuard = true;
            menu.Show(anchor, new Point(0, anchor.Height + 4));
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
            _undockedLocation = Location;
            _undockedSize = Size;
            DetectDockEdge();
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

            if (_startHiddenInTray && !_initialHideDone)
            {
                _initialHideDone = true;
                Hide();
                return;
            }

            ApplyTopMostState();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ApplyRoundedRegion();
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            if (Visible && !_isDockedHidden && WindowState == FormWindowState.Normal)
            {
                _config.ToolbarX = Left;
                _config.ToolbarY = Top;
            }
        }

        private void ApplyTopMostState()
        {
            TopMost = _config.PinAlwaysOnTop;
            if (IsHandleCreated && Visible)
            {
                NativeMethods.EnforceTopMost(Handle, _config.PinAlwaysOnTop);
            }
        }

        private void TogglePinAlwaysOnTop()
        {
            _config.PinAlwaysOnTop = !_config.PinAlwaysOnTop;
            _config.Save();
            ApplyTopMostState();
            RefreshLabels();

            if (_config.ShowToast)
            {
                ToastForm.ShowMessage(
                    _config.PinAlwaysOnTop ? "📌 已固定置顶" : "已取消固定置顶",
                    _config.PinAlwaysOnTop ? "不管点击哪个窗口，悬浮条都会保持在最前面" : "悬浮条可被其他窗口覆盖，随时可再点 📌 固定",
                    false);
            }
        }

        private void ApplyRoundedRegion()
        {
            int radius = _isDockedHidden ? 3 : 10;
            using (GraphicsPath path = IconFactory.CreateRoundedRect(new Rectangle(0, 0, Width, Height), radius))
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

            if (_isDockedHidden)
            {
                using (SolidBrush stripBrush = new SolidBrush(Color.FromArgb(59, 130, 246)))
                {
                    e.Graphics.FillRectangle(stripBrush, ClientRectangle);
                }
                return;
            }

            using (GraphicsPath path = IconFactory.CreateRoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), 10))
            using (Pen borderPen = new Pen(_config.PinAlwaysOnTop ? Color.FromArgb(59, 130, 246) : Color.FromArgb(60, 70, 88), 1.5f))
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
                else if (id == HOTKEY_ID_REPEAT_REGION)
                {
                    TriggerRepeatRegionCapture(true);
                }
                else if (id == HOTKEY_ID_ACTIVE_WINDOW)
                {
                    TriggerActiveWindowCapture(true);
                }
                else if (id == HOTKEY_ID_UNDO)
                {
                    UndoLastCapture();
                }
                return;
            }

            base.WndProc(ref m);
        }

        private void RegisterAllHotkeys(bool notifyOnFailure)
        {
            UnregisterAllHotkeys();

            List<string> failed = new List<string>();
            if (!RegisterOne(HOTKEY_ID_FULLSCREEN, _config.FullScreenModifiers, _config.FullScreenKey))
                failed.Add("全屏");
            if (!RegisterOne(HOTKEY_ID_REGION, _config.RegionModifiers, _config.RegionKey))
                failed.Add("框选");
            if (!RegisterOne(HOTKEY_ID_REPEAT_REGION, _config.RepeatRegionModifiers, _config.RepeatRegionKey))
                failed.Add("连拍");
            if (!RegisterOne(HOTKEY_ID_ACTIVE_WINDOW, _config.ActiveWindowModifiers, _config.ActiveWindowKey))
                failed.Add("活动窗口");
            if (!RegisterOne(HOTKEY_ID_UNDO, _config.UndoModifiers, _config.UndoKey))
                failed.Add("撤回");

            if (failed.Count > 0 && (notifyOnFailure || _config.ShowToast))
            {
                ToastForm.ShowMessage(
                    "部分快捷键被其他软件占用: " + string.Join("、", failed.ToArray()),
                    "请点击 ⚙ 重新指定全局快捷键",
                    true);
            }
        }

        private bool RegisterOne(int id, uint mods, Keys key)
        {
            return NativeMethods.RegisterHotKey(Handle, id, mods | NativeMethods.MOD_NOREPEAT, (uint)key);
        }

        private void UnregisterAllHotkeys()
        {
            if (IsHandleCreated)
            {
                NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_FULLSCREEN);
                NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_REGION);
                NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_REPEAT_REGION);
                NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_ACTIVE_WINDOW);
                NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_UNDO);
            }
        }

        private void OnDragMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (_isDockedHidden)
                {
                    ExpandFromDock();
                }

                NativeMethods.ReleaseCapture();
                NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, new IntPtr(NativeMethods.HTCAPTION), IntPtr.Zero);
                _undockedLocation = Location;
                _undockedSize = Size;
                DetectDockEdge();
                _config.Save();
            }
        }

        private void DetectDockEdge()
        {
            if (!_config.AutoDockEdge)
            {
                _dockEdge = DockEdge.None;
                return;
            }

            Rectangle work = Screen.FromControl(this).WorkingArea;
            const int snapMargin = 14;

            if (Top <= work.Top + snapMargin)
            {
                _dockEdge = DockEdge.Top;
                Top = work.Top;
                _undockedLocation = Location;
            }
            else if (Left <= work.Left + snapMargin)
            {
                _dockEdge = DockEdge.Left;
                Left = work.Left;
                _undockedLocation = Location;
            }
            else if (Right >= work.Right - snapMargin)
            {
                _dockEdge = DockEdge.Right;
                Left = work.Right - Width;
                _undockedLocation = Location;
            }
            else
            {
                _dockEdge = DockEdge.None;
            }
        }

        private void OnMaintenanceTimerTick(object sender, EventArgs e)
        {
            if (!Visible || _isCapturing)
            {
                return;
            }

            // Re-assert Win32 HWND_TOPMOST periodically when pinned so clicking any app never buries the bar
            if (_config.PinAlwaysOnTop && !_pauseTopMostGuard)
            {
                _topMostTickCounter++;
                if (_topMostTickCounter >= 4)
                {
                    _topMostTickCounter = 0;
                    NativeMethods.EnforceTopMost(Handle, true);
                }
            }

            if (!_config.AutoDockEdge || _dockEdge == DockEdge.None)
            {
                return;
            }

            Point mouse = Cursor.Position;
            Rectangle hitArea = Bounds;
            hitArea.Inflate(8, 8);
            bool mouseNear = hitArea.Contains(mouse);

            if (_isDockedHidden)
            {
                if (mouseNear)
                {
                    ExpandFromDock();
                }
            }
            else
            {
                if (mouseNear || Control.MouseButtons != MouseButtons.None)
                {
                    _mouseLeaveTicks = 0;
                }
                else
                {
                    _mouseLeaveTicks++;
                    if (_mouseLeaveTicks >= 4)
                    {
                        CollapseToDock();
                    }
                }
            }
        }

        private void CollapseToDock()
        {
            if (_isDockedHidden || _dockEdge == DockEdge.None)
            {
                return;
            }

            _undockedLocation = Location;
            _undockedSize = Size;
            _isDockedHidden = true;

            SetChildControlsVisible(false);

            Rectangle work = Screen.FromControl(this).WorkingArea;
            if (_dockEdge == DockEdge.Top)
            {
                int stripW = Math.Min(120, _undockedSize.Width);
                int stripX = _undockedLocation.X + (_undockedSize.Width - stripW) / 2;
                Bounds = new Rectangle(stripX, work.Top, stripW, DOCK_STRIP_THICKNESS);
            }
            else if (_dockEdge == DockEdge.Left)
            {
                Bounds = new Rectangle(work.Left, _undockedLocation.Y, DOCK_STRIP_THICKNESS, Math.Max(64, _undockedSize.Height));
            }
            else if (_dockEdge == DockEdge.Right)
            {
                Bounds = new Rectangle(work.Right - DOCK_STRIP_THICKNESS, _undockedLocation.Y, DOCK_STRIP_THICKNESS, Math.Max(64, _undockedSize.Height));
            }

            Invalidate();
        }

        private void ExpandFromDock()
        {
            if (!_isDockedHidden)
            {
                return;
            }

            _isDockedHidden = false;
            _mouseLeaveTicks = 0;
            Bounds = new Rectangle(_undockedLocation, _undockedSize);
            ApplyLayoutForMode();
            Invalidate();
        }

        private void SetChildControlsVisible(bool visible)
        {
            for (int i = 0; i < Controls.Count; i++)
            {
                Controls[i].Visible = visible;
            }
        }

        private void ToggleCompactMode()
        {
            if (_isDockedHidden)
            {
                ExpandFromDock();
            }

            _isCompact = !_isCompact;
            ApplyLayoutForMode();
            _undockedSize = Size;
            DetectDockEdge();
            RefreshLabels();
            Invalidate();
        }

        private void ApplyLayoutForMode()
        {
            _gripLabel.Visible = true;
            _regionBtn.Visible = true;
            _fullBtn.Visible = true;
            _pinBtn.Visible = true;
            _compactBtn.Visible = true;
            _closeBtn.Visible = true;

            if (_isCompact)
            {
                _folderBtn.Visible = false;
                _recentBtn.Visible = false;
                _windowBtn.Visible = false;
                _moreBtn.Visible = false;
                _undoBtn.Visible = false;
                _countBtn.Visible = false;
                _settingsBtn.Visible = false;
                _trayBtn.Visible = false;

                _regionBtn.Location = new Point(26, 8);
                _fullBtn.Location = new Point(82, 8);
                _pinBtn.Location = new Point(138, 8);
                _compactBtn.Location = new Point(172, 8);
                _compactBtn.Text = "▸";
                _closeBtn.Location = new Point(202, 8);
                Size = new Size(COMPACT_WIDTH, BAR_HEIGHT);
            }
            else
            {
                _folderBtn.Visible = true;
                _recentBtn.Visible = true;
                _windowBtn.Visible = true;
                _moreBtn.Visible = true;
                _undoBtn.Visible = true;
                _countBtn.Visible = true;
                _settingsBtn.Visible = true;
                _trayBtn.Visible = true;

                _regionBtn.Location = new Point(168, 8);
                _fullBtn.Location = new Point(223, 8);
                _pinBtn.Location = new Point(444, 8);
                _compactBtn.Location = new Point(502, 8);
                _compactBtn.Text = "◂";
                _closeBtn.Location = new Point(554, 8);
                Size = new Size(EXPANDED_WIDTH, BAR_HEIGHT);
            }
        }

        private void RefreshLabels()
        {
            string folderDisplay = GetFolderShortName(_config.SaveFolder);
            _folderBtn.Text = "📁 " + folderDisplay;
            _countBtn.Text = string.Format("{0} 张", _sessionCount);
            _undoBtn.ForeColor = _savedHistory.Count > 0
                ? Color.FromArgb(251, 191, 36)
                : Color.FromArgb(95, 104, 120);

            if (_config.PinAlwaysOnTop)
            {
                _pinBtn.BackColor = Color.FromArgb(29, 78, 216);
                _pinBtn.ForeColor = Color.White;
            }
            else
            {
                _pinBtn.BackColor = Color.Transparent;
                _pinBtn.ForeColor = Color.FromArgb(130, 140, 155);
            }

            string fullHot = AppConfig.FormatHotkey(_config.FullScreenModifiers, _config.FullScreenKey);
            string regionHot = AppConfig.FormatHotkey(_config.RegionModifiers, _config.RegionKey);
            string repeatHot = AppConfig.FormatHotkey(_config.RepeatRegionModifiers, _config.RepeatRegionKey);
            string winHot = AppConfig.FormatHotkey(_config.ActiveWindowModifiers, _config.ActiveWindowKey);
            string undoHot = AppConfig.FormatHotkey(_config.UndoModifiers, _config.UndoKey);

            string dateNote = _config.UseDateSubfolder ? "（已启用按日期子目录）" : "";
            _toolTip.SetToolTip(_folderBtn, "保存目录: " + _config.SaveFolder + " " + dateNote + "\n左键选择文件夹 · 右键查看最近目录");
            _toolTip.SetToolTip(_recentBtn, "快速切换最近用过的文件夹 / 日期子目录");
            _toolTip.SetToolTip(_regionBtn, "鼠标框选区域截图 (" + regionHot + ") · 保存并自动复制可直接 Ctrl+V 粘贴");
            _toolTip.SetToolTip(_fullBtn, "一键全屏静默截图 (" + fullHot + ") · 保存并自动复制可直接 Ctrl+V 粘贴");
            _toolTip.SetToolTip(_windowBtn, "精准截取当前活动窗口 (" + winHot + ")");
            _toolTip.SetToolTip(_moreBtn, "更多：重复上次选区 (" + repeatHot + ")、延时截图、重新复制、创建桌面快捷方式");
            _toolTip.SetToolTip(_undoBtn, _savedHistory.Count > 0
                ? "撤回并删除上一张截图到回收站 (" + undoHot + ")"
                : "暂无可撤回的截图 (" + undoHot + ")");
            _toolTip.SetToolTip(_countBtn, "本次已保存 " + _sessionCount + " 张 · 点击打开保存目录");
            _toolTip.SetToolTip(_pinBtn, _config.PinAlwaysOnTop
                ? "📌 已固定置顶：点任何窗口都在最前（点击取消固定）"
                : "📌 未固定：点击固定在最前面（不管点哪个窗口都在）");
            _toolTip.SetToolTip(_settingsBtn, "打开设置（快捷键 / 格式 / 固定置顶 / 开机自启 / 桌面快捷方式）");
            _toolTip.SetToolTip(_compactBtn, _isCompact ? "展开完整工具条" : "收起为迷你按钮");
            _toolTip.SetToolTip(_trayBtn, "隐藏到系统托盘（快捷键继续生效）");
            _toolTip.SetToolTip(_closeBtn, "退出 QuickSnap");

            _trayFullItem.Text = string.Format("全屏截图 ({0})", fullHot);
            _trayRegionItem.Text = string.Format("框选截图 ({0})", regionHot);
            _trayRepeatItem.Text = string.Format("重复上次选区 ({0})", repeatHot);
            _trayWindowItem.Text = string.Format("活动窗口截图 ({0})", winHot);
            _trayCopyLastItem.Enabled = _savedHistory.Count > 0;
            _trayUndoItem.Text = string.Format("撤回上一张截图 ({0})", undoHot);
            _trayUndoItem.Enabled = _savedHistory.Count > 0;
            _trayPinItem.Checked = _config.PinAlwaysOnTop;

            RebuildTrayRecentFoldersMenu();
            Invalidate();
        }

        private void RebuildTrayRecentFoldersMenu()
        {
            _trayRecentMenu.MenuItems.Clear();
            for (int i = 0; i < _config.RecentFolders.Count; i++)
            {
                string folderPath = _config.RecentFolders[i];
                bool isCurrent = string.Equals(folderPath, _config.SaveFolder, StringComparison.OrdinalIgnoreCase);
                MenuItem item = new MenuItem((isCurrent ? "● " : "") + folderPath, delegate
                {
                    SwitchSaveFolder(folderPath);
                });
                _trayRecentMenu.MenuItems.Add(item);
            }
            if (_trayRecentMenu.MenuItems.Count == 0)
            {
                MenuItem empty = new MenuItem("（暂无历史目录）");
                empty.Enabled = false;
                _trayRecentMenu.MenuItems.Add(empty);
            }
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
            if (name.Length > 9)
            {
                return name.Substring(0, 8) + "…";
            }
            return name;
        }

        private static string ShortenFullPath(string path)
        {
            if (string.IsNullOrEmpty(path) || path.Length <= 34)
            {
                return path;
            }
            return path.Substring(0, 14) + "…" + path.Substring(path.Length - 18);
        }

        private void EnsureFolderExistsSilently()
        {
            try
            {
                string target = ScreenCapturer.GetEffectiveSaveFolder(_config);
                if (!Directory.Exists(target))
                {
                    Directory.CreateDirectory(target);
                }
            }
            catch
            {
            }
        }

        private void SwitchSaveFolder(string newFolder)
        {
            _config.SetSaveFolder(newFolder);
            _config.Save();
            RefreshLabels();
            if (_config.ShowToast)
            {
                ToastForm.ShowMessage("已切换保存目录", ScreenCapturer.GetEffectiveSaveFolder(_config), false);
            }
        }

        private void SelectSaveFolder()
        {
            _pauseTopMostGuard = true;
            try
            {
                string picked = FolderPickerHelper.PickFolder(this, _config.SaveFolder, "选择截图保存文件夹");
                if (!string.IsNullOrEmpty(picked))
                {
                    SwitchSaveFolder(picked);
                }
            }
            finally
            {
                _pauseTopMostGuard = false;
                ApplyTopMostState();
            }
        }

        private void OpenSaveFolder()
        {
            try
            {
                string folder = ScreenCapturer.GetEffectiveSaveFolder(_config);
                if (!Directory.Exists(folder))
                {
                    folder = _config.SaveFolder;
                    if (!Directory.Exists(folder))
                    {
                        Directory.CreateDirectory(folder);
                    }
                }
                Process.Start("explorer.exe", "\"" + folder + "\"");
            }
            catch (Exception ex)
            {
                ToastForm.ShowMessage("无法打开文件夹", ex.Message, true);
            }
        }

        private void CreateDesktopShortcutFromUi()
        {
            string shortcutPath;
            string error;
            if (DesktopShortcutHelper.CreateDesktopShortcut(out shortcutPath, out error))
            {
                ToastForm.ShowMessage("✓ 已在桌面创建快捷方式", Path.GetFileName(shortcutPath), false);
            }
            else
            {
                ToastForm.ShowMessage("创建桌面快捷方式失败", error, true);
            }
        }

        private void CopyLastCaptureToClipboard()
        {
            if (_savedHistory.Count == 0)
            {
                ToastForm.ShowMessage("暂无可复制的截图", "请先截图后再试", false);
                return;
            }

            string lastPath = _savedHistory.Peek();
            if (ScreenCapturer.CopyImageFileToClipboard(lastPath))
            {
                ToastForm.ShowMessage("📋 已复制到剪贴板", "可直接 Ctrl+V 粘贴发给微信/QQ/好友", false);
            }
            else
            {
                ToastForm.ShowMessage("复制失败", "上一张截图文件可能已被移动或删除", true);
            }
        }

        private void StartDelayedCapture(int seconds, string label, Action action)
        {
            if (_isCapturing)
            {
                return;
            }

            CountdownForm countdown = new CountdownForm(seconds, label, action);
            countdown.StartCountdown();
        }

        private void RestoreToolbarAfterCapture(bool wasVisible)
        {
            if (wasVisible && !IsDisposed)
            {
                NativeMethods.ShowWindow(Handle, NativeMethods.SW_SHOWNOACTIVATE);
                if (_config.PinAlwaysOnTop)
                {
                    NativeMethods.EnforceTopMost(Handle, true);
                }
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
                    OnCaptureSaved(saved, "全屏");
                }
            }
            catch (Exception ex)
            {
                ToastForm.ShowMessage("全屏截图失败", ex.Message, true);
            }
            finally
            {
                RestoreToolbarAfterCapture(wasVisible);
                _isCapturing = false;
            }
        }

        private void TriggerActiveWindowCapture(bool fromHotkey)
        {
            if (_isCapturing)
            {
                return;
            }

            _isCapturing = true;
            bool wasVisible = Visible;

            try
            {
                IntPtr targetHwnd = NativeMethods.FindActiveTargetWindow(Handle);
                if (targetHwnd == IntPtr.Zero)
                {
                    ToastForm.ShowMessage("未找到可截取的活动窗口", "请先点击一个应用窗口再试", true);
                    return;
                }

                if (wasVisible)
                {
                    NativeMethods.ShowWindow(Handle, NativeMethods.SW_HIDE);
                    Application.DoEvents();
                    Thread.Sleep(fromHotkey ? 80 : 120);
                }

                using (Bitmap bmp = ScreenCapturer.CaptureWindow(targetHwnd))
                {
                    CaptureResult saved = ScreenCapturer.SaveBitmap(bmp, _config);
                    OnCaptureSaved(saved, "窗口");
                }
            }
            catch (Exception ex)
            {
                ToastForm.ShowMessage("活动窗口截图失败", ex.Message, true);
            }
            finally
            {
                RestoreToolbarAfterCapture(wasVisible);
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
                using (RegionOverlayForm overlay = new RegionOverlayForm(desktop, virtualBounds, _config.EnableAnnotationMode))
                {
                    if (overlay.ShowDialog() == DialogResult.OK && overlay.CapturedRegion != null)
                    {
                        if (overlay.SelectedScreenBounds.Width >= 4 && overlay.SelectedScreenBounds.Height >= 4)
                        {
                            _config.LastRegion = overlay.SelectedScreenBounds;
                            _config.Save();
                        }

                        using (Bitmap cropped = overlay.CapturedRegion)
                        {
                            CaptureResult saved = ScreenCapturer.SaveBitmap(cropped, _config);
                            OnCaptureSaved(saved, "框选");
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
                RestoreToolbarAfterCapture(wasVisible);
                _isCapturing = false;
            }
        }

        private void TriggerRepeatRegionCapture(bool fromHotkey)
        {
            if (_isCapturing)
            {
                return;
            }

            if (_config.LastRegion.Width < 4 || _config.LastRegion.Height < 4)
            {
                if (_config.ShowToast)
                {
                    ToastForm.ShowMessage("尚无上次框选区域", "请先拖动框选一次，之后即可一键固定区域连拍", false);
                }
                TriggerRegionCapture(fromHotkey);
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

                using (Bitmap bmp = ScreenCapturer.CaptureBounds(_config.LastRegion))
                {
                    CaptureResult saved = ScreenCapturer.SaveBitmap(bmp, _config);
                    OnCaptureSaved(saved, "连拍");
                }
            }
            catch (Exception ex)
            {
                ToastForm.ShowMessage("固定区域连拍失败", ex.Message, true);
            }
            finally
            {
                RestoreToolbarAfterCapture(wasVisible);
                _isCapturing = false;
            }
        }

        private void UndoLastCapture()
        {
            while (_savedHistory.Count > 0)
            {
                string lastPath = _savedHistory.Pop();
                if (!File.Exists(lastPath))
                {
                    continue;
                }

                bool moved = NativeMethods.MoveFileToRecycleBin(lastPath);
                if (!moved)
                {
                    try
                    {
                        File.Delete(lastPath);
                        moved = true;
                    }
                    catch
                    {
                    }
                }

                if (moved)
                {
                    if (_sessionCount > 0) _sessionCount--;
                    RefreshLabels();
                    if (_config.ShowToast)
                    {
                        ToastForm.ShowMessage("↶ 已撤回上一张截图", "已移入回收站: " + Path.GetFileName(lastPath), false);
                    }
                }
                else
                {
                    ToastForm.ShowMessage("撤回失败", "文件可能正在被其他程序占用", true);
                }
                return;
            }

            RefreshLabels();
            if (_config.ShowToast)
            {
                ToastForm.ShowMessage("没有可撤回的截图", "当前会话暂无刚保存的截图记录", false);
            }
        }

        private void OnCaptureSaved(CaptureResult saved, string tag)
        {
            _sessionCount++;
            _savedHistory.Push(saved.FilePath);
            RefreshLabels();

            if (_config.ShowToast)
            {
                string pasteHint = saved.CopiedToClipboard ? " · 可 Ctrl+V 粘贴" : "";
                string title = string.Format("✓ {0}已保存 ({1}×{2}){3}", tag, saved.Width, saved.Height, pasteHint);
                string detail = string.Format("{0}  →  {1}", saved.FileName, GetFolderShortName(saved.FolderPath));
                ToastForm.ShowMessage(title, detail, false);
            }
        }

        private void OpenSettings()
        {
            if (_isDockedHidden)
            {
                ExpandFromDock();
            }

            _pauseTopMostGuard = true;
            UnregisterAllHotkeys();
            try
            {
                using (SettingsForm form = new SettingsForm(_config))
                {
                    if (form.ShowDialog(this) == DialogResult.OK)
                    {
                        _config = form.ResultConfig;
                        _config.Save();
                        Opacity = _config.ToolbarOpacityPercent / 100.0;
                        if (!_config.AutoDockEdge)
                        {
                            _dockEdge = DockEdge.None;
                        }
                        else
                        {
                            DetectDockEdge();
                        }
                        RefreshLabels();
                    }
                }
            }
            finally
            {
                _pauseTopMostGuard = false;
                ApplyTopMostState();
                RegisterAllHotkeys(true);
            }
        }

        private void HideToTray()
        {
            if (_isDockedHidden)
            {
                ExpandFromDock();
            }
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
                if (_isDockedHidden)
                {
                    ExpandFromDock();
                }
                Hide();
            }
            else
            {
                Show();
                ApplyTopMostState();
                BringToFront();
            }
        }

        private void ExitApplication()
        {
            _forceExit = true;
            if (_isDockedHidden)
            {
                ExpandFromDock();
            }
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

            if (_isDockedHidden)
            {
                ExpandFromDock();
            }
            _config.Save();
            UnregisterAllHotkeys();
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_dockTimer != null) _dockTimer.Dispose();
                if (_trayIcon != null) _trayIcon.Dispose();
                if (_toolTip != null) _toolTip.Dispose();
                if (_appIcon != null) _appIcon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
