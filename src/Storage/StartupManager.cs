using System;
using System.IO;
using Microsoft.Win32;

namespace Jdm11Control.Storage
{
    public interface IStartupStore
    {
        string ReadValue(string name);
        void WriteValue(string name, string value);
        void DeleteValue(string name);
    }

    public sealed class RegistryStartupStore : IStartupStore
    {
        private readonly string _runKeyPath;

        public RegistryStartupStore(string runKeyPath = StartupManager.DefaultRunKeyPath)
        {
            _runKeyPath = runKeyPath;
        }

        public string ReadValue(string name)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(_runKeyPath, false))
                {
                    return key != null ? (key.GetValue(name) as string) : null;
                }
            }
            catch
            {
                return null;
            }
        }

        public void WriteValue(string name, string value)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(_runKeyPath))
            {
                if (key != null) key.SetValue(name, value, RegistryValueKind.String);
            }
        }

        public void DeleteValue(string name)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(_runKeyPath))
            {
                if (key != null && key.GetValue(name) != null)
                    key.DeleteValue(name, false);
            }
        }
    }

    public static class StartupManager
    {
        public const string DefaultRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string ValueName = "JDM11Control";

        public static string BuildStartupCommand(string exePath)
        {
            if (string.IsNullOrEmpty(exePath)) throw new ArgumentNullException("exePath");
            return string.Format("\"{0}\" --minimized", exePath);
        }

        public static bool IsEnabled(IStartupStore store = null)
        {
            IStartupStore target = store ?? new RegistryStartupStore();
            string val = target.ReadValue(ValueName);
            return !string.IsNullOrWhiteSpace(val);
        }

        public static void SetEnabled(bool enabled, string exePath = null, IStartupStore store = null)
        {
            IStartupStore target = store ?? new RegistryStartupStore();
            if (enabled)
            {
                string exe = string.IsNullOrEmpty(exePath)
                    ? System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName
                    : Path.GetFullPath(exePath);
                target.WriteValue(ValueName, BuildStartupCommand(exe));
            }
            else
            {
                target.DeleteValue(ValueName);
            }
        }
    }
}
