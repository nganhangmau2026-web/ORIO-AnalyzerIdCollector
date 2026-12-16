using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;
using ORIO.Core.Services;
using ORIO.Core.Shared;

namespace ORIO.Communication.Pipeline;

public interface IDeviceIngestionOrchestrator : IAsyncDisposable
{
    bool HasActiveWorkers { get; }
    Task<AppResult> StartDeviceAsync(Guid deviceId, CancellationToken cancellationToken);
    Task<AppResult> StopDeviceAsync(Guid deviceId);
    Task<AppResult> ReconnectDeviceAsync(Guid deviceId, CancellationToken cancellationToken);
    Task StartAllEnabledAsync(CancellationToken cancellationToken);
    Task StopAllAsync();
    IReadOnlyList<DeviceRuntimeSnapshot> GetSnapshots(IEnumerable<DeviceConfiguration> devices);
    DeviceRuntimeSnapshot? GetDeviceSnapshot(DeviceConfiguration device);
}

public sealed class DeviceIngestionOrchestrator : IDeviceIngestionOrchestrator
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ITransportFactory _transportFactory;
    private readonly IFrameExtractorFactory _frameExtractorFactory;
    private readonly IProtocolRegistry _protocolRegistry;
    private readonly IIdValidationEngine _validationEngine;
    private readonly IDiagnosticTapService _diagnosticTapService;
    private readonly IEventBus _eventBus;
    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<Guid, DeviceWorker> _workers = new();

    public DeviceIngestionOrchestrator(
        IServiceScopeFactory scopeFactory,
        ITransportFactory transportFactory,
        IFrameExtractorFactory frameExtractorFactory,
        IProtocolRegistry protocolRegistry,
        IIdValidationEngine validationEngine,
        IDiagnosticTapService diagnosticTapService,
        IEventBus eventBus,
        TimeProvider timeProvider)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _transportFactory = transportFactory ?? throw new ArgumentNullException(nameof(transportFactory));
        _frameExtractorFactory = frameExtractorFactory ?? throw new ArgumentNullException(nameof(frameExtractorFactory));
        _protocolRegistry = protocolRegistry ?? throw new ArgumentNullException(nameof(protocolRegistry));
        _validationEngine = validationEngine ?? throw new ArgumentNullException(nameof(validationEngine));
        _diagnosticTapService = diagnosticTapService ?? throw new ArgumentNullException(nameof(diagnosticTapService));
        _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public bool HasActiveWorkers => !_workers.IsEmpty;

    public async Task<AppResult> StartDeviceAsync(Guid deviceId, CancellationToken cancellationToken)
    {
        if (_workers.ContainsKey(deviceId))
        {
            return AppResult.Success();
        }

        using IServiceScope scope = _scopeFactory.CreateScope();
        IDeviceRepository deviceRepo = scope.ServiceProvider.GetRequiredService<IDeviceRepository>();
        IParserProfileRepository profileRepo = scope.ServiceProvider.GetRequiredService<IParserProfileRepository>();

        DeviceConfiguration? device = await deviceRepo.GetByIdAsync(deviceId, cancellationToken).ConfigureAwait(false);
        if (device is null)
        {
            return AppResult.Failure("DEVICE_NOT_FOUND", "Không tìm thấy thiết bị trong cơ sở dữ liệu.");
        }

        ParserProfile? profile = device.ParserProfileId.HasValue
            ? await profileRepo.GetByIdAsync(device.ParserProfileId.Value, cancellationToken).ConfigureAwait(false)
            : null;

        var worker = new DeviceWorker(
            device,
            profile,
            _transportFactory,
            _frameExtractorFactory,
            _protocolRegistry,
            _validationEngine,
            _diagnosticTapService,
            _scopeFactory,
            _eventBus,
            _timeProvider);

        if (!_workers.TryAdd(deviceId, worker))
        {
            await worker.DisposeAsync().ConfigureAwait(false);
            return AppResult.Success();
        }

        worker.Start();
        return AppResult.Success();
    }

    public async Task<AppResult> StopDeviceAsync(Guid deviceId)
    {
        if (_workers.TryRemove(deviceId, out DeviceWorker? worker))
        {
            await worker.DisposeAsync().ConfigureAwait(false);
        }

        return AppResult.Success();
    }

    public async Task<AppResult> ReconnectDeviceAsync(Guid deviceId, CancellationToken cancellationToken)
    {
        await StopDeviceAsync(deviceId).ConfigureAwait(false);
        return await StartDeviceAsync(deviceId, cancellationToken).ConfigureAwait(false);
    }

    public async Task StartAllEnabledAsync(CancellationToken cancellationToken)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IDeviceRepository deviceRepo = scope.ServiceProvider.GetRequiredService<IDeviceRepository>();
        IReadOnlyList<DeviceConfiguration> devices = await deviceRepo.GetAllAsync(cancellationToken).ConfigureAwait(false);

        foreach (DeviceConfiguration device in devices.Where(d => d.IsEnabled))
        {
            await StartDeviceAsync(device.DeviceId, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task StopAllAsync()
    {
        Guid[] ids = _workers.Keys.ToArray();
        foreach (Guid id in ids)
        {
            await StopDeviceAsync(id).ConfigureAwait(false);
        }
    }

    public IReadOnlyList<DeviceRuntimeSnapshot> GetSnapshots(IEnumerable<DeviceConfiguration> devices)
    {
        List<DeviceRuntimeSnapshot> result = [];
        foreach (DeviceConfiguration device in devices)
        {
            DeviceRuntimeSnapshot? snap = GetDeviceSnapshot(device);
            if (snap is not null)
            {
                result.Add(snap);
            }
        }

        return result;
    }

    public DeviceRuntimeSnapshot? GetDeviceSnapshot(DeviceConfiguration device)
    {
        if (_workers.TryGetValue(device.DeviceId, out DeviceWorker? worker))
        {
            return worker.GetSnapshot();
        }

        string endpoint = device.ConnectionType is ConnectionType.SerialToTcpClient or ConnectionType.SerialToTcpServer
            ? $"{device.TcpHost}:{device.TcpPort}"
            : device.PortName;

        DeviceStatus idleStatus = device.ParserProfileId.HasValue ? DeviceStatus.Disconnected : DeviceStatus.Unconfigured;
        string note = device.ParserProfileId.HasValue
            ? "Đang ngừng kết nối"
            : "Chưa gán Parser Profile kiểm chứng";

        return new DeviceRuntimeSnapshot(
            DeviceId: device.DeviceId,
            DeviceCode: device.DeviceCode,
            DeviceName: device.DeviceName,
            ConnectionType: device.ConnectionType,
            EndpointDisplay: endpoint,
            BaudRate: device.BaudRate,
            Status: idleStatus,
            StatusNote: note,
            ChunksReceived: 0,
            FramesExtracted: 0,
            ValidIdsCount: 0,
            DuplicateIdsCount: 0,
            UnparsedOrErrorCount: 0,
            LastReceivedAtUtc: null,
            LastCapturedId: null);
    }

    public async ValueTask DisposeAsync()
    {
        await StopAllAsync().ConfigureAwait(false);
    }
}
