namespace ORIO.Core.Domain.Enums;

public enum ConnectionType
{
    DirectSerial = 1,
    SerialMirror = 2,
    SerialToTcpClient = 3,
    SerialToTcpServer = 4,
    HardwareTap = 5
}

public enum DeviceStatus
{
    Unconfigured = 0,
    Disconnected = 1,
    Connecting = 2,
    Connected = 3,
    Receiving = 4,
    NoData = 5,
    PortConflict = 6,
    Error = 7
}

public enum FramingMode
{
    Cr = 1,
    Lf = 2,
    CrLf = 3,
    StxEtx = 4,
    FixedLength = 5,
    IdleTimeout = 6,
    Custom = 7
}

public enum IdentifierType
{
    SampleId = 1,
    PatientId = 2,
    SpecimenId = 3,
    Barcode = 4,
    AccessionNumber = 5
}

public enum ParseStatus
{
    Success = 1,
    Unparsed = 2,
    NeedsConfiguration = 3,
    InvalidIdentifier = 4,
    ParseError = 5
}

public enum DuplicateStatus
{
    Unique = 1,
    DuplicateInWindow = 2,
    RepeatHistorical = 3
}

public enum ConnectionEventType
{
    Connected = 1,
    Disconnected = 2,
    Reconnected = 3,
    PortConflict = 4,
    Timeout = 5,
    HardwareError = 6
}

public enum LogSeverity
{
    Info = 1,
    Warning = 2,
    Error = 3,
    Critical = 4
}
