using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using ORIO.Communication.Pipeline;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;
using ORIO.Core.Services;

namespace ORIO.Desktop.ViewModels;

public sealed class DeviceMonitorCardItem : ObservableObject
{
    public DeviceMonitorCardItem(DeviceRuntimeSnapshot snapshot)
    {
        DeviceId = snapshot.DeviceId;
        DeviceCode = snapshot.DeviceCode;
        DeviceName = snapshot.DeviceName;
        ConnectionTypeText = snapshot.ConnectionType.ToString();
        EndpointDisplay = snapshot.EndpointDisplay;
        BaudRateText = snapshot.ConnectionType is ConnectionType.SerialToTcpClient or ConnectionType.SerialToTcpServer
            ? "TCP/IP"
            : $"{snapshot.BaudRate} bps";
        Status = snapshot.Status;
        StatusNote = snapshot.StatusNote;
        ChunksReceived = snapshot.ChunksReceived;
        FramesExtracted = snapshot.FramesExtracted;
        ValidIdsCount = snapshot.ValidIdsCount;
        DuplicateIdsCount = snapshot.DuplicateIdsCount;
        UnparsedOrErrorCount = snapshot.UnparsedOrErrorCount;
        LastReceivedDisplay = snapshot.LastReceivedAtUtc.HasValue
            ? snapshot.LastReceivedAtUtc.Value.ToLocalTime().ToString("HH:mm:ss")
            : "Chưa nhận";
        LastCapturedId = string.IsNullOrEmpty(snapshot.LastCapturedId) ? "--" : snapshot.LastCapturedId;
    }

    public Guid DeviceId { get; }
    public string DeviceCode { get; }
    public string DeviceName { get; }
    public string ConnectionTypeText { get; }
    public string EndpointDisplay { get; }
    public string BaudRateText { get; }
    public DeviceStatus Status { get; }
    public string StatusNote { get; }
    public long ChunksReceived { get; }
    public long FramesExtracted { get; }
    public long ValidIdsCount { get; }
    public long DuplicateIdsCount { get; }
    public long UnparsedOrErrorCount { get; }
    public string LastReceivedDisplay { get; }
    public string LastCapturedId { get; }
    public long TotalTodayIds => ValidIdsCount + DuplicateIdsCount;
    public bool IsPortConflict => Status == DeviceStatus.PortConflict;

    public string StatusBadgeColor => Status switch
    {
        DeviceStatus.Receiving => "#0284C7",
        DeviceStatus.Connected => "#16A34A",
        DeviceStatus.Connecting => "#D97706",
        DeviceStatus.PortConflict => "#DC2626",
        DeviceStatus.Error => "#B91C1C",
        DeviceStatus.Unconfigured => "#7C3AED",
        _ => "#64748B"
    };
}

