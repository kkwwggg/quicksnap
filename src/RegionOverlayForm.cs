using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuickSnap
{
    internal sealed class RegionOverlayForm : Form
    {
        private readonly Bitmap _frozenDesktop;
        private readonly Rectangle _virtualBounds;
        private bool _isDragging;
        private Point _startPoint;
        private Point _currentPoint;
        private Point _cursorPoint;

        public Bitmap CapturedRegion { get; private set; }

        public RegionOverlayForm(Bitmap frozenDesktop, Rectangle virtualBounds)
        {
            _frozenDesktop = frozenDesktop;
            _virtualBounds = virtualBounds;

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = virtualBounds;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            Cursor = Cursors.Cross;
            KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);

            _cursorPoint = PointToClient(Cursor.Position);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
            Focus();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                CancelAndClose();
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                CancelAndClose();
                return;
            }

            if (e.Button == MouseButtons.Left)
            {
                _isDragging = true;
                _startPoint = e.Location;
                _currentPoint = e.Location;
                _cursorPoint = e.Location;
                Invalidate();
            }

            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            _cursorPoint = e.Location;
            if (_isDragging)
            {
                _currentPoint = e.Location;
            }
            Invalidate();
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_isDragging && e.Button == MouseButtons.Left)
            {
                _isDragging = false;
                _currentPoint = e.Location;
                Rectangle selection = GetNormalizedSelection();

                if (selection.Width >= 4 && selection.Height >= 4)
                {
                    Rectangle validBounds = Rectangle.Intersect(
                        selection,
                        new Rectangle(0, 0, _frozenDesktop.Width, _frozenDesktop.Height));

                    if (validBounds.Width >= 4 && validBounds.Height >= 4)
                    {
                        CapturedRegion = _frozenDesktop.Clone(validBounds, _frozenDesktop.PixelFormat);
                        DialogResult = DialogResult.OK;
                        Close();
                        return;
                    }
                }

                CancelAndClose();
                return;
            }

            base.OnMouseUp(e);
        }

        private void CancelAndClose()
        {
            CapturedRegion = null;
            DialogResult = DialogResult.Cancel;
            Close();
        }

        private Rectangle GetNormalizedSelection()
        {
            int x = Math.Min(_startPoint.X, _currentPoint.X);
            int y = Math.Min(_startPoint.Y, _currentPoint.Y);
            int w = Math.Abs(_currentPoint.X - _startPoint.X);
            int h = Math.Abs(_currentPoint.Y - _startPoint.Y);
            return new Rectangle(x, y, w, h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.DrawImageUnscaled(_frozenDesktop, 0, 0);

            using (SolidBrush dimBrush = new SolidBrush(Color.FromArgb(115, 0, 0, 0)))
            {
                g.FillRectangle(dimBrush, ClientRectangle);
            }

            if (_isDragging)
            {
                Rectangle sel = GetNormalizedSelection();
                if (sel.Width > 0 && sel.Height > 0)
                {
                    g.DrawImage(_frozenDesktop, sel, sel, GraphicsUnit.Pixel);

                    using (Pen borderPen = new Pen(Color.FromArgb(59, 130, 246), 2f))
                    {
                        g.DrawRectangle(borderPen, sel);
                    }

                    DrawSizeBadge(g, sel);
                }
            }
            else
            {
                using (Pen guidePen = new Pen(Color.FromArgb(120, 96, 165, 250), 1f))
                {
                    guidePen.DashStyle = DashStyle.Dash;
                    g.DrawLine(guidePen, _cursorPoint.X, 0, _cursorPoint.X, Height);
                    g.DrawLine(guidePen, 0, _cursorPoint.Y, Width, _cursorPoint.Y);
                }

                DrawHintBanner(g);
            }
        }

        private void DrawHintBanner(Graphics g)
        {
            Rectangle primaryRel = new Rectangle(
                Screen.PrimaryScreen.Bounds.Left - _virtualBounds.Left,
                Screen.PrimaryScreen.Bounds.Top - _virtualBounds.Top,
                Screen.PrimaryScreen.Bounds.Width,
                Screen.PrimaryScreen.Bounds.Height);

            string hint = "按住左键拖动框选区域 · 松开自动保存 · 右键或 ESC 取消";
            using (Font font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular))
            {
                Size textSize = TextRenderer.MeasureText(hint, font);
                int padX = 16;
                int padY = 8;
                int boxW = textSize.Width + padX * 2;
                int boxH = textSize.Height + padY * 2;
                int boxX = primaryRel.Left + (primaryRel.Width - boxW) / 2;
                int boxY = primaryRel.Top + 26;

                Rectangle boxRect = new Rectangle(boxX, boxY, boxW, boxH);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = IconFactory.CreateRoundedRect(boxRect, 8))
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(215, 17, 24, 39)))
                using (Pen border = new Pen(Color.FromArgb(75, 85, 99), 1f))
                {
                    g.FillPath(bg, path);
                    g.DrawPath(border, path);
                }

                TextRenderer.DrawText(
                    g,
                    hint,
                    font,
                    boxRect,
                    Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        private void DrawSizeBadge(Graphics g, Rectangle sel)
        {
            string label = string.Format("{0} × {1}", sel.Width, sel.Height);
            using (Font font = new Font("Consolas", 9.5f, FontStyle.Bold))
            {
                Size textSize = TextRenderer.MeasureText(label, font);
                int boxW = textSize.Width + 14;
                int boxH = textSize.Height + 6;
                int x = sel.Left;
                int y = sel.Top - boxH - 6;

                if (y < 4)
                {
                    y = sel.Top + 6;
                }
                if (x + boxW > Width - 4)
                {
                    x = Width - boxW - 4;
                }

                Rectangle badgeRect = new Rectangle(x, y, boxW, boxH);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = IconFactory.CreateRoundedRect(badgeRect, 5))
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(225, 17, 24, 39)))
                using (Pen border = new Pen(Color.FromArgb(59, 130, 246), 1f))
                {
                    g.FillPath(bg, path);
                    g.DrawPath(border, path);
                }

                TextRenderer.DrawText(
                    g,
                    label,
                    font,
                    badgeRect,
                    Color.FromArgb(243, 244, 246),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }
}
