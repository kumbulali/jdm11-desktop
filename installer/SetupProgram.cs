using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Jdm11Control.Installer
{
    internal static class SetupProgram
    {
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static int Main(string[] args)
        {
            bool uninstall = false;
            bool silent = false;
            InstallOptions opts = new InstallOptions();
            string uninstallDir = null;
            bool removeData = false;

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string a = (args[i] ?? "").Trim();
                    if (string.Equals(a, "--uninstall", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "/uninstall", StringComparison.OrdinalIgnoreCase))
                    {
                        uninstall = true;
                    }
                    else if (string.Equals(a, "--silent", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(a, "/silent", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(a, "/S", StringComparison.OrdinalIgnoreCase))
                    {
                        silent = true;
                    }
                    else if (a.StartsWith("--dir=", StringComparison.OrdinalIgnoreCase))
                    {
                        opts.InstallDir = a.Substring(6).Trim('"');
                        uninstallDir = opts.InstallDir;
                    }
                    else if (a.StartsWith("--desktop=", StringComparison.OrdinalIgnoreCase))
                    {
                        opts.CreateDesktopShortcut = a.EndsWith("1") || a.EndsWith("true", StringComparison.OrdinalIgnoreCase);
                    }
                    else if (a.StartsWith("--startmenu=", StringComparison.OrdinalIgnoreCase))
                    {
                        opts.CreateStartMenuShortcut = a.EndsWith("1") || a.EndsWith("true", StringComparison.OrdinalIgnoreCase);
                    }
                    else if (a.StartsWith("--startup=", StringComparison.OrdinalIgnoreCase))
                    {
                        opts.StartWithWindows = a.EndsWith("1") || a.EndsWith("true", StringComparison.OrdinalIgnoreCase);
                    }
                    else if (a.StartsWith("--launch=", StringComparison.OrdinalIgnoreCase))
                    {
                        opts.LaunchAfterInstall = a.EndsWith("1") || a.EndsWith("true", StringComparison.OrdinalIgnoreCase);
                    }
                    else if (a.StartsWith("--remove-data=", StringComparison.OrdinalIgnoreCase))
                    {
                        removeData = a.EndsWith("1") || a.EndsWith("true", StringComparison.OrdinalIgnoreCase);
                    }
                }
            }

            if (silent)
            {
                if (uninstall)
                {
                    string targetDir = string.IsNullOrEmpty(uninstallDir) ? InstallEngine.GetInstalledLocation() : uninstallDir;
                    InstallEngine.Uninstall(targetDir, removeData, Application.ExecutablePath, null);
                }
                else
                {
                    using (Stream payload = InstallEngine.OpenEmbeddedPayload())
                    {
                        InstallEngine.Install(opts, payload, Application.ExecutablePath, null);
                    }
                    if (opts.LaunchAfterInstall)
                        InstallEngine.LaunchInstalledApp(opts.InstallDir);
                }
                return 0;
            }

            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (SetupForm form = new SetupForm(uninstall, uninstallDir))
            {
                Application.Run(form);
            }
            return 0;
        }
    }
}
