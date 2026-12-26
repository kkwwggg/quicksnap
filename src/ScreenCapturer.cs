using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace QuickSnap
{
    internal sealed class CaptureResult
    {
        public string FilePath { get; set; }
        public string FileName { get; set; }
        public string FolderPath { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public bool CopiedToClipboard { get; set; }
    }

    internal static class ScreenCapturer
    {
        public static Bitmap CaptureBounds(Rectangle bounds)
        {
            Rectangle virtualRect = SystemInformation.VirtualScreen;
            Rectangle clamped = Rectangle.Intersect(bounds, virtualRect);
            if (clamped.Width <= 0 || clamped.Height <= 0)
            {
                throw new ArgumentException("截图区域超出屏幕范围或尺寸无效。");
            }

            Bitmap bmp = new Bitmap(clamped.Width, clamped.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.CopyFromScreen(clamped.Left, clamped.Top, 0, 0, clamped.Size, CopyPixelOperation.SourceCopy);
            }
            return bmp;
        }

        public static Bitmap CaptureFullScreen(bool allMonitors)
        {
            Rectangle bounds = allMonitors
                ? SystemInformation.VirtualScreen
                : Screen.PrimaryScreen.Bounds;
            return CaptureBounds(bounds);
        }

        public static Bitmap CaptureVirtualDesktop()
        {
            return CaptureBounds(SystemInformation.VirtualScreen);
        }

        public static Bitmap CaptureWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
            {
                throw new InvalidOperationException("未找到可截取的活动窗口。");
            }

            Rectangle bounds = NativeMethods.GetWindowBoundsAccurate(hwnd);
            if (bounds.Width < 4 || bounds.Height < 4)
            {
                throw new InvalidOperationException("活动窗口尺寸无效或已最小化。");
            }

            return CaptureBounds(bounds);
        }

        public static string GetEffectiveSaveFolder(AppConfig config)
        {
            if (config == null || string.IsNullOrEmpty(config.SaveFolder))
            {
                throw new InvalidOperationException("请先选择保存文件夹。");
            }

            if (config.UseDateSubfolder)
            {
                return Path.Combine(config.SaveFolder, DateTime.Now.ToString("yyyy-MM-dd"));
            }

            return config.SaveFolder;
        }

        public static CaptureResult SaveBitmap(Bitmap bitmap, AppConfig config)
        {
            if (bitmap == null)
            {
                throw new ArgumentNullException("bitmap");
            }
            if (config == null)
            {
                throw new ArgumentNullException("config");
            }

            string folder = GetEffectiveSaveFolder(config);
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }

            bool isJpg = string.Equals(config.ImageFormat, "jpg", StringComparison.OrdinalIgnoreCase);
            string ext = isJpg ? ".jpg" : ".png";
            string prefix = AppConfig.SanitizePrefix(config.FilePrefix);
            string fullPath = BuildUniqueFilePath(folder, prefix, ext, config.NamingMode);

            if (isJpg)
            {
                SaveJpeg(bitmap, fullPath, 92L);
            }
            else
            {
                bitmap.Save(fullPath, ImageFormat.Png);
            }

            bool copied = false;
            if (config.CopyToClipboard)
            {
                copied = CopyBitmapToClipboard(bitmap);
            }

            CaptureResult result = new CaptureResult();
            result.FilePath = fullPath;
            result.FileName = Path.GetFileName(fullPath);
            result.FolderPath = folder;
            result.Width = bitmap.Width;
            result.Height = bitmap.Height;
            result.CopiedToClipboard = copied;
            return result;
        }

        public static bool CopyBitmapToClipboard(Bitmap source)
        {
            if (source == null)
            {
                return false;
            }

            Bitmap opaqueBmp = null;
            MemoryStream pngStream = null;
            try
            {
                opaqueBmp = new Bitmap(source.Width, source.Height, PixelFormat.Format24bppRgb);
                using (Graphics g = Graphics.FromImage(opaqueBmp))
                {
                    g.Clear(Color.White);
                    g.DrawImageUnscaled(source, 0, 0);
                }

                pngStream = new MemoryStream();
                opaqueBmp.Save(pngStream, ImageFormat.Png);
                pngStream.Position = 0;

                DataObject data = new DataObject();
                data.SetData(DataFormats.Bitmap, true, opaqueBmp);
                data.SetData("PNG", false, pngStream);

                Clipboard.SetDataObject(data, true, 10, 50);
                return true;
            }
            catch
            {
                try
                {
                    if (opaqueBmp != null)
                    {
                        Clipboard.SetImage(opaqueBmp);
                        return true;
                    }
                }
                catch
                {
                }
                return false;
            }
            finally
            {
                if (pngStream != null) pngStream.Dispose();
                if (opaqueBmp != null) opaqueBmp.Dispose();
            }
        }

        public static bool CopyImageFileToClipboard(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                return false;
            }

            try
            {
                using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (Image img = Image.FromStream(fs))
                using (Bitmap bmp = new Bitmap(img))
                {
                    return CopyBitmapToClipboard(bmp);
                }
            }
            catch
            {
                return false;
            }
        }

        private static string BuildUniqueFilePath(string folder, string prefix, string ext, string namingMode)
        {
            if (string.Equals(namingMode, "sequence", StringComparison.OrdinalIgnoreCase))
            {
                int nextIndex = FindNextSequenceNumber(folder, prefix);
                string candidate = Path.Combine(folder, string.Format("{0}_{1:D4}{2}", prefix, nextIndex, ext));
                while (File.Exists(candidate))
                {
                    nextIndex++;
                    candidate = Path.Combine(folder, string.Format("{0}_{1:D4}{2}", prefix, nextIndex, ext));
                }
                return candidate;
            }

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string basePath = Path.Combine(folder, string.Format("{0}_{1}{2}", prefix, stamp, ext));
            if (!File.Exists(basePath))
            {
                return basePath;
            }

            for (int suffix = 1; suffix < 1000; suffix++)
            {
                string alt = Path.Combine(folder, string.Format("{0}_{1}_{2:D2}{3}", prefix, stamp, suffix, ext));
                if (!File.Exists(alt))
                {
                    return alt;
                }
            }

            return Path.Combine(folder, string.Format("{0}_{1}_{2}{3}", prefix, stamp, Guid.NewGuid().ToString("N").Substring(0, 6), ext));
        }

        private static int FindNextSequenceNumber(string folder, string prefix)
        {
            int maxNum = 0;
            try
            {
                string head = prefix + "_";
                string[] files = Directory.GetFiles(folder, head + "*.*");
                for (int i = 0; i < files.Length; i++)
                {
                    string name = Path.GetFileNameWithoutExtension(files[i]);
                    if (name != null && name.StartsWith(head, StringComparison.OrdinalIgnoreCase))
                    {
                        string tail = name.Substring(head.Length);
                        int parsed;
                        if (int.TryParse(tail, out parsed) && parsed > maxNum)
                        {
                            maxNum = parsed;
                        }
                    }
                }
            }
            catch
            {
            }

            return maxNum + 1;
        }

        private static void SaveJpeg(Bitmap bitmap, string path, long quality)
        {
            ImageCodecInfo jpgEncoder = null;
            ImageCodecInfo[] encoders = ImageCodecInfo.GetImageEncoders();
            for (int i = 0; i < encoders.Length; i++)
            {
                if (encoders[i].FormatID == ImageFormat.Jpeg.Guid)
                {
                    jpgEncoder = encoders[i];
                    break;
                }
            }

            if (jpgEncoder == null)
            {
                bitmap.Save(path, ImageFormat.Jpeg);
                return;
            }

            using (EncoderParameters encoderParams = new EncoderParameters(1))
            {
                encoderParams.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                bitmap.Save(path, jpgEncoder, encoderParams);
            }
        }
    }
}
