using ORIO.Core.Domain.Enums;

namespace ORIO.Core.Domain.Entities;

public sealed class DeviceConfiguration
{
    public Guid DeviceId { get; set; } = Guid.NewGuid();
    public string DeviceCode { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public string Manufacturer { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;

    public ConnectionType ConnectionType { get; set; } = ConnectionType.DirectSerial;
    public string PortName { get; set; } = string.Empty;
    public string? HardwareSignature { get; set; }

    public int BaudRate { get; set; } = 9600;
    public int DataBits { get; set; } = 8;
    public string Parity { get; set; } = "None";
    public string StopBits { get; set; } = "One";
    public string Handshake { get; set; } = "None";
    public string EncodingName { get; set; } = "ASCII";
    public bool DtrEnable { get; set; }
    public bool RtsEnable { get; set; }
    public int ReadTimeoutMs { get; set; } = 1000;

    public string? TcpHost { get; set; }
    public int? TcpPort { get; set; }

    public Guid? ParserProfileId { get; set; }
    public IdentifierType TargetIdentifierType { get; set; } = IdentifierType.SampleId;
    public int DuplicateWindowSeconds { get; set; } = 300;
    public bool IsEnabled { get; set; } = true;

    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
