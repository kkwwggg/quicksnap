using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace QuickSnap
{
    internal static class IconFactory
    {
        public static Icon CreateAppIcon()
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                using (GraphicsPath bgPath = CreateRoundedRect(new Rectangle(2, 2, 28, 28), 7))
                using (SolidBrush bgBrush = new SolidBrush(Color.FromArgb(37, 99, 235)))
                {
                    g.FillPath(bgBrush, bgPath);
                }

                using (Pen framePen = new Pen(Color.White, 2.2f))
                {
                    // Viewfinder corners
                    g.DrawLine(framePen, 8, 12, 8, 8);
                    g.DrawLine(framePen, 8, 8, 12, 8);

                    g.DrawLine(framePen, 20, 8, 24, 8);
                    g.DrawLine(framePen, 24, 8, 24, 12);

                    g.DrawLine(framePen, 8, 20, 8, 24);
                    g.DrawLine(framePen, 8, 24, 12, 24);

                    g.DrawLine(framePen, 20, 24, 24, 24);
                    g.DrawLine(framePen, 24, 24, 24, 20);
                }

                using (SolidBrush dotBrush = new SolidBrush(Color.FromArgb(52, 211, 153)))
                {
                    g.FillEllipse(dotBrush, 12, 12, 8, 8);
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }

        public static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            int diameter = radius * 2;
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }

            Rectangle arc = new Rectangle(bounds.Location, new Size(diameter, diameter));
            path.AddArc(arc, 180, 90);

            arc.X = bounds.Right - diameter;
            path.AddArc(arc, 270, 90);

            arc.Y = bounds.Bottom - diameter;
            path.AddArc(arc, 0, 90);

            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);

            path.CloseFigure();
            return path;
        }
    }
}