public sealed class DeviceMonitorViewModel : ObservableObject, IDisposable
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDeviceIngestionOrchestrator _orchestrator;
    private readonly IDiagnosticTapService _diagnosticTapService;
    private readonly IDisposable _statusSub;
    private readonly IDisposable _idSub;
    private Action<Guid>? _openXRayHandler;
    private string _bannerMessage = "Chế độ an toàn READ-ONLY: ORIO tuyệt đối không gửi lệnh xuống thiết bị xét nghiệm.";

    public DeviceMonitorViewModel(
        IServiceScopeFactory scopeFactory,
        IDeviceIngestionOrchestrator orchestrator,
        IDiagnosticTapService diagnosticTapService,
        IEventBus eventBus)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _orchestrator = orchestrator ?? throw new ArgumentNullException(nameof(orchestrator));
        _diagnosticTapService = diagnosticTapService ?? throw new ArgumentNullException(nameof(diagnosticTapService));

        DeviceCards = [];
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        ConnectAllCommand = new AsyncRelayCommand(ConnectAllAsync);
        DisconnectAllCommand = new AsyncRelayCommand(DisconnectAllAsync);
        ConnectDeviceCommand = new AsyncRelayCommand<Guid>(ConnectDeviceAsync);
        DisconnectDeviceCommand = new AsyncRelayCommand<Guid>(DisconnectDeviceAsync);
        ReconnectDeviceCommand = new AsyncRelayCommand<Guid>(ReconnectDeviceAsync);
        OpenXRayCommand = new RelayCommand<Guid>(OpenXRayForDevice);

        _statusSub = eventBus.Subscribe<DeviceStatusChangedEvent>(_ => ScheduleRefresh());
        _idSub = eventBus.Subscribe<IdCapturedDomainEvent>(_ => ScheduleRefresh());
    }

    public ObservableCollection<DeviceMonitorCardItem> DeviceCards { get; }
    public IAsyncRelayCommand RefreshCommand { get; }
    public IAsyncRelayCommand ConnectAllCommand { get; }
    public IAsyncRelayCommand DisconnectAllCommand { get; }
    public IAsyncRelayCommand<Guid> ConnectDeviceCommand { get; }
    public IAsyncRelayCommand<Guid> DisconnectDeviceCommand { get; }
    public IAsyncRelayCommand<Guid> ReconnectDeviceCommand { get; }
    public IRelayCommand<Guid> OpenXRayCommand { get; }

    public string BannerMessage { get => _bannerMessage; private set => SetProperty(ref _bannerMessage, value); }

    public void RegisterXRayNavigator(Action<Guid> openXRayHandler) => _openXRayHandler = openXRayHandler;

    public async Task RefreshAsync()
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IDeviceRepository repo = scope.ServiceProvider.GetRequiredService<IDeviceRepository>();
        IReadOnlyList<DeviceConfiguration> devices = await repo.GetAllAsync(CancellationToken.None);
        IReadOnlyList<DeviceRuntimeSnapshot> snapshots = _orchestrator.GetSnapshots(devices);

        DeviceCards.Clear();
        foreach (DeviceRuntimeSnapshot snap in snapshots)
        {
            DeviceCards.Add(new DeviceMonitorCardItem(snap));
        }
    }

    private async Task ConnectAllAsync()
    {
        await _orchestrator.StartAllEnabledAsync(CancellationToken.None);
        BannerMessage = "Đã khởi chạy các Worker độc lập cho tất cả thiết bị đang bật.";
        await RefreshAsync();
    }

    private async Task DisconnectAllAsync()
    {
        await _orchestrator.StopAllAsync();
        BannerMessage = "Đã ngắt kết nối an toàn toàn bộ thiết bị.";
        await RefreshAsync();
    }

    private async Task ConnectDeviceAsync(Guid deviceId)
    {
        var result = await _orchestrator.StartDeviceAsync(deviceId, CancellationToken.None);
        BannerMessage = result.IsSuccess ? "Đã kích hoạt luồng thu thập thụ động cho thiết bị." : (result.ErrorMessage ?? "Lỗi kết nối.");
        await RefreshAsync();
    }

    private async Task DisconnectDeviceAsync(Guid deviceId)
    {
        await _orchestrator.StopDeviceAsync(deviceId);
        BannerMessage = "Đã ngắt kết nối thiết bị.";
        await RefreshAsync();
    }

    private async Task ReconnectDeviceAsync(Guid deviceId)
    {
        await _orchestrator.ReconnectDeviceAsync(deviceId, CancellationToken.None);
        BannerMessage = "Đã khởi động lại kết nối thiết bị.";
        await RefreshAsync();
    }

    private void OpenXRayForDevice(Guid deviceId)
    {
        _diagnosticTapService.EnableForDevice(deviceId);
        _openXRayHandler?.Invoke(deviceId);
    }

    private void ScheduleRefresh()
    {
        Application.Current?.Dispatcher.BeginInvoke(new Action(() => _ = RefreshAsync()));
    }

    public void Dispose()
    {
        _statusSub.Dispose();
        _idSub.Dispose();
    }
}
