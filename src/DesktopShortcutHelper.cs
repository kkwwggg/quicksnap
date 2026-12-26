using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace QuickSnap
{
    internal static class DesktopShortcutHelper
    {
        public static bool CreateDesktopShortcut(out string shortcutPath, out string errorMessage)
        {
            shortcutPath = "";
            errorMessage = "";

            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                shortcutPath = Path.Combine(desktop, "QuickSnap 快截.lnk");

                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null)
                {
                    errorMessage = "系统未找到 WScript.Shell 组件。";
                    return false;
                }

                object shell = Activator.CreateInstance(shellType);
                object shortcut = shellType.InvokeMember(
                    "CreateShortcut",
                    BindingFlags.InvokeMethod,
                    null,
                    shell,
                    new object[] { shortcutPath });

                Type shortcutType = shortcut.GetType();
                string exePath = Application.ExecutablePath;
                string workDir = Path.GetDirectoryName(exePath);

                shortcutType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { exePath });
                shortcutType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workDir });
                shortcutType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { exePath + ",0" });
                shortcutType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { "QuickSnap 快速指定目录截图工具" });
                shortcutType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);

                return File.Exists(shortcutPath);
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }
    }
}
