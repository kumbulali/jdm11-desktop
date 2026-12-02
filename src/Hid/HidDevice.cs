using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Jdm11Control.Protocol;
using Microsoft.Win32.SafeHandles;

namespace Jdm11Control.Hid
{
    public class HidDeviceInfo
    {
        public string DevicePath { get; set; }
        public int VendorId { get; set; }
        public int ProductId { get; set; }
        public ushort UsagePage { get; set; }
        public ushort Usage { get; set; }
        public int InputReportByteLength { get; set; }
        public int OutputReportByteLength { get; set; }
        public string ProductName { get; set; }
        public bool IsWired
        {
            get { return VendorId == Jdm11Constants.VendorIdWired; }
        }

        public override string ToString()
        {
            return string.Format("{0} ({1})", ProductName ?? "JDM11", IsWired ? "USB" : "2.4G");
        }
    }

    public class HidDevice : IHidTransport, IDisposable
    {
        private readonly HidDeviceInfo _info;
        private SafeFileHandle _handle;
        private Thread _readThread;
        private volatile bool _running;
        private readonly BlockingCollection<byte[]> _replyQueue = new BlockingCollection<byte[]>(64);
        private readonly object _writeLock = new object();
        private volatile bool _disposed;

        public string DevicePath { get { return _info.DevicePath; } }
        public int VendorId { get { return _info.VendorId; } }
        public int ProductId { get { return _info.ProductId; } }
        public string ProductName { get { return _info.ProductName ?? "JDM11"; } }
        public bool IsConnected { get { return !_disposed && _running && _handle != null && !_handle.IsInvalid && !_handle.IsClosed; } }

        public event Action<byte[]> InputReportReceived;

        private HidDevice(HidDeviceInfo info, SafeFileHandle handle)
        {
            _info = info;
            _handle = handle;
            _running = true;
            _readThread = new Thread(ReadLoop);
            _readThread.IsBackground = true;
            _readThread.Name = "Jdm11HidReader";
            _readThread.Start();
        }

        public static bool MatchesJdm11Filter(int vendorId, int productId, ushort usagePage, ushort usage)
        {
            if (usagePage != Jdm11Constants.UsagePageVendor || usage != Jdm11Constants.UsageVendor)
                return false;

            if (vendorId == Jdm11Constants.VendorIdWired || vendorId == Jdm11Constants.VendorIdDongle)
                return productId == Jdm11Constants.ProductIdJdm11;

            if (vendorId == Jdm11Constants.VendorIdFallback)
                return true;

            return false;
        }

        public static bool IsCommandReplyReport(byte[] payload)
        {
            if (payload == null || payload.Length < 2) return false;
            if (payload[0] == 0xAA && (payload[1] == 0xFA || payload[1] == 0x30 || payload[1] == 0xED))
                return false;
            return true;
        }

        public static void AllocateUnmanagedOverlapped(int bufferLength, IntPtr eventHandle, out IntPtr ovPtr, out IntPtr bufPtr)
        {
            int ovSize = Marshal.SizeOf(typeof(NativeMethods.OVERLAPPED));
            ovPtr = Marshal.AllocHGlobal(ovSize);
            bufPtr = Marshal.AllocHGlobal(bufferLength);
            for (int i = 0; i < ovSize; i++) Marshal.WriteByte(ovPtr, i, 0);
            for (int i = 0; i < bufferLength; i++) Marshal.WriteByte(bufPtr, i, 0);
            IntPtr hEvtOffset = Marshal.OffsetOf(typeof(NativeMethods.OVERLAPPED), "hEvent");
            Marshal.WriteIntPtr(ovPtr, hEvtOffset.ToInt32(), eventHandle);
        }

        public static void FreeUnmanagedOverlapped(IntPtr ovPtr, IntPtr bufPtr)
        {
            if (bufPtr != IntPtr.Zero) Marshal.FreeHGlobal(bufPtr);
            if (ovPtr != IntPtr.Zero) Marshal.FreeHGlobal(ovPtr);
        }

