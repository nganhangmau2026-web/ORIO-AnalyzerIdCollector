using ORIO.Communication.Transports;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;

namespace ORIO.Communication.Factory;

public sealed class TransportFactory : ITransportFactory
{
    private readonly TimeProvider _timeProvider;

    public TransportFactory(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public ITransportChannel CreateChannel(DeviceConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        return configuration.ConnectionType switch
        {
            ConnectionType.SerialToTcpClient => new TcpClientTransport(configuration, _timeProvider),
            ConnectionType.SerialToTcpServer => new TcpServerTransport(configuration, _timeProvider),
            ConnectionType.DirectSerial
                or ConnectionType.SerialMirror
                or ConnectionType.HardwareTap => new DirectSerialTransport(configuration, _timeProvider),
            _ => new DirectSerialTransport(configuration, _timeProvider)
        };
    }
}
