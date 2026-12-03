using System;
using System.Threading;
using System.Windows.Forms;
using Jdm11Control.Hid;
using Jdm11Control.Storage;
using Jdm11Control.UI;

namespace Jdm11Control
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool startMinimized = false;
            bool quitExisting = false;

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string a = (args[i] ?? "").Trim();
                    if (string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "/minimized", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase))
                    {
                        startMinimized = true;
                    }
                    else if (string.Equals(a, "--quit", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(a, "/quit", StringComparison.OrdinalIgnoreCase))
                    {
                        quitExisting = true;
                    }
                }
            }

            if (quitExisting)
            {
                SingleInstanceManager.SendCommand("QUIT", 1200);
                return;
            }

            try { NativeMethods.SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            using (SingleInstanceManager singleInstance = new SingleInstanceManager())
            {
                if (!singleInstance.IsFirstInstance)
                {
                    if (!startMinimized)
                        SingleInstanceManager.SendCommand("SHOW", 1200);
                    return;
                }

                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
                {
                    MessageBox.Show(e.Exception.Message, "JDM11Control Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                };
                AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
                {
                    Exception ex = e.ExceptionObject as Exception;
                    if (ex != null)
                        MessageBox.Show(ex.Message, "JDM11Control Fatal Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                };

                using (MainForm form = new MainForm(startMinimized))
                {
                    singleInstance.StartListening(delegate(string cmd)
                    {
                        if (string.Equals(cmd, "SHOW", StringComparison.OrdinalIgnoreCase))
                            form.RestoreFromTray();
                        else if (string.Equals(cmd, "QUIT", StringComparison.OrdinalIgnoreCase))
                            form.ExitApplication();
                    });

                    Application.Run(form);
                }
            }
        }
    }
}