        public static List<HidDeviceInfo> EnumerateMatchingDevices()
        {
            List<HidDeviceInfo> results = new List<HidDeviceInfo>();
            Guid hidGuid;
            NativeMethods.HidD_GetHidGuid(out hidGuid);

            IntPtr devInfoSet = NativeMethods.SetupDiGetClassDevs(
                ref hidGuid,
                IntPtr.Zero,
                IntPtr.Zero,
                NativeMethods.DIGCF_PRESENT | NativeMethods.DIGCF_DEVICEINTERFACE);

            if (devInfoSet == IntPtr.Zero || devInfoSet == new IntPtr(-1))
                return results;

            try
            {
                NativeMethods.SP_DEVICE_INTERFACE_DATA ifData = new NativeMethods.SP_DEVICE_INTERFACE_DATA();
                ifData.cbSize = Marshal.SizeOf(typeof(NativeMethods.SP_DEVICE_INTERFACE_DATA));

                int index = 0;
                while (NativeMethods.SetupDiEnumDeviceInterfaces(devInfoSet, IntPtr.Zero, ref hidGuid, index, ref ifData))
                {
                    index++;
                    int requiredSize = 0;
                    NativeMethods.SetupDiGetDeviceInterfaceDetail(devInfoSet, ref ifData, IntPtr.Zero, 0, out requiredSize, IntPtr.Zero);
                    if (requiredSize <= 0) continue;

                    IntPtr detailBuf = Marshal.AllocHGlobal(requiredSize);
                    try
                    {
                        Marshal.WriteInt32(detailBuf, IntPtr.Size == 8 ? 8 : 6);
                        int outSize;
                        if (!NativeMethods.SetupDiGetDeviceInterfaceDetail(devInfoSet, ref ifData, detailBuf, requiredSize, out outSize, IntPtr.Zero))
                            continue;

                        IntPtr strPtr = new IntPtr(detailBuf.ToInt64() + 4);
                        string devicePath = Marshal.PtrToStringUni(strPtr);
                        if (string.IsNullOrEmpty(devicePath)) continue;

                        HidDeviceInfo info = ProbeDevice(devicePath);
                        if (info != null && MatchesJdm11Filter(info.VendorId, info.ProductId, info.UsagePage, info.Usage))
                        {
                            results.Add(info);
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(detailBuf);
                    }
                }
            }
            finally
            {
                NativeMethods.SetupDiDestroyDeviceInfoList(devInfoSet);
            }

            results.Sort(delegate(HidDeviceInfo a, HidDeviceInfo b)
            {
                return a.VendorId.CompareTo(b.VendorId);
            });
            return results;
        }

        private static HidDeviceInfo ProbeDevice(string devicePath)
        {
            using (SafeFileHandle h = NativeMethods.CreateFile(
                devicePath,
                0,
                NativeMethods.FILE_SHARE_READ | NativeMethods.FILE_SHARE_WRITE,
                IntPtr.Zero,
                NativeMethods.OPEN_EXISTING,
                0,
                IntPtr.Zero))
            {
                if (h == null || h.IsInvalid) return null;

                NativeMethods.HIDD_ATTRIBUTES attrs = new NativeMethods.HIDD_ATTRIBUTES();
                attrs.Size = Marshal.SizeOf(typeof(NativeMethods.HIDD_ATTRIBUTES));
                if (!NativeMethods.HidD_GetAttributes(h, ref attrs)) return null;

                IntPtr preparsed;
                if (!NativeMethods.HidD_GetPreparsedData(h, out preparsed)) return null;
                try
                {
                    NativeMethods.HIDP_CAPS caps;
                    int status = NativeMethods.HidP_GetCaps(preparsed, out caps);
                    if (status < 0) return null;

                    StringBuilder nameBuf = new StringBuilder(256);
                    string prodName = "JDM11";
                    if (NativeMethods.HidD_GetProductString(h, nameBuf, nameBuf.Capacity))
                    {
                        string raw = nameBuf.ToString().Trim();
                        if (!string.IsNullOrEmpty(raw))
                        {
                            prodName = raw.Contains("USB DONGLE") ? "USB DONGLE" : raw;
                        }
                    }

                    return new HidDeviceInfo
                    {
                        DevicePath = devicePath,
                        VendorId = attrs.VendorID,
                        ProductId = attrs.ProductID,
                        UsagePage = caps.UsagePage,
                        Usage = caps.Usage,
                        InputReportByteLength = caps.InputReportByteLength,
                        OutputReportByteLength = caps.OutputReportByteLength,
                        ProductName = prodName
                    };
                }
                finally
                {
                    NativeMethods.HidD_FreePreparsedData(preparsed);
                }
            }
        }

        public static HidDevice Open(HidDeviceInfo info)
        {
            if (info == null) throw new ArgumentNullException("info");
            SafeFileHandle h = NativeMethods.CreateFile(
                info.DevicePath,
                NativeMethods.GENERIC_READ | NativeMethods.GENERIC_WRITE,
                NativeMethods.FILE_SHARE_READ | NativeMethods.FILE_SHARE_WRITE,
                IntPtr.Zero,
                NativeMethods.OPEN_EXISTING,
                NativeMethods.FILE_FLAG_OVERLAPPED,
                IntPtr.Zero);

            if (h == null || h.IsInvalid)
            {
                int err = Marshal.GetLastWin32Error();
                throw new InvalidOperationException("Failed to open HID device (Win32 error " + err + ")");
            }
            return new HidDevice(info, h);
        }

        public bool WriteReport(byte[] report65, out string error)
        {
            error = null;
            if (!IsConnected)
            {
                error = "Device not connected";
                return false;
            }

            int outLen = _info.OutputReportByteLength > 0 ? _info.OutputReportByteLength : 65;

            lock (_writeLock)
            {
                if (!IsConnected)
                {
                    error = "Device not connected";
                    return false;
                }

                byte[] stale;
                while (!_disposed && _replyQueue.TryTake(out stale)) { }

                using (ManualResetEvent evt = new ManualResetEvent(false))
                {
                    IntPtr ovPtr, bufPtr;
                    AllocateUnmanagedOverlapped(outLen, evt.SafeWaitHandle.DangerousGetHandle(), out ovPtr, out bufPtr);
                    try
                    {
                        if (report65 != null)
                        {
                            Marshal.Copy(report65, 0, bufPtr, Math.Min(outLen, report65.Length));
                        }

                        int written = 0;
                        bool ok = NativeMethods.WriteFile(_handle, bufPtr, outLen, out written, ovPtr);
                        if (!ok)
                        {
                            int err = Marshal.GetLastWin32Error();
                            if (err != NativeMethods.ERROR_IO_PENDING)
                            {
                                error = "WriteFile failed (Win32 error " + err + ")";
                                return false;
                            }
                            if (!evt.WaitOne(1000))
                            {
                                NativeMethods.CancelIoEx(_handle, ovPtr);
                                int cancelledBytes;
                                NativeMethods.GetOverlappedResult(_handle, ovPtr, out cancelledBytes, true);
                                error = "WriteFile timed out";
                                return false;
                            }
                            if (!NativeMethods.GetOverlappedResult(_handle, ovPtr, out written, false))
                            {
                                error = "GetOverlappedResult failed (Win32 error " + Marshal.GetLastWin32Error() + ")";
                                return false;
                            }
                        }
                        return true;
                    }
                    finally
                    {
                        FreeUnmanagedOverlapped(ovPtr, bufPtr);
                    }
                }
            }
        }

        public byte[] ReadNextInputReport(int timeoutMs)
        {
            if (_disposed) return new byte[0];
            try
            {
                byte[] report;
                if (_replyQueue.TryTake(out report, timeoutMs))
                    return report;
            }
            catch (ObjectDisposedException) { }
            return new byte[0];
        }

        private void ReadLoop()
        {
            int inLen = _info.InputReportByteLength > 0 ? _info.InputReportByteLength : 65;
            byte[] managedCopy = new byte[inLen];

            using (ManualResetEvent evt = new ManualResetEvent(false))
            {
                IntPtr ovPtr, bufPtr;
                AllocateUnmanagedOverlapped(inLen, evt.SafeWaitHandle.DangerousGetHandle(), out ovPtr, out bufPtr);
                try
                {
                    IntPtr hEvtOffset = Marshal.OffsetOf(typeof(NativeMethods.OVERLAPPED), "hEvent");
                    int ovSize = Marshal.SizeOf(typeof(NativeMethods.OVERLAPPED));

                    while (_running && _handle != null && !_handle.IsInvalid && !_handle.IsClosed)
                    {
                        evt.Reset();
                        for (int i = 0; i < ovSize; i++) Marshal.WriteByte(ovPtr, i, 0);
                        Marshal.WriteIntPtr(ovPtr, hEvtOffset.ToInt32(), evt.SafeWaitHandle.DangerousGetHandle());

                        int bytesRead = 0;
                        bool ok = NativeMethods.ReadFile(_handle, bufPtr, inLen, out bytesRead, ovPtr);
                        if (!ok)
                        {
                            int err = Marshal.GetLastWin32Error();
                            if (err != NativeMethods.ERROR_IO_PENDING)
                            {
                                _running = false;
                                break;
                            }
                            evt.WaitOne();
                            if (!_running)
                            {
                                int dummy;
                                NativeMethods.CancelIoEx(_handle, ovPtr);
                                NativeMethods.GetOverlappedResult(_handle, ovPtr, out dummy, true);
                                break;
                            }
                            if (!NativeMethods.GetOverlappedResult(_handle, ovPtr, out bytesRead, false))
                            {
                                _running = false;
                                break;
                            }
                        }

                        if (bytesRead > 1)
                        {
                            Marshal.Copy(bufPtr, managedCopy, 0, bytesRead);
                            int payloadLen = bytesRead - 1;
                            byte[] payload = new byte[payloadLen];
                            Buffer.BlockCopy(managedCopy, 1, payload, 0, payloadLen);

                            Action<byte[]> handler = InputReportReceived;
                            if (handler != null) handler(payload);

                            if (!_disposed && IsCommandReplyReport(payload))
                            {
                                try
                                {
                                    if (_replyQueue.Count >= 60)
                                    {
                                        byte[] dropped;
                                        _replyQueue.TryTake(out dropped);
                                    }
                                    _replyQueue.Add(payload);
                                }
                                catch (ObjectDisposedException) { break; }
                            }
                        }
                    }
                }
                finally
                {
                    FreeUnmanagedOverlapped(ovPtr, bufPtr);
                }
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _running = false;
            try
            {
                if (_handle != null && !_handle.IsInvalid && !_handle.IsClosed)
                {
                    NativeMethods.CancelIoEx(_handle, IntPtr.Zero);
                }
            }
            catch { }
            try
            {
                if (_readThread != null && _readThread.IsAlive)
                    _readThread.Join(1000);
            }
            catch { }
            try
            {
                if (_handle != null && !_handle.IsInvalid && !_handle.IsClosed)
                {
                    _handle.Close();
                }
            }
            catch { }
            if (_readThread == null || !_readThread.IsAlive)
            {
                _replyQueue.Dispose();
            }
        }
    }
}
