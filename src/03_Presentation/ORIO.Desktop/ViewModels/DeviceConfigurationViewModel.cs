using System.IO;
using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;
using ORIO.Core.Shared;
using ORIO.Desktop.Services;

namespace ORIO.Desktop.ViewModels;

public sealed class DeviceConfigurationViewModel : ObservableObject
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDbBackupService _backupService;
    private readonly IComPortScanner _comPortScanner;
    private readonly SimulatorPresetSeeder _presetSeeder;
    private readonly TimeProvider _timeProvider;

    private DeviceConfiguration? _selectedDevice;
    private Guid? _editingDeviceId;
    private string _deviceCode = string.Empty;
    private string _deviceName = string.Empty;
    private string _manufacturer = string.Empty;
    private string _model = string.Empty;
    private ConnectionType _connectionType = ConnectionType.DirectSerial;
    private string _portName = "COM1";
    private int _baudRate = 9600;
    private int _dataBits = 8;
    private string _parity = "None";
    private string _stopBits = "One";
    private string _handshake = "None";
    private string _encodingName = "ASCII";
    private bool _dtrEnable;
    private bool _rtsEnable;
    private int _readTimeoutMs = 1000;
    private string _tcpHost = string.Empty;
    private string _tcpPortText = string.Empty;
    private ParserProfile? _selectedParserProfile;
    private IdentifierType _targetIdentifierType = IdentifierType.SampleId;
    private int _duplicateWindowSeconds = 300;
    private bool _isEnabled = true;

    private string _statusMessage = "Sẵn sàng quản lý cấu hình thiết bị xét nghiệm.";
    private string _portScanSummary = "Bấm 'Quét cổng COM' để phát hiện cổng khả dụng và cảnh báo xung đột.";

    public DeviceConfigurationViewModel(
        IServiceScopeFactory scopeFactory,
        IDbBackupService backupService,
        IComPortScanner comPortScanner,
        SimulatorPresetSeeder presetSeeder,
        TimeProvider timeProvider)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _backupService = backupService ?? throw new ArgumentNullException(nameof(backupService));
        _comPortScanner = comPortScanner ?? throw new ArgumentNullException(nameof(comPortScanner));
        _presetSeeder = presetSeeder ?? throw new ArgumentNullException(nameof(presetSeeder));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

        Devices = [];
        AvailableProfiles = [];
        ScannedPorts = [];

        ConnectionTypes = Enum.GetValues<ConnectionType>();
        IdentifierTypes = Enum.GetValues<IdentifierType>();
        BaudRates = [1200, 2400, 4800, 9600, 19200, 38400, 57600, 115200];
        DataBitsOptions = [7, 8];
        ParityOptions = ["None", "Even", "Odd", "Mark", "Space"];
        StopBitsOptions = ["One", "OnePointFive", "Two"];
        HandshakeOptions = ["None", "XOnXOff", "RequestToSend", "RequestToSendXOnXOff"];
        EncodingOptions = ["ASCII", "UTF-8", "Latin1"];

        LoadDevicesCommand = new AsyncRelayCommand(LoadDevicesAsync);
        ScanComPortsCommand = new AsyncRelayCommand(ScanComPortsAsync);
        SeedSimulatorPresetsCommand = new AsyncRelayCommand(SeedSimulatorPresetsAsync);
        NewDeviceCommand = new RelayCommand(PrepareNewDevice);
        SaveDeviceCommand = new AsyncRelayCommand(SaveDeviceAsync);
        DeleteDeviceCommand = new AsyncRelayCommand(DeleteSelectedDeviceAsync, CanModifySelected);
        ToggleEnableCommand = new AsyncRelayCommand(ToggleEnableSelectedAsync, CanModifySelected);
        BackupDatabaseCommand = new AsyncRelayCommand(BackupDatabaseAsync);
    }

    public ObservableCollection<DeviceConfiguration> Devices { get; }
    public ObservableCollection<ParserProfile> AvailableProfiles { get; }
    public ObservableCollection<ComPortInfo> ScannedPorts { get; }

    public IReadOnlyList<ConnectionType> ConnectionTypes { get; }
    public IReadOnlyList<IdentifierType> IdentifierTypes { get; }
    public IReadOnlyList<int> BaudRates { get; }
    public IReadOnlyList<int> DataBitsOptions { get; }
    public IReadOnlyList<string> ParityOptions { get; }
    public IReadOnlyList<string> StopBitsOptions { get; }
    public IReadOnlyList<string> HandshakeOptions { get; }
    public IReadOnlyList<string> EncodingOptions { get; }

    public IAsyncRelayCommand LoadDevicesCommand { get; }
    public IAsyncRelayCommand ScanComPortsCommand { get; }
    public IAsyncRelayCommand SeedSimulatorPresetsCommand { get; }
    public IRelayCommand NewDeviceCommand { get; }
    public IAsyncRelayCommand SaveDeviceCommand { get; }
    public IAsyncRelayCommand DeleteDeviceCommand { get; }
    public IAsyncRelayCommand ToggleEnableCommand { get; }
    public IAsyncRelayCommand BackupDatabaseCommand { get; }

    public DeviceConfiguration? SelectedDevice
    {
        get => _selectedDevice;
        set
        {
            if (SetProperty(ref _selectedDevice, value))
            {
                if (value is not null)
                {
                    PopulateFormFromDevice(value);
                }

                DeleteDeviceCommand.NotifyCanExecuteChanged();
                ToggleEnableCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public string FormHeader => _editingDeviceId.HasValue
        ? $"Chỉnh sửa thiết bị: {DeviceCode}"
        : "Thêm thiết bị xét nghiệm mới";

    public string DeviceCode
    {
        get => _deviceCode;
        set { if (SetProperty(ref _deviceCode, value)) OnPropertyChanged(nameof(FormHeader)); }
    }

    public string DeviceName { get => _deviceName; set => SetProperty(ref _deviceName, value); }
    public string Manufacturer { get => _manufacturer; set => SetProperty(ref _manufacturer, value); }
    public string Model { get => _model; set => SetProperty(ref _model, value); }

    public ConnectionType ConnectionType
    {
        get => _connectionType;
        set { if (SetProperty(ref _connectionType, value)) OnPropertyChanged(nameof(IsTcpConnection)); }
    }

    public bool IsTcpConnection =>
        ConnectionType is ConnectionType.SerialToTcpClient or ConnectionType.SerialToTcpServer;

    public string PortName { get => _portName; set => SetProperty(ref _portName, value); }
    public int BaudRate { get => _baudRate; set => SetProperty(ref _baudRate, value); }
    public int DataBits { get => _dataBits; set => SetProperty(ref _dataBits, value); }
    public string Parity { get => _parity; set => SetProperty(ref _parity, value); }
    public string StopBits { get => _stopBits; set => SetProperty(ref _stopBits, value); }
    public string Handshake { get => _handshake; set => SetProperty(ref _handshake, value); }
    public string EncodingName { get => _encodingName; set => SetProperty(ref _encodingName, value); }
    public bool DtrEnable { get => _dtrEnable; set => SetProperty(ref _dtrEnable, value); }
    public bool RtsEnable { get => _rtsEnable; set => SetProperty(ref _rtsEnable, value); }
    public int ReadTimeoutMs { get => _readTimeoutMs; set => SetProperty(ref _readTimeoutMs, value); }
    public string TcpHost { get => _tcpHost; set => SetProperty(ref _tcpHost, value); }
    public string TcpPortText { get => _tcpPortText; set => SetProperty(ref _tcpPortText, value); }
    public ParserProfile? SelectedParserProfile { get => _selectedParserProfile; set => SetProperty(ref _selectedParserProfile, value); }
    public IdentifierType TargetIdentifierType { get => _targetIdentifierType; set => SetProperty(ref _targetIdentifierType, value); }
    public int DuplicateWindowSeconds { get => _duplicateWindowSeconds; set => SetProperty(ref _duplicateWindowSeconds, value); }
    public bool IsEnabled { get => _isEnabled; set => SetProperty(ref _isEnabled, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public string PortScanSummary { get => _portScanSummary; private set => SetProperty(ref _portScanSummary, value); }

    public async Task LoadDevicesAsync()
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IDeviceRepository deviceRepo = scope.ServiceProvider.GetRequiredService<IDeviceRepository>();
        IParserProfileRepository profileRepo = scope.ServiceProvider.GetRequiredService<IParserProfileRepository>();

        IReadOnlyList<ParserProfile> profiles = await profileRepo.GetAllAsync(CancellationToken.None);
        AvailableProfiles.Clear();
        foreach (ParserProfile p in profiles)
        {
            AvailableProfiles.Add(p);
        }

        IReadOnlyList<DeviceConfiguration> items = await deviceRepo.GetAllAsync(CancellationToken.None);
        Devices.Clear();
        foreach (DeviceConfiguration item in items)
        {
            Devices.Add(item);
        }

        StatusMessage = $"Đã tải {Devices.Count} thiết bị và {AvailableProfiles.Count} Parser Profiles từ SQLite (WAL).";
    }

    private async Task ScanComPortsAsync()
    {
        IReadOnlyList<ComPortInfo> ports = await _comPortScanner.ScanAvailablePortsAsync(CancellationToken.None);
        ScannedPorts.Clear();
        foreach (ComPortInfo p in ports)
        {
            ScannedPorts.Add(p);
        }

        if (ports.Count == 0)
        {
            PortScanSummary = "Không phát hiện cổng COM vật lý nào trên máy này (có thể dùng chế độ TCP hoặc cắm cáp USB-Serial).";
        }
        else
        {
            int busy = ports.Count(p => p.IsCurrentlyInUse);
            PortScanSummary = $"Phát hiện {ports.Count} cổng COM ({busy} cổng đang bị ứng dụng khác chiếm dụng): " +
                              string.Join(", ", ports.Select(p => p.FriendlyName));
        }
    }

    private async Task SeedSimulatorPresetsAsync()
    {
        int added = await _presetSeeder.SeedSimulatorPresetsAsync(CancellationToken.None);
        await LoadDevicesAsync();
        StatusMessage = added > 0
            ? $"Đã nạp {added} thiết bị kết nối Simulator (127.0.0.1:9101–9103). Hãy mở ORIO.Simulator.exe rồi vào 'Giám sát thiết bị' -> Kết nối tất cả."
            : "Bộ 3 thiết bị Simulator đã tồn tại sẵn trong danh sách.";
    }

    private void PrepareNewDevice()
    {
        _editingDeviceId = null;
        SelectedDevice = null;
        DeviceCode = string.Empty;
        DeviceName = string.Empty;
        Manufacturer = string.Empty;
        Model = string.Empty;
        ConnectionType = ConnectionType.DirectSerial;
        PortName = "COM1";
        BaudRate = 9600;
        DataBits = 8;
        Parity = "None";
        StopBits = "One";
        Handshake = "None";
        EncodingName = "ASCII";
        DtrEnable = false;
        RtsEnable = false;
        ReadTimeoutMs = 1000;
        TcpHost = string.Empty;
        TcpPortText = string.Empty;
        SelectedParserProfile = null;
        TargetIdentifierType = IdentifierType.SampleId;
        DuplicateWindowSeconds = 300;
        IsEnabled = true;
        OnPropertyChanged(nameof(FormHeader));
        StatusMessage = "Đang nhập thông tin cho thiết bị mới.";
    }

    private void PopulateFormFromDevice(DeviceConfiguration device)
    {
        _editingDeviceId = device.DeviceId;
        DeviceCode = device.DeviceCode;
        DeviceName = device.DeviceName;
        Manufacturer = device.Manufacturer;
        Model = device.Model;
        ConnectionType = device.ConnectionType;
        PortName = device.PortName;
        BaudRate = device.BaudRate;
        DataBits = device.DataBits;
        Parity = device.Parity;
        StopBits = device.StopBits;
        Handshake = device.Handshake;
        EncodingName = device.EncodingName;
        DtrEnable = device.DtrEnable;
        RtsEnable = device.RtsEnable;
        ReadTimeoutMs = device.ReadTimeoutMs;
        TcpHost = device.TcpHost ?? string.Empty;
        TcpPortText = device.TcpPort?.ToString() ?? string.Empty;
        SelectedParserProfile = device.ParserProfileId.HasValue
            ? AvailableProfiles.FirstOrDefault(p => p.ProfileId == device.ParserProfileId.Value)
            : null;
        TargetIdentifierType = device.TargetIdentifierType;
        DuplicateWindowSeconds = device.DuplicateWindowSeconds;
        IsEnabled = device.IsEnabled;
        OnPropertyChanged(nameof(FormHeader));
    }

    private async Task SaveDeviceAsync()
    {
        string trimmedCode = DeviceCode.Trim();
        string trimmedName = DeviceName.Trim();

        if (string.IsNullOrWhiteSpace(trimmedCode) || string.IsNullOrWhiteSpace(trimmedName))
        {
            StatusMessage = "Mã thiết bị và Tên thiết bị là bắt buộc.";
            return;
        }

        int? parsedTcpPort = null;
        if (IsTcpConnection)
        {
            if (string.IsNullOrWhiteSpace(TcpHost) || !int.TryParse(TcpPortText, out int portVal) || portVal is < 1 or > 65535)
            {
                StatusMessage = "Kết nối TCP yêu cầu IP/Host và cổng TCP hợp lệ (1–65535).";
                return;
            }
            parsedTcpPort = portVal;
        }
        else if (string.IsNullOrWhiteSpace(PortName))
        {
            StatusMessage = "Kết nối Serial yêu cầu nhập tên cổng COM (ví dụ: COM3).";
            return;
        }

        using IServiceScope scope = _scopeFactory.CreateScope();
        IDeviceRepository deviceRepo = scope.ServiceProvider.GetRequiredService<IDeviceRepository>();
        IAuditLogRepository auditRepo = scope.ServiceProvider.GetRequiredService<IAuditLogRepository>();
        IUnitOfWork uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        if (await deviceRepo.ExistsDeviceCodeAsync(trimmedCode, _editingDeviceId, CancellationToken.None))
        {
            StatusMessage = $"Mã thiết bị '{trimmedCode}' đã tồn tại.";
            return;
        }

        DateTimeOffset nowUtc = _timeProvider.GetUtcNow();
        bool isNew = !_editingDeviceId.HasValue;
        DeviceConfiguration? existing = isNew ? null : await deviceRepo.GetByIdAsync(_editingDeviceId!.Value, CancellationToken.None);

        var entity = new DeviceConfiguration
        {
            DeviceId = existing?.DeviceId ?? Guid.NewGuid(),
            DeviceCode = trimmedCode,
            DeviceName = trimmedName,
            Manufacturer = Manufacturer.Trim(),
            Model = Model.Trim(),
            ConnectionType = ConnectionType,
            PortName = PortName.Trim().ToUpperInvariant(),
            HardwareSignature = existing?.HardwareSignature,
            BaudRate = BaudRate,
            DataBits = DataBits,
            Parity = Parity,
            StopBits = StopBits,
            Handshake = Handshake,
            EncodingName = EncodingName,
            DtrEnable = DtrEnable,
            RtsEnable = RtsEnable,
            ReadTimeoutMs = Math.Clamp(ReadTimeoutMs, 100, 30000),
            TcpHost = IsTcpConnection ? TcpHost.Trim() : null,
            TcpPort = parsedTcpPort,
            ParserProfileId = SelectedParserProfile?.ProfileId,
            TargetIdentifierType = TargetIdentifierType,
            DuplicateWindowSeconds = Math.Clamp(DuplicateWindowSeconds, 0, 86400),
            IsEnabled = IsEnabled,
            CreatedAtUtc = existing?.CreatedAtUtc ?? nowUtc,
            UpdatedAtUtc = nowUtc
        };

        if (isNew) await deviceRepo.AddAsync(entity, CancellationToken.None);
        else await deviceRepo.UpdateAsync(entity, CancellationToken.None);

        await auditRepo.AddAsync(new AuditLogEntry
        {
            ActorName = Environment.UserName,
            ActionType = isNew ? "DEVICE_CREATED" : "DEVICE_UPDATED",
            TargetEntity = $"Device:{entity.DeviceCode}",
            ChangeSummaryJson = JsonSerializer.Serialize(new { entity.DeviceCode, entity.ConnectionType, entity.PortName, entity.TcpHost, entity.TcpPort, entity.IsEnabled }),
            OccurredAtUtc = nowUtc
        }, CancellationToken.None);

        await uow.SaveChangesAsync(CancellationToken.None);
        await LoadDevicesAsync();
        SelectedDevice = Devices.FirstOrDefault(d => d.DeviceId == entity.DeviceId);
        StatusMessage = isNew ? $"Đã thêm thiết bị '{entity.DeviceCode}'." : $"Đã cập nhật thiết bị '{entity.DeviceCode}'.";
    }

    private async Task ToggleEnableSelectedAsync()
    {
        if (SelectedDevice is null) return;
        IsEnabled = !SelectedDevice.IsEnabled;
        await SaveDeviceAsync();
    }

    private async Task DeleteSelectedDeviceAsync()
    {
        if (SelectedDevice is null) return;
        DeviceConfiguration target = SelectedDevice;

        try
        {
            using IServiceScope scope = _scopeFactory.CreateScope();
            IDeviceRepository deviceRepo = scope.ServiceProvider.GetRequiredService<IDeviceRepository>();
            IAuditLogRepository auditRepo = scope.ServiceProvider.GetRequiredService<IAuditLogRepository>();
            IUnitOfWork uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            await deviceRepo.DeleteAsync(target.DeviceId, CancellationToken.None);
            await auditRepo.AddAsync(new AuditLogEntry
            {
                ActorName = Environment.UserName,
                ActionType = "DEVICE_DELETED",
                TargetEntity = $"Device:{target.DeviceCode}",
                ChangeSummaryJson = JsonSerializer.Serialize(new { target.DeviceCode, target.DeviceName }),
                OccurredAtUtc = _timeProvider.GetUtcNow()
            }, CancellationToken.None);
            await uow.SaveChangesAsync(CancellationToken.None);

            PrepareNewDevice();
            await LoadDevicesAsync();
            StatusMessage = $"Đã xóa thiết bị '{target.DeviceCode}'.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Không thể xóa thiết bị (đã có lịch sử ID gắn kèm): {ex.Message}";
        }
    }

    private async Task BackupDatabaseAsync()
    {
        string backupDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ORIO",
            "AnalyzerIdCollector",
            "Backups");

        AppResult<string> result = await _backupService.CreateHotBackupAsync(backupDir, CancellationToken.None);
        StatusMessage = result.IsSuccess
            ? $"Sao lưu nóng thành công tại: {result.Value}"
            : (result.ErrorMessage ?? "Sao lưu thất bại.");
    }

    private bool CanModifySelected() => SelectedDevice is not null;
}
