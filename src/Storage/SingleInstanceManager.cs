using System;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;

namespace Jdm11Control.Storage
{
    public sealed class SingleInstanceManager : IDisposable
    {
        public const string DefaultBaseName = @"Local\JDM11Control_SingleInstance";

        private readonly string _baseName;
        private Mutex _mutex;
        private bool _ownsMutex;
        private EventWaitHandle _showEvent;
        private EventWaitHandle _quitEvent;
        private ManualResetEvent _stopEvent;
        private Thread _listenerThread;
        private Action<string> _onCommand;

        public bool IsFirstInstance
        {
            get { return _ownsMutex; }
        }

        public SingleInstanceManager(string baseName = DefaultBaseName)
        {
            _baseName = string.IsNullOrEmpty(baseName) ? DefaultBaseName : baseName;
            bool createdNew;
            _mutex = new Mutex(true, _baseName + "_Mutex", out createdNew);
            _ownsMutex = createdNew;
        }

        public void StartListening(Action<string> onCommand)
        {
            if (!_ownsMutex || _listenerThread != null) return;
            _onCommand = onCommand;
            _stopEvent = new ManualResetEvent(false);
            _showEvent = CreateNamedEvent(_baseName + "_Show");
            _quitEvent = CreateNamedEvent(_baseName + "_Quit");

            _listenerThread = new Thread(ListenLoop);
            _listenerThread.IsBackground = true;
            _listenerThread.Name = "JDM11Control-IPC";
            _listenerThread.Start();
        }

        private static EventWaitHandle CreateNamedEvent(string name)
        {
            try
            {
                EventWaitHandleSecurity sec = new EventWaitHandleSecurity();
                WindowsIdentity current = WindowsIdentity.GetCurrent();
                if (current != null && current.User != null)
                    sec.AddAccessRule(new EventWaitHandleAccessRule(current.User, EventWaitHandleRights.FullControl, AccessControlType.Allow));
                SecurityIdentifier admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
                sec.AddAccessRule(new EventWaitHandleAccessRule(admins, EventWaitHandleRights.FullControl, AccessControlType.Allow));
                bool created;
                return new EventWaitHandle(false, EventResetMode.AutoReset, name, out created, sec);
            }
            catch
            {
                return new EventWaitHandle(false, EventResetMode.AutoReset, name);
            }
        }

        private void ListenLoop()
        {
            WaitHandle[] handles = new WaitHandle[] { _stopEvent, _showEvent, _quitEvent };
            while (true)
            {
                int idx;
                try
                {
                    idx = WaitHandle.WaitAny(handles);
                }
                catch
                {
                    break;
                }

                if (idx == 0) break;
                Action<string> cb = _onCommand;
                if (cb != null)
                {
                    if (idx == 1) cb("SHOW");
                    else if (idx == 2) cb("QUIT");
                }
            }
        }

        public static bool SendCommand(string command, int timeoutMs = 800, string baseName = DefaultBaseName)
        {
            try
            {
                string targetBase = string.IsNullOrEmpty(baseName) ? DefaultBaseName : baseName;
                string suffix = string.Equals(command, "QUIT", StringComparison.OrdinalIgnoreCase) ? "_Quit" : "_Show";
                using (EventWaitHandle evt = EventWaitHandle.OpenExisting(targetBase + suffix))
                {
                    evt.Set();
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        public void Dispose()
        {
            if (_stopEvent != null)
            {
                try { _stopEvent.Set(); } catch { }
            }
            if (_listenerThread != null)
            {
                try { _listenerThread.Join(300); } catch { }
                _listenerThread = null;
            }
            if (_showEvent != null) { try { _showEvent.Dispose(); } catch { } _showEvent = null; }
            if (_quitEvent != null) { try { _quitEvent.Dispose(); } catch { } _quitEvent = null; }
            if (_stopEvent != null) { try { _stopEvent.Dispose(); } catch { } _stopEvent = null; }

            if (_ownsMutex && _mutex != null)
            {
                try { _mutex.ReleaseMutex(); } catch { }
            }
            if (_mutex != null)
            {
                try { _mutex.Dispose(); } catch { }
                _mutex = null;
            }
            _ownsMutex = false;
        }
    }
}
