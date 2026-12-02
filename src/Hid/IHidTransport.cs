using System;

namespace Jdm11Control.Hid
{
    public interface IHidTransport
    {
        int VendorId { get; }
        int ProductId { get; }
        string ProductName { get; }
        bool IsConnected { get; }

        event Action<byte[]> InputReportReceived;

        bool WriteReport(byte[] report65, out string error);
        byte[] ReadNextInputReport(int timeoutMs);
    }
}
