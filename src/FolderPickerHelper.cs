using System;
using System.IO;
using System.Windows.Forms;

namespace QuickSnap
{
    internal static class FolderPickerHelper
    {
        private const string PlaceholderName = "选择此文件夹";

        public static string PickFolder(IWin32Window owner, string initialPath, string title)
        {
            try
            {
                using (OpenFileDialog dialog = new OpenFileDialog())
                {
                    dialog.Title = string.IsNullOrEmpty(title) ? "选择截图保存文件夹" : title;
                    dialog.ValidateNames = false;
                    dialog.CheckFileExists = false;
                    dialog.CheckPathExists = true;
                    dialog.DereferenceLinks = true;
                    dialog.RestoreDirectory = true;
                    dialog.Filter = "文件夹|*.this_is_a_folder";
                    dialog.FileName = PlaceholderName;

                    if (!string.IsNullOrEmpty(initialPath) && Directory.Exists(initialPath))
                    {
                        dialog.InitialDirectory = initialPath;
                    }

                    if (dialog.ShowDialog(owner) == DialogResult.OK && !string.IsNullOrEmpty(dialog.FileName))
                    {
                        string selected = dialog.FileName.Trim();
                        if (Directory.Exists(selected))
                        {
                            return selected;
                        }

                        string dir = Path.GetDirectoryName(selected);
                        if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                        {
                            return dir;
                        }
                    }

                    return null;
                }
            }
            catch
            {
                using (FolderBrowserDialog fallback = new FolderBrowserDialog())
                {
                    fallback.Description = string.IsNullOrEmpty(title) ? "选择截图保存文件夹" : title;
                    fallback.ShowNewFolderButton = true;
                    if (!string.IsNullOrEmpty(initialPath) && Directory.Exists(initialPath))
                    {
                        fallback.SelectedPath = initialPath;
                    }

                    if (fallback.ShowDialog(owner) == DialogResult.OK && !string.IsNullOrEmpty(fallback.SelectedPath))
                    {
                        return fallback.SelectedPath;
                    }
                    return null;
                }
            }
        }
    }
}
