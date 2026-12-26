using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuickSnap
{
    internal sealed class RegionOverlayForm : Form
    {
        private enum OverlayPhase
        {
            Idle,
            Selecting,
            Editing
        }

        private enum AnnotationTool
        {
            Select,
            Rect,
            Arrow,
            Pen,
            Mosaic,
            Text
        }

        private enum DragHandle
        {
            None,
            Move,
            TopLeft,
            Top,
            TopRight,
            Right,
            BottomRight,
            Bottom,
            BottomLeft,
            Left
        }

        private sealed class AnnotationShape
        {
            public AnnotationTool Tool;
            public Color Color;
            public float Thickness;
            public Point Start;
            public Point End;
            public List<Point> Points;
            public string Text;
        }

        private readonly Bitmap _frozenDesktop;
        private readonly Rectangle _virtualBounds;
        private readonly bool _defaultAnnotationMode;

        private OverlayPhase _phase;
        private Point _startPoint;
        private Point _currentPoint;
        private Point _cursorPoint;
        private Rectangle _selection;

        private AnnotationTool _activeTool;
        private Color _activeColor;
        private readonly List<AnnotationShape> _shapes;
        private AnnotationShape _drawingShape;

        private DragHandle _activeHandle;
        private Point _dragAnchor;
        private Rectangle _dragOriginalSelection;

        private Panel _editBar;
        private readonly Dictionary<AnnotationTool, Button> _toolButtons;
        private readonly List<Button> _colorButtons;
        private TextBox _inlineTextBox;
        private Point _pendingTextPoint;

        public Bitmap CapturedRegion { get; private set; }
        public Rectangle SelectedScreenBounds { get; private set; }

        public RegionOverlayForm(Bitmap frozenDesktop, Rectangle virtualBounds, bool defaultAnnotationMode)
        {
            _frozenDesktop = frozenDesktop;
            _virtualBounds = virtualBounds;
            _defaultAnnotationMode = defaultAnnotationMode;

            _phase = OverlayPhase.Idle;
            _activeTool = AnnotationTool.Select;
            _activeColor = Color.FromArgb(239, 68, 68);
            _shapes = new List<AnnotationShape>();
            _toolButtons = new Dictionary<AnnotationTool, Button>();
            _colorButtons = new List<Button>();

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
            BuildAnnotationToolbar();
        }

        private void BuildAnnotationToolbar()
        {
            _editBar = new Panel();
            _editBar.Size = new Size(462, 36);
            _editBar.BackColor = Color.FromArgb(24, 28, 36);
            _editBar.Visible = false;
            _editBar.Cursor = Cursors.Default;
            _editBar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Color.FromArgb(65, 76, 94), 1f))
                {
                    e.Graphics.DrawRectangle(p, 0, 0, _editBar.Width - 1, _editBar.Height - 1);
                }
            };

            int x = 6;
            x = AddToolButton(AnnotationTool.Select, "微调", x, 42);
            x = AddToolButton(AnnotationTool.Rect, "□", x, 30);
            x = AddToolButton(AnnotationTool.Arrow, "↗", x, 30);
            x = AddToolButton(AnnotationTool.Pen, "✎", x, 30);
            x = AddToolButton(AnnotationTool.Mosaic, "▦", x, 30);
            x = AddToolButton(AnnotationTool.Text, "T", x, 30);

            x += 6;
            Color[] palette = new Color[]
            {
                Color.FromArgb(239, 68, 68),
                Color.FromArgb(245, 158, 11),
                Color.FromArgb(59, 130, 246),
                Color.FromArgb(16, 185, 129),
                Color.White
            };
            for (int i = 0; i < palette.Length; i++)
            {
                Color swatch = palette[i];
                Button cb = new Button();
                cb.Size = new Size(18, 18);
                cb.Location = new Point(x, 9);
                cb.FlatStyle = FlatStyle.Flat;
                cb.FlatAppearance.BorderSize = 1;
                cb.FlatAppearance.BorderColor = Color.FromArgb(75, 85, 99);
                cb.BackColor = swatch;
                cb.Tag = swatch;
                cb.TabStop = false;
                cb.Cursor = Cursors.Hand;
                cb.Click += delegate
                {
                    _activeColor = swatch;
                    RefreshEditBarVisuals();
                };
                _editBar.Controls.Add(cb);
                _colorButtons.Add(cb);
                x += 22;
            }

            x += 6;
            Button undoBtn = CreateActionButton("↶", x, 30, Color.FromArgb(45, 53, 68));
            undoBtn.Click += delegate { UndoLastShape(); };
            _editBar.Controls.Add(undoBtn);
            x += 34;

            Button cancelBtn = CreateActionButton("取消", x, 44, Color.FromArgb(55, 65, 81));
            cancelBtn.Click += delegate { CancelAndClose(); };
            _editBar.Controls.Add(cancelBtn);
            x += 48;

            Button saveBtn = CreateActionButton("✓ 保存", x, 58, Color.FromArgb(16, 185, 129));
            saveBtn.Click += delegate { CommitAndSave(); };
            _editBar.Controls.Add(saveBtn);

            Controls.Add(_editBar);
            RefreshEditBarVisuals();
        }

        private int AddToolButton(AnnotationTool tool, string label, int x, int width)
        {
            Button btn = new Button();
            btn.Text = label;
            btn.Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold);
            btn.Size = new Size(width, 26);
            btn.Location = new Point(x, 5);
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.BackColor = Color.Transparent;
            btn.ForeColor = Color.FromArgb(209, 213, 219);
            btn.TabStop = false;
            btn.Cursor = Cursors.Hand;
            btn.Click += delegate
            {
                CommitInlineText();
                _activeTool = tool;
                RefreshEditBarVisuals();
            };
            _editBar.Controls.Add(btn);
            _toolButtons[tool] = btn;
            return x + width + 3;
        }

        private Button CreateActionButton(string text, int x, int width, Color bg)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold);
            btn.Size = new Size(width, 26);
            btn.Location = new Point(x, 5);
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.BackColor = bg;
            btn.ForeColor = Color.White;
            btn.TabStop = false;
            btn.Cursor = Cursors.Hand;
            return btn;
        }

        private void RefreshEditBarVisuals()
        {
            foreach (KeyValuePair<AnnotationTool, Button> kv in _toolButtons)
            {
                bool active = kv.Key == _activeTool;
                kv.Value.BackColor = active ? Color.FromArgb(37, 99, 235) : Color.Transparent;
                kv.Value.ForeColor = active ? Color.White : Color.FromArgb(209, 213, 219);
            }

            for (int i = 0; i < _colorButtons.Count; i++)
            {
                Button cb = _colorButtons[i];
                Color c = (Color)cb.Tag;
                bool active = c.ToArgb() == _activeColor.ToArgb();
                cb.FlatAppearance.BorderColor = active ? Color.White : Color.FromArgb(75, 85, 99);
                cb.FlatAppearance.BorderSize = active ? 2 : 1;
            }
        }

        private void PositionEditBar()
        {
            int x = _selection.Right - _editBar.Width;
            if (x < 6) x = _selection.Left;
            if (x + _editBar.Width > Width - 6) x = Width - _editBar.Width - 6;
            if (x < 6) x = 6;

            int y = _selection.Bottom + 8;
            if (y + _editBar.Height > Height - 6)
            {
                y = _selection.Top - _editBar.Height - 8;
            }
            if (y < 6)
            {
                y = Math.Max(6, _selection.Bottom - _editBar.Height - 8);
            }

            _editBar.Location = new Point(x, y);
            _editBar.Visible = true;
            _editBar.BringToFront();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
            Focus();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (_inlineTextBox != null && _inlineTextBox.Focused)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    RemoveInlineTextBox();
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.Enter)
                {
                    CommitInlineText();
                    e.Handled = true;
                }
                base.OnKeyDown(e);
                return;
            }

            if (e.KeyCode == Keys.Escape)
            {
                CancelAndClose();
                return;
            }

            if (_phase == OverlayPhase.Editing)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    CommitAndSave();
                    return;
                }
                if (e.Control && e.KeyCode == Keys.Z)
                {
                    UndoLastShape();
                    return;
                }
            }

            base.OnKeyDown(e);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            if (_phase == OverlayPhase.Editing && e.Button == MouseButtons.Left && _activeTool == AnnotationTool.Select && _selection.Contains(e.Location))
            {
                CommitAndSave();
                return;
            }
            base.OnMouseDoubleClick(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                if (_phase == OverlayPhase.Editing && _shapes.Count > 0)
                {
                    UndoLastShape();
                    return;
                }
                CancelAndClose();
                return;
            }

            if (e.Button != MouseButtons.Left)
            {
                base.OnMouseDown(e);
                return;
            }

            if (_inlineTextBox != null)
            {
                CommitInlineText();
            }

            if (_phase == OverlayPhase.Idle)
            {
                _phase = OverlayPhase.Selecting;
                _startPoint = e.Location;
                _currentPoint = e.Location;
                _cursorPoint = e.Location;
                Invalidate();
                return;
            }

            if (_phase == OverlayPhase.Editing)
            {
                if (_activeTool == AnnotationTool.Select)
                {
                    DragHandle hit = HitTestHandle(e.Location);
                    if (hit != DragHandle.None)
                    {
                        _activeHandle = hit;
                        _dragAnchor = e.Location;
                        _dragOriginalSelection = _selection;
                        return;
                    }
                }
                else if (_selection.Contains(e.Location))
                {
                    if (_activeTool == AnnotationTool.Text)
                    {
                        BeginInlineText(e.Location);
                        return;
                    }

                    AnnotationShape shape = new AnnotationShape();
                    shape.Tool = _activeTool;
                    shape.Color = _activeColor;
                    shape.Thickness = (_activeTool == AnnotationTool.Mosaic) ? 16f : 3f;
                    shape.Start = e.Location;
                    shape.End = e.Location;
                    if (_activeTool == AnnotationTool.Pen || _activeTool == AnnotationTool.Mosaic)
                    {
                        shape.Points = new List<Point>();
                        shape.Points.Add(e.Location);
                    }
                    _drawingShape = shape;
                    Invalidate();
                    return;
                }
            }

            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            _cursorPoint = e.Location;

            if (_phase == OverlayPhase.Selecting)
            {
                _currentPoint = e.Location;
                _selection = NormalizeRect(_startPoint, _currentPoint);
                Invalidate();
                return;
            }

            if (_phase == OverlayPhase.Editing)
            {
                if (_activeHandle != DragHandle.None)
                {
                    UpdateSelectionResize(e.Location);
                    PositionEditBar();
                    Invalidate();
                    return;
                }

                if (_drawingShape != null)
                {
                    Point clamped = ClampToSelection(e.Location);
                    _drawingShape.End = clamped;
                    if (_drawingShape.Points != null)
                    {
                        _drawingShape.Points.Add(clamped);
                    }
                    Invalidate();
                    return;
                }

                UpdateEditingCursor(e.Location);
                return;
            }

            Invalidate();
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
            {
                base.OnMouseUp(e);
                return;
            }

            if (_phase == OverlayPhase.Selecting)
            {
                _currentPoint = e.Location;
                _selection = Rectangle.Intersect(
                    NormalizeRect(_startPoint, _currentPoint),
                    new Rectangle(0, 0, _frozenDesktop.Width, _frozenDesktop.Height));

                if (_selection.Width < 4 || _selection.Height < 4)
                {
                    CancelAndClose();
                    return;
                }

                bool shiftHeld = (Control.ModifierKeys & Keys.Shift) == Keys.Shift;
                if (_defaultAnnotationMode || shiftHeld)
                {
                    _phase = OverlayPhase.Editing;
                    Cursor = Cursors.Default;
                    PositionEditBar();
                    Invalidate();
                }
                else
                {
                    CommitAndSave();
                }
                return;
            }

            if (_phase == OverlayPhase.Editing)
            {
                if (_activeHandle != DragHandle.None)
                {
                    _activeHandle = DragHandle.None;
                    PositionEditBar();
                    Invalidate();
                    return;
                }

                if (_drawingShape != null)
                {
                    _shapes.Add(_drawingShape);
                    _drawingShape = null;
                    Invalidate();
                    return;
                }
            }

            base.OnMouseUp(e);
        }

        private void BeginInlineText(Point location)
        {
            RemoveInlineTextBox();
            _pendingTextPoint = location;

            _inlineTextBox = new TextBox();
            _inlineTextBox.Location = location;
            _inlineTextBox.Width = Math.Max(90, Math.Min(220, _selection.Right - location.X - 4));
            _inlineTextBox.Font = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold);
            _inlineTextBox.BackColor = Color.FromArgb(24, 28, 36);
            _inlineTextBox.ForeColor = _activeColor;
            _inlineTextBox.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(_inlineTextBox);
            _inlineTextBox.BringToFront();
            _inlineTextBox.Focus();
        }

        private void CommitInlineText()
        {
            if (_inlineTextBox == null)
            {
                return;
            }

            string text = _inlineTextBox.Text.Trim();
            RemoveInlineTextBox();

            if (text.Length > 0)
            {
                AnnotationShape shape = new AnnotationShape();
                shape.Tool = AnnotationTool.Text;
                shape.Color = _activeColor;
                shape.Start = _pendingTextPoint;
                shape.Text = text;
                _shapes.Add(shape);
                Invalidate();
            }
        }

        private void RemoveInlineTextBox()
        {
            if (_inlineTextBox != null)
            {
                Controls.Remove(_inlineTextBox);
                _inlineTextBox.Dispose();
                _inlineTextBox = null;
            }
        }

        private void UndoLastShape()
        {
            if (_shapes.Count > 0)
            {
                _shapes.RemoveAt(_shapes.Count - 1);
                Invalidate();
            }
        }

        private void CommitAndSave()
        {
            CommitInlineText();

            Rectangle valid = Rectangle.Intersect(
                _selection,
                new Rectangle(0, 0, _frozenDesktop.Width, _frozenDesktop.Height));

            if (valid.Width < 4 || valid.Height < 4)
            {
                CancelAndClose();
                return;
            }

            Bitmap result = _frozenDesktop.Clone(valid, _frozenDesktop.PixelFormat);
            if (_shapes.Count > 0)
            {
                using (Graphics g = Graphics.FromImage(result))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    for (int i = 0; i < _shapes.Count; i++)
                    {
                        DrawAnnotation(g, _shapes[i], -valid.Left, -valid.Top);
                    }
                }
            }

            CapturedRegion = result;
            SelectedScreenBounds = new Rectangle(
                _virtualBounds.Left + valid.Left,
                _virtualBounds.Top + valid.Top,
                valid.Width,
                valid.Height);
            DialogResult = DialogResult.OK;
            Close();
        }

        private void CancelAndClose()
        {
            RemoveInlineTextBox();
            CapturedRegion = null;
            SelectedScreenBounds = Rectangle.Empty;
            DialogResult = DialogResult.Cancel;
            Close();
        }

        private Point ClampToSelection(Point pt)
        {
            int x = Math.Max(_selection.Left, Math.Min(pt.X, _selection.Right));
            int y = Math.Max(_selection.Top, Math.Min(pt.Y, _selection.Bottom));
            return new Point(x, y);
        }

        private static Rectangle NormalizeRect(Point a, Point b)
        {
            int x = Math.Min(a.X, b.X);
            int y = Math.Min(a.Y, b.Y);
            int w = Math.Abs(b.X - a.X);
            int h = Math.Abs(b.Y - a.Y);
            return new Rectangle(x, y, w, h);
        }

        private DragHandle HitTestHandle(Point pt)
        {
            const int r = 7;
            Rectangle s = _selection;
            int mx = s.Left + s.Width / 2;
            int my = s.Top + s.Height / 2;

            if (Near(pt, s.Left, s.Top, r)) return DragHandle.TopLeft;
            if (Near(pt, s.Right, s.Top, r)) return DragHandle.TopRight;
            if (Near(pt, s.Right, s.Bottom, r)) return DragHandle.BottomRight;
            if (Near(pt, s.Left, s.Bottom, r)) return DragHandle.BottomLeft;
            if (Near(pt, mx, s.Top, r)) return DragHandle.Top;
            if (Near(pt, mx, s.Bottom, r)) return DragHandle.Bottom;
            if (Near(pt, s.Left, my, r)) return DragHandle.Left;
            if (Near(pt, s.Right, my, r)) return DragHandle.Right;
            if (s.Contains(pt)) return DragHandle.Move;
            return DragHandle.None;
        }

        private static bool Near(Point p, int x, int y, int tol)
        {
            return Math.Abs(p.X - x) <= tol && Math.Abs(p.Y - y) <= tol;
        }

        private void UpdateEditingCursor(Point pt)
        {
            if (_activeTool != AnnotationTool.Select)
            {
                Cursor = _selection.Contains(pt) ? Cursors.Cross : Cursors.Default;
                return;
            }

            DragHandle h = HitTestHandle(pt);
            if (h == DragHandle.TopLeft || h == DragHandle.BottomRight) Cursor = Cursors.SizeNWSE;
            else if (h == DragHandle.TopRight || h == DragHandle.BottomLeft) Cursor = Cursors.SizeNESW;
            else if (h == DragHandle.Top || h == DragHandle.Bottom) Cursor = Cursors.SizeNS;
            else if (h == DragHandle.Left || h == DragHandle.Right) Cursor = Cursors.SizeWE;
            else if (h == DragHandle.Move) Cursor = Cursors.SizeAll;
            else Cursor = Cursors.Default;
        }

        private void UpdateSelectionResize(Point current)
        {
            int dx = current.X - _dragAnchor.X;
            int dy = current.Y - _dragAnchor.Y;
            Rectangle orig = _dragOriginalSelection;

            int left = orig.Left;
            int top = orig.Top;
            int right = orig.Right;
            int bottom = orig.Bottom;

            if (_activeHandle == DragHandle.Move)
            {
                int nx = Math.Max(0, Math.Min(orig.Left + dx, _frozenDesktop.Width - orig.Width));
                int ny = Math.Max(0, Math.Min(orig.Top + dy, _frozenDesktop.Height - orig.Height));
                _selection = new Rectangle(nx, ny, orig.Width, orig.Height);
                return;
            }

            if (_activeHandle == DragHandle.Left || _activeHandle == DragHandle.TopLeft || _activeHandle == DragHandle.BottomLeft)
                left = Math.Max(0, Math.Min(orig.Left + dx, right - 10));
            if (_activeHandle == DragHandle.Right || _activeHandle == DragHandle.TopRight || _activeHandle == DragHandle.BottomRight)
                right = Math.Min(_frozenDesktop.Width, Math.Max(orig.Right + dx, left + 10));
            if (_activeHandle == DragHandle.Top || _activeHandle == DragHandle.TopLeft || _activeHandle == DragHandle.TopRight)
                top = Math.Max(0, Math.Min(orig.Top + dy, bottom - 10));
            if (_activeHandle == DragHandle.Bottom || _activeHandle == DragHandle.BottomLeft || _activeHandle == DragHandle.BottomRight)
                bottom = Math.Min(_frozenDesktop.Height, Math.Max(orig.Bottom + dy, top + 10));

            _selection = new Rectangle(left, top, right - left, bottom - top);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.DrawImageUnscaled(_frozenDesktop, 0, 0);

            using (SolidBrush dimBrush = new SolidBrush(Color.FromArgb(115, 0, 0, 0)))
            {
                g.FillRectangle(dimBrush, ClientRectangle);
            }

            if (_phase == OverlayPhase.Selecting || _phase == OverlayPhase.Editing)
            {
                if (_selection.Width > 0 && _selection.Height > 0)
                {
                    g.DrawImage(_frozenDesktop, _selection, _selection, GraphicsUnit.Pixel);

                    Region oldClip = g.Clip;
                    g.SetClip(_selection);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    for (int i = 0; i < _shapes.Count; i++)
                    {
                        DrawAnnotation(g, _shapes[i], 0, 0);
                    }
                    if (_drawingShape != null)
                    {
                        DrawAnnotation(g, _drawingShape, 0, 0);
                    }
                    g.Clip = oldClip;

                    using (Pen borderPen = new Pen(Color.FromArgb(59, 130, 246), 2f))
                    {
                        g.DrawRectangle(borderPen, _selection);
                    }

                    if (_phase == OverlayPhase.Editing)
                    {
                        DrawResizeHandles(g, _selection);
                    }

                    DrawSizeBadge(g, _selection);
                }

                if (_phase == OverlayPhase.Selecting)
                {
                    DrawMagnifier(g, _cursorPoint);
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
                DrawMagnifier(g, _cursorPoint);
            }
        }

        private void DrawResizeHandles(Graphics g, Rectangle s)
        {
            int mx = s.Left + s.Width / 2;
            int my = s.Top + s.Height / 2;
            Point[] pts = new Point[]
            {
                new Point(s.Left, s.Top),
                new Point(mx, s.Top),
                new Point(s.Right, s.Top),
                new Point(s.Right, my),
                new Point(s.Right, s.Bottom),
                new Point(mx, s.Bottom),
                new Point(s.Left, s.Bottom),
                new Point(s.Left, my)
            };

            using (SolidBrush fill = new SolidBrush(Color.White))
            using (Pen stroke = new Pen(Color.FromArgb(37, 99, 235), 1.5f))
            {
                for (int i = 0; i < pts.Length; i++)
                {
                    Rectangle r = new Rectangle(pts[i].X - 4, pts[i].Y - 4, 8, 8);
                    g.FillRectangle(fill, r);
                    g.DrawRectangle(stroke, r);
                }
            }
        }

        private void DrawAnnotation(Graphics g, AnnotationShape shape, int offsetX, int offsetY)
        {
            if (shape.Tool == AnnotationTool.Rect)
            {
                Rectangle r = NormalizeRect(
                    new Point(shape.Start.X + offsetX, shape.Start.Y + offsetY),
                    new Point(shape.End.X + offsetX, shape.End.Y + offsetY));
                if (r.Width > 1 && r.Height > 1)
                {
                    using (Pen pen = new Pen(shape.Color, shape.Thickness))
                    {
                        g.DrawRectangle(pen, r);
                    }
                }
            }
            else if (shape.Tool == AnnotationTool.Arrow)
            {
                Point p1 = new Point(shape.Start.X + offsetX, shape.Start.Y + offsetY);
                Point p2 = new Point(shape.End.X + offsetX, shape.End.Y + offsetY);
                using (Pen pen = new Pen(shape.Color, shape.Thickness))
                {
                    pen.StartCap = LineCap.Round;
                    pen.CustomEndCap = new AdjustableArrowCap(5f, 6f, true);
                    g.DrawLine(pen, p1, p2);
                }
            }
            else if (shape.Tool == AnnotationTool.Pen && shape.Points != null && shape.Points.Count > 1)
            {
                Point[] pts = new Point[shape.Points.Count];
                for (int i = 0; i < shape.Points.Count; i++)
                {
                    pts[i] = new Point(shape.Points[i].X + offsetX, shape.Points[i].Y + offsetY);
                }
                using (Pen pen = new Pen(shape.Color, shape.Thickness))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawLines(pen, pts);
                }
            }
            else if (shape.Tool == AnnotationTool.Mosaic && shape.Points != null)
            {
                const int blockSize = 10;
                const int brushRadius = 12;
                Dictionary<long, bool> drawnCells = new Dictionary<long, bool>();
                for (int i = 0; i < shape.Points.Count; i++)
                {
                    Point srcCenter = shape.Points[i];
                    int minBx = (srcCenter.X - brushRadius) / blockSize;
                    int maxBx = (srcCenter.X + brushRadius) / blockSize;
                    int minBy = (srcCenter.Y - brushRadius) / blockSize;
                    int maxBy = (srcCenter.Y + brushRadius) / blockSize;

                    for (int bx = minBx; bx <= maxBx; bx++)
                    {
                        for (int by = minBy; by <= maxBy; by++)
                        {
                            long cellKey = (((long)bx) << 32) ^ (uint)by;
                            if (drawnCells.ContainsKey(cellKey))
                            {
                                continue;
                            }
                            drawnCells[cellKey] = true;

                            int sx = bx * blockSize;
                            int sy = by * blockSize;
                            int sampleX = Math.Max(0, Math.Min(sx + blockSize / 2, _frozenDesktop.Width - 1));
                            int sampleY = Math.Max(0, Math.Min(sy + blockSize / 2, _frozenDesktop.Height - 1));
                            Color pixel = _frozenDesktop.GetPixel(sampleX, sampleY);
                            using (SolidBrush b = new SolidBrush(pixel))
                            {
                                g.FillRectangle(b, sx + offsetX, sy + offsetY, blockSize, blockSize);
                            }
                        }
                    }
                }
            }
            else if (shape.Tool == AnnotationTool.Text && !string.IsNullOrEmpty(shape.Text))
            {
                Point pt = new Point(shape.Start.X + offsetX, shape.Start.Y + offsetY);
                using (Font font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold))
                using (SolidBrush shadow = new SolidBrush(Color.FromArgb(180, 0, 0, 0)))
                using (SolidBrush textBrush = new SolidBrush(shape.Color))
                {
                    g.DrawString(shape.Text, font, shadow, pt.X + 1, pt.Y + 1);
                    g.DrawString(shape.Text, font, textBrush, pt.X, pt.Y);
                }
            }
        }

        private void DrawMagnifier(Graphics g, Point cursor)
        {
            const int sampleRadius = 15;
            const int zoom = 4;
            int magSize = (sampleRadius * 2 + 1) * zoom; // 124px
            int infoH = 38;
            int totalH = magSize + infoH;

            int boxX = cursor.X + 20;
            int boxY = cursor.Y + 20;
            if (boxX + magSize + 6 > Width) boxX = cursor.X - magSize - 20;
            if (boxY + totalH + 6 > Height) boxY = cursor.Y - totalH - 20;
            if (boxX < 4) boxX = 4;
            if (boxY < 4) boxY = 4;

            Rectangle srcRect = new Rectangle(
                cursor.X - sampleRadius,
                cursor.Y - sampleRadius,
                sampleRadius * 2 + 1,
                sampleRadius * 2 + 1);
            Rectangle dstRect = new Rectangle(boxX, boxY, magSize, magSize);

            InterpolationMode oldInterp = g.InterpolationMode;
            PixelOffsetMode oldOffset = g.PixelOffsetMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;

            using (SolidBrush blackBg = new SolidBrush(Color.Black))
            {
                g.FillRectangle(blackBg, dstRect);
            }
            g.DrawImage(_frozenDesktop, dstRect, srcRect, GraphicsUnit.Pixel);

            g.InterpolationMode = oldInterp;
            g.PixelOffsetMode = oldOffset;

            int cx = boxX + magSize / 2;
            int cy = boxY + magSize / 2;
            using (Pen crossPen = new Pen(Color.FromArgb(190, 59, 130, 246), 1.5f))
            {
                g.DrawLine(crossPen, cx, boxY, cx, boxY + magSize);
                g.DrawLine(crossPen, boxX, cy, boxX + magSize, cy);
            }

            Rectangle infoRect = new Rectangle(boxX, boxY + magSize, magSize, infoH);
            using (SolidBrush infoBg = new SolidBrush(Color.FromArgb(232, 17, 24, 39)))
            {
                g.FillRectangle(infoBg, infoRect);
            }

            int px = Math.Max(0, Math.Min(cursor.X, _frozenDesktop.Width - 1));
            int py = Math.Max(0, Math.Min(cursor.Y, _frozenDesktop.Height - 1));
            Color c = _frozenDesktop.GetPixel(px, py);
            string hex = string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
            string pos = string.Format("({0}, {1})", _virtualBounds.Left + px, _virtualBounds.Top + py);

            using (SolidBrush swatch = new SolidBrush(c))
            using (Pen swatchBorder = new Pen(Color.White, 1f))
            {
                g.FillRectangle(swatch, boxX + 8, boxY + magSize + 6, 12, 12);
                g.DrawRectangle(swatchBorder, boxX + 8, boxY + magSize + 6, 12, 12);
            }

            using (Font f = new Font("Consolas", 8.2f, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, hex, f, new Rectangle(boxX + 24, boxY + magSize + 4, magSize - 26, 16), Color.White, TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, pos, f, new Rectangle(boxX + 6, boxY + magSize + 20, magSize - 10, 16), Color.FromArgb(156, 163, 175), TextFormatFlags.NoPrefix);
            }

            using (Pen framePen = new Pen(Color.FromArgb(75, 85, 99), 1.5f))
            {
                g.DrawRectangle(framePen, boxX, boxY, magSize, totalH);
            }
        }

        private void DrawHintBanner(Graphics g)
        {
            Rectangle primaryRel = new Rectangle(
                Screen.PrimaryScreen.Bounds.Left - _virtualBounds.Left,
                Screen.PrimaryScreen.Bounds.Top - _virtualBounds.Top,
                Screen.PrimaryScreen.Bounds.Width,
                Screen.PrimaryScreen.Bounds.Height);

            string hint = _defaultAnnotationMode
                ? "拖动框选区域 · 松开后可微调四边与标注 · Enter 保存 · ESC 取消"
                : "拖动框选松开即存 · 按住 Shift 松开可微调/标注 · 右键或 ESC 取消";

            using (Font font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular))
            {
                Size textSize = TextRenderer.MeasureText(hint, font);
                int boxW = textSize.Width + 32;
                int boxH = textSize.Height + 16;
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

                if (y < 4) y = sel.Top + 6;
                if (x + boxW > Width - 4) x = Width - boxW - 4;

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
