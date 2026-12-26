using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuickSnap
{
    internal sealed class ToastForm : Form
    {
        private readonly Timer _lifeTimer;
        private readonly Timer _fadeTimer;
        private string _title;
        private string _subtitle;
        private Color _accentColor;

        private static ToastForm _activeToast;

        private ToastForm(string title, string subtitle, Color accentColor)
        {
            _title = title;
            _subtitle = subtitle;
            _accentColor = accentColor;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(24, 28, 36);
            Size = new Size(310, 62);
            Opacity = 0.95;

            Rectangle workArea = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(workArea.Right - Width - 18, workArea.Bottom - Height - 18);

            _lifeTimer = new Timer();
            _lifeTimer.Interval = 1600;
            _lifeTimer.Tick += OnLifeTick;

            _fadeTimer = new Timer();
            _fadeTimer.Interval = 25;
            _fadeTimer.Tick += OnFadeTick;
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_TOPMOST
                    | NativeMethods.WS_EX_NOACTIVATE
                    | NativeMethods.WS_EX_TOOLWINDOW
                    | NativeMethods.WS_EX_TRANSPARENT;
                return cp;
            }
        }

        public static void ShowMessage(string title, string subtitle, bool isError)
        {
            try
            {
                if (_activeToast != null && !_activeToast.IsDisposed)
                {
                    _activeToast.Close();
                    _activeToast.Dispose();
                    _activeToast = null;
                }

                Color accent = isError
                    ? Color.FromArgb(239, 68, 68)
                    : Color.FromArgb(16, 185, 129);

                _activeToast = new ToastForm(title, subtitle, accent);
                NativeMethods.ShowWindow(_activeToast.Handle, NativeMethods.SW_SHOWNOACTIVATE);
                _activeToast._lifeTimer.Start();
            }
            catch
            {
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(24, 28, 36)))
            using (Pen border = new Pen(Color.FromArgb(55, 65, 81), 1f))
            {
                g.FillRectangle(bg, rect);
                g.DrawRectangle(border, rect);
            }

            using (SolidBrush bar = new SolidBrush(_accentColor))
            {
                g.FillRectangle(bar, 0, 0, 5, Height);
            }

            using (Font titleFont = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold))
            using (Font subFont = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Regular))
            {
                Rectangle titleRect = new Rectangle(16, 10, Width - 26, 22);
                Rectangle subRect = new Rectangle(16, 33, Width - 26, 20);
                TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
                TextRenderer.DrawText(g, _title, titleFont, titleRect, Color.White, flags);
                TextRenderer.DrawText(g, _subtitle, subFont, subRect, Color.FromArgb(156, 163, 175), flags);
            }
        }

        private void OnLifeTick(object sender, EventArgs e)
        {
            _lifeTimer.Stop();
            _fadeTimer.Start();
        }

        private void OnFadeTick(object sender, EventArgs e)
        {
            if (Opacity > 0.08)
            {
                Opacity -= 0.08;
            }
            else
            {
                _fadeTimer.Stop();
                Close();
                Dispose();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_lifeTimer != null) _lifeTimer.Dispose();
                if (_fadeTimer != null) _fadeTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
