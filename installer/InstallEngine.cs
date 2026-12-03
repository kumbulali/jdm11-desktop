using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace Jdm11Control.Installer
{
    public class InstallOptions
    {
        public string InstallDir { get; set; }
        public bool CreateDesktopShortcut { get; set; }
        public bool CreateStartMenuShortcut { get; set; }
        public bool StartWithWindows { get; set; }
        public bool LaunchAfterInstall { get; set; }

        public InstallOptions()
        {
            InstallDir = InstallEngine.GetDefaultInstallDir();
            CreateDesktopShortcut = true;
            CreateStartMenuShortcut = true;
            StartWithWindows = true;
            LaunchAfterInstall = true;
        }
    }

    public static class InstallEngine
    {
        public const string AppDisplayName = "JDM11 Control";
        public const string AppVersion = "1.0.0";
        public const string PublisherName = "JamesDonkey JDM11 Community";
        public const string ExeFileName = "JDM11Control.exe";
        public const string UninstallerFileName = "Uninstall.exe";
        public const string UninstallKeySubPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\JDM11Control";
        public const string StartupRunKeySubPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string StartupValueName = "JDM11Control";
        public const string QuitEventName = @"Local\JDM11Control_SingleInstance_Quit";

        public static string GetProgramFiles64()
        {
            string pf64 = Environment.GetEnvironmentVariable("ProgramW6432");
            if (!string.IsNullOrEmpty(pf64)) return pf64;
            return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        }

        public static string GetDefaultInstallDir()
        {
            return Path.Combine(GetProgramFiles64(), "JDM11Control");
        }

        public static string NormalizeInstallDir(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return GetDefaultInstallDir();
            string trimmed = path.Trim().TrimEnd('\\', '/');
            if (trimmed.Length == 2 && trimmed[1] == ':') trimmed += "\\";
            return Path.GetFullPath(trimmed);
        }

        public static string BuildStartupCommand(string exePath)
        {
            return string.Format("\"{0}\" --minimized", exePath);
        }

        public static Stream OpenEmbeddedPayload()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            return asm.GetManifestResourceStream("JDM11Control.Payload.exe");
        }

        public static void StopRunningApp()
        {
            try
            {
                using (EventWaitHandle quitEvt = EventWaitHandle.OpenExisting(QuitEventName))
                {
                    quitEvt.Set();
                }
                Thread.Sleep(500);
            }
            catch { }

            try
            {
                Process[] procs = Process.GetProcessesByName("JDM11Control");
                for (int i = 0; i < procs.Length; i++)
                {
                    try
                    {
                        if (!procs[i].WaitForExit(1500))
                        {
                            procs[i].Kill();
                            procs[i].WaitForExit(2000);
                        }
                    }
                    catch { }
                    finally { procs[i].Dispose(); }
                }
            }
            catch { }
        }

        public static void Install(InstallOptions options, Stream payloadStream, string selfExePath, Action<int, string> reportProgress)
        {
            if (options == null) throw new ArgumentNullException("options");
            if (payloadStream == null) throw new InvalidOperationException("Embedded application payload not found.");

            string installDir = NormalizeInstallDir(options.InstallDir);
            string targetExe = Path.Combine(installDir, ExeFileName);
            string uninstallerExe = Path.Combine(installDir, UninstallerFileName);

            if (reportProgress != null) reportProgress(10, "Stopping running instances...");
            StopRunningApp();

            if (reportProgress != null) reportProgress(25, "Creating installation directory...");
            Directory.CreateDirectory(installDir);

            if (reportProgress != null) reportProgress(45, "Copying JDM11Control.exe...");
            long payloadBytes = 0;
            using (FileStream fs = new FileStream(targetExe, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                byte[] buffer = new byte[65536];
                int read;
                while ((read = payloadStream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    fs.Write(buffer, 0, read);
                    payloadBytes += read;
                }
            }

            if (reportProgress != null) reportProgress(65, "Copying uninstaller...");
            if (!string.IsNullOrEmpty(selfExePath) && File.Exists(selfExePath) &&
                !string.Equals(Path.GetFullPath(selfExePath), Path.GetFullPath(uninstallerExe), StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(selfExePath, uninstallerExe, true);
            }

            if (reportProgress != null) reportProgress(78, "Creating shortcuts...");
            string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "JDM11 Control.lnk");
            if (options.CreateDesktopShortcut)
            {
                CreateShortcut(desktopLnk, targetExe, "", installDir, targetExe + ",0", "JamesDonkey JDM11 Mouse Control");
            }

            string startMenuDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "JDM11 Control");
            if (options.CreateStartMenuShortcut)
            {
                Directory.CreateDirectory(startMenuDir);
                CreateShortcut(Path.Combine(startMenuDir, "JDM11 Control.lnk"), targetExe, "", installDir, targetExe + ",0", "JamesDonkey JDM11 Mouse Control");
                if (File.Exists(uninstallerExe))
                {
                    CreateShortcut(Path.Combine(startMenuDir, "Uninstall JDM11 Control.lnk"), uninstallerExe, "--uninstall", installDir, uninstallerExe + ",0", "Uninstall JDM11 Control");
                }
            }

            if (reportProgress != null) reportProgress(88, "Configuring background startup...");
            SetStartupEnabled(options.StartWithWindows, targetExe);

            if (reportProgress != null) reportProgress(95, "Registering in Windows Apps...");
            RegisterUninstallEntry(installDir, targetExe, uninstallerExe, payloadBytes);

            if (reportProgress != null) reportProgress(100, "Done");
        }

        public static void SetStartupEnabled(bool enabled, string exePath)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(StartupRunKeySubPath))
            {
                if (key == null) return;
                if (enabled)
                    key.SetValue(StartupValueName, BuildStartupCommand(exePath), RegistryValueKind.String);
                else if (key.GetValue(StartupValueName) != null)
                    key.DeleteValue(StartupValueName, false);
            }
        }

        private static void RegisterUninstallEntry(string installDir, string targetExe, string uninstallerExe, long payloadBytes)
        {
            using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (RegistryKey key = baseKey.CreateSubKey(UninstallKeySubPath))
            {
                if (key == null) return;
                key.SetValue("DisplayName", AppDisplayName, RegistryValueKind.String);
                key.SetValue("DisplayVersion", AppVersion, RegistryValueKind.String);
                key.SetValue("Publisher", PublisherName, RegistryValueKind.String);
                key.SetValue("DisplayIcon", targetExe + ",0", RegistryValueKind.String);
                key.SetValue("InstallLocation", installDir, RegistryValueKind.String);
                key.SetValue("UninstallString", string.Format("\"{0}\" --uninstall", uninstallerExe), RegistryValueKind.String);
                key.SetValue("QuietUninstallString", string.Format("\"{0}\" --uninstall --silent", uninstallerExe), RegistryValueKind.String);
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                key.SetValue("EstimatedSize", (int)Math.Max(1, payloadBytes / 1024), RegistryValueKind.DWord);
            }
        }

        public static string GetInstalledLocation()
        {
            try
            {
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey key = baseKey.OpenSubKey(UninstallKeySubPath, false))
                {
                    if (key != null)
                    {
                        string loc = key.GetValue("InstallLocation") as string;
                        if (!string.IsNullOrEmpty(loc)) return loc;
                    }
                }
            }
            catch { }
            return GetDefaultInstallDir();
        }

        public static void Uninstall(string installDir, bool removeUserData, string selfExePath, Action<int, string> reportProgress)
        {
            string targetDir = NormalizeInstallDir(installDir);

            if (reportProgress != null) reportProgress(15, "Stopping running instances...");
            StopRunningApp();

            if (reportProgress != null) reportProgress(35, "Removing shortcuts...");
            SafeDeleteFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "JDM11 Control.lnk"));
            SafeDeleteFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "JDM11 Control.lnk"));

            SafeDeleteDir(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "JDM11 Control"));
            SafeDeleteDir(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "JDM11 Control"));

            if (reportProgress != null) reportProgress(55, "Removing startup & registry entries...");
            SetStartupEnabled(false, null);
            try
            {
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                {
                    baseKey.DeleteSubKeyTree(UninstallKeySubPath, false);
                }
            }
            catch { }

            if (removeUserData)
            {
                if (reportProgress != null) reportProgress(70, "Removing user profile data...");
                string appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "JDM11Control");
                SafeDeleteDir(appDataDir);
            }

            if (reportProgress != null) reportProgress(85, "Removing program files...");
            string installedExe = Path.Combine(targetDir, ExeFileName);
            SafeDeleteFile(installedExe);

            string installedUninstaller = Path.Combine(targetDir, UninstallerFileName);
            bool runningInsideInstallDir = !string.IsNullOrEmpty(selfExePath) &&
                string.Equals(Path.GetDirectoryName(Path.GetFullPath(selfExePath)), Path.GetFullPath(targetDir), StringComparison.OrdinalIgnoreCase);

            if (runningInsideInstallDir)
            {
                ScheduleSelfDelete(selfExePath, targetDir);
            }
            else
            {
                SafeDeleteFile(installedUninstaller);
                TryRemoveEmptyDir(targetDir);
            }

            if (reportProgress != null) reportProgress(100, "Uninstall complete");
        }

        public static void LaunchInstalledApp(string installDir)
        {
            string exePath = Path.Combine(NormalizeInstallDir(installDir), ExeFileName);
            if (!File.Exists(exePath)) return;
            try
            {
                // Delegate to Windows Explorer shell so the app launches non-elevated in the user session
                ProcessStartInfo psi = new ProcessStartInfo("explorer.exe", "\"" + exePath + "\"");
                psi.UseShellExecute = false;
                Process.Start(psi);
            }
            catch
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo(exePath);
                    psi.UseShellExecute = true;
                    psi.WorkingDirectory = Path.GetDirectoryName(exePath);
                    Process.Start(psi);
                }
                catch { }
            }
        }

        private static void CreateShortcut(string shortcutPath, string targetPath, string arguments, string workingDir, string iconLocation, string description)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return;
            object shell = Activator.CreateInstance(shellType);
            try
            {
                object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
                scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, new object[] { arguments ?? "" });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workingDir ?? "" });
                scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { iconLocation ?? targetPath });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description ?? "" });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            }
            finally
            {
                try { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell); } catch { }
            }
        }

        private static void ScheduleSelfDelete(string exeToDelete, string dirToRemoveIfEmpty)
        {
            try
            {
                string cmdArgs = string.Format("/c ping 127.0.0.1 -n 3 > nul & del /f /q \"{0}\" & rmdir \"{1}\"", exeToDelete, dirToRemoveIfEmpty);
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", cmdArgs);
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                psi.WorkingDirectory = Path.GetTempPath();
                Process.Start(psi);
            }
            catch { }
        }

        private static void SafeDeleteFile(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }

        private static void SafeDeleteDir(string path)
        {
            try { if (Directory.Exists(path)) Directory.Delete(path, true); } catch { }
        }

        private static void TryRemoveEmptyDir(string path)
        {
            try
            {
                if (Directory.Exists(path) && Directory.GetFileSystemEntries(path).Length == 0)
                    Directory.Delete(path, false);
            }
            catch { }
        }
    }
}
