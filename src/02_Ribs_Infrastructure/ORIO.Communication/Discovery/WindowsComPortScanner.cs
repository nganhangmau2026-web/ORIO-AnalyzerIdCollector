using System.IO.Ports;
using ORIO.Core.Contracts;

namespace ORIO.Communication.Discovery;

/// <summary>
/// Quét danh sách cổng COM hiện có và kiểm tra thụ động xem cổng có đang bị ứng dụng khác chiếm dụng hay không.
/// Không bao giờ ghi dữ liệu vào cổng COM.
/// </summary>
public sealed class WindowsComPortScanner : IComPortScanner
{
    public Task<IReadOnlyList<ComPortInfo>> ScanAvailablePortsAsync(CancellationToken cancellationToken)
    {
        return Task.Run<IReadOnlyList<ComPortInfo>>(() =>
        {
            string[] portNames = SerialPort.GetPortNames()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            List<ComPortInfo> results = [];

            foreach (string portName in portNames)
            {
                cancellationToken.ThrowIfCancellationRequested();
                bool inUse = ProbePortInUse(portName);
                string label = inUse ? $"{portName} (Đang bị ứng dụng khác sử dụng)" : $"{portName} (Sẵn sàng)";
                results.Add(new ComPortInfo(portName, label, null, inUse));
            }

            return results;
        }, cancellationToken);
    }

    public Task<bool> IsPortInUseAsync(string portName, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(portName))
        {
            return Task.FromResult(false);
        }

        return Task.Run(() => ProbePortInUse(portName.Trim().ToUpperInvariant()), cancellationToken);
    }

    private static bool ProbePortInUse(string portName)
    {
        try
        {
            using var port = new SerialPort(portName);
            port.Open();
            port.Close();
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
