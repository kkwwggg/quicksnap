using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuickSnap
{
    internal sealed class CountdownForm : Form
    {
        private readonly Timer _timer;
        private readonly Action _onCompleted;
        private readonly string _modeLabel;
        private int _remainingSeconds;

        public CountdownForm(int seconds, string modeLabel, Action onCompleted)
        {
            _remainingSeconds = Math.Max(1, seconds);
            _modeLabel = string.IsNullOrEmpty(modeLabel) ? "截图" : modeLabel;
            _onCompleted = onCompleted;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(24, 28, 36);
            Size = new Size(210, 46);
            Opacity = 0.94;

            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(work.Left + (work.Width - Width) / 2, work.Top + 26);

            _timer = new Timer();
            _timer.Interval = 1000;
            _timer.Tick += OnTick;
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

        public void StartCountdown()
        {
            NativeMethods.ShowWindow(Handle, NativeMethods.SW_SHOWNOACTIVATE);
            Invalidate();
            _timer.Start();
        }

        private void OnTick(object sender, EventArgs e)
        {
            _remainingSeconds--;
            if (_remainingSeconds <= 0)
            {
                _timer.Stop();
                NativeMethods.ShowWindow(Handle, NativeMethods.SW_HIDE);
                Close();
                Dispose();
                if (_onCompleted != null)
                {
                    _onCompleted();
                }
            }
            else
            {
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(24, 28, 36)))
            using (Pen border = new Pen(Color.FromArgb(59, 130, 246), 1.5f))
            {
                g.FillRectangle(bg, rect);
                g.DrawRectangle(border, rect);
            }

            string text = string.Format("⏱ {0} 秒后执行{1}...", _remainingSeconds, _modeLabel);
            using (Font font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold))
            {
                TextRenderer.DrawText(
                    g,
                    text,
                    font,
                    rect,
                    Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _timer != null)
            {
                _timer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
