using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;
using ORIO.Core.Domain.ValueObjects;
using ORIO.Core.Services;
using ORIO.Core.Shared;

namespace ORIO.Communication.Pipeline;

/// <summary>
/// Worker độc lập cho từng thiết bị xét nghiệm.
/// Tách biệt hoàn toàn luồng đọc phần cứng (Producer) và luồng phân tích + ghi SQLite (Consumer) qua Bounded Channel.
/// </summary>
public sealed class DeviceWorker : IAsyncDisposable
{
    private readonly DeviceConfiguration _config;
    private readonly ParserProfile? _profile;
    private readonly ITransportFactory _transportFactory;
    private readonly IFrameExtractorFactory _frameExtractorFactory;
    private readonly IProtocolRegistry _protocolRegistry;
    private readonly IIdValidationEngine _validationEngine;
    private readonly IDiagnosticTapService _diagnosticTapService;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IEventBus _eventBus;
    private readonly TimeProvider _timeProvider;

    private readonly CancellationTokenSource _cts = new();
    private readonly Channel<RawDataChunk> _chunkChannel;
    private Task? _producerTask;
    private Task? _consumerTask;

    private long _chunksReceived;
    private long _framesExtracted;
    private long _validIdsCount;
    private long _duplicateIdsCount;
    private long _unparsedOrErrorCount;
    private DeviceStatus _status = DeviceStatus.Disconnected;
    private string _statusNote = "Chưa kết nối";
    private DateTimeOffset? _lastReceivedAtUtc;
    private string? _lastCapturedId;
    private readonly Lock _stateLock = new();

    public DeviceWorker(
        DeviceConfiguration config,
        ParserProfile? profile,
        ITransportFactory transportFactory,
        IFrameExtractorFactory frameExtractorFactory,
        IProtocolRegistry protocolRegistry,
        IIdValidationEngine validationEngine,
        IDiagnosticTapService diagnosticTapService,
        IServiceScopeFactory scopeFactory,
        IEventBus eventBus,
        TimeProvider timeProvider)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _profile = profile;
        _transportFactory = transportFactory ?? throw new ArgumentNullException(nameof(transportFactory));
        _frameExtractorFactory = frameExtractorFactory ?? throw new ArgumentNullException(nameof(frameExtractorFactory));
        _protocolRegistry = protocolRegistry ?? throw new ArgumentNullException(nameof(protocolRegistry));
        _validationEngine = validationEngine ?? throw new ArgumentNullException(nameof(validationEngine));
        _diagnosticTapService = diagnosticTapService ?? throw new ArgumentNullException(nameof(diagnosticTapService));
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

        _chunkChannel = Channel.CreateBounded<RawDataChunk>(new BoundedChannelOptions(2048)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = true
        });
    }

    public Guid DeviceId => _config.DeviceId;

    public void Start()
    {
        if (_producerTask is not null)
        {
            return;
        }

        _consumerTask = Task.Run(() => RunConsumerLoopAsync(_cts.Token));
        _producerTask = Task.Run(() => RunProducerLoopAsync(_cts.Token));
    }

    public DeviceRuntimeSnapshot GetSnapshot()
    {
        string endpoint = _config.ConnectionType is ConnectionType.SerialToTcpClient or ConnectionType.SerialToTcpServer
            ? $"{_config.TcpHost}:{_config.TcpPort}"
            : _config.PortName;

        lock (_stateLock)
        {
            return new DeviceRuntimeSnapshot(
                DeviceId: _config.DeviceId,
                DeviceCode: _config.DeviceCode,
                DeviceName: _config.DeviceName,
                ConnectionType: _config.ConnectionType,
                EndpointDisplay: endpoint,
                BaudRate: _config.BaudRate,
                Status: _status,
                StatusNote: _statusNote,
                ChunksReceived: Interlocked.Read(ref _chunksReceived),
                FramesExtracted: Interlocked.Read(ref _framesExtracted),
                ValidIdsCount: Interlocked.Read(ref _validIdsCount),
                DuplicateIdsCount: Interlocked.Read(ref _duplicateIdsCount),
                UnparsedOrErrorCount: Interlocked.Read(ref _unparsedOrErrorCount),
                LastReceivedAtUtc: _lastReceivedAtUtc,
                LastCapturedId: _lastCapturedId);
        }
    }

    public async Task StopAsync()
    {
        if (!_cts.IsCancellationRequested)
        {
            await _cts.CancelAsync().ConfigureAwait(false);
        }

        _chunkChannel.Writer.TryComplete();

        if (_producerTask is not null)
        {
            try { await _producerTask.ConfigureAwait(false); } catch (OperationCanceledException) { }
        }

        if (_consumerTask is not null)
        {
            try { await _consumerTask.ConfigureAwait(false); } catch (OperationCanceledException) { }
        }

        UpdateStatus(DeviceStatus.Disconnected, "Đã ngắt kết nối an toàn.");
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
        _cts.Dispose();
    }

    private async Task RunProducerLoopAsync(CancellationToken ct)
    {
        int reconnectAttempt = 0;

        while (!ct.IsCancellationRequested)
        {
            UpdateStatus(DeviceStatus.Connecting, reconnectAttempt == 0 ? "Đang kết nối..." : $"Đang tự kết nối lại (lần {reconnectAttempt})...");

            await using ITransportChannel channel = _transportFactory.CreateChannel(_config);
            AppResult openResult = await channel.OpenAsync(ct).ConfigureAwait(false);

            if (!openResult.IsSuccess)
            {
                if (string.Equals(openResult.ErrorCode, "PORT_CONFLICT", StringComparison.Ordinal))
                {
                    UpdateStatus(DeviceStatus.PortConflict, openResult.ErrorMessage ?? "Xung đột cổng COM.");
                    await LogConnectionEventAsync(ConnectionEventType.PortConflict, LogSeverity.Error, openResult.ErrorCode, openResult.ErrorMessage ?? "Port Conflict").ConfigureAwait(false);
                    // Tuyệt đối không cố mở lặp lại cổng đang bị phần mềm trung gian chiếm dụng
                    break;
                }

                UpdateStatus(DeviceStatus.Error, openResult.ErrorMessage ?? "Lỗi kết nối thiết bị.");
                await LogConnectionEventAsync(ConnectionEventType.HardwareError, LogSeverity.Warning, openResult.ErrorCode, openResult.ErrorMessage ?? "Lỗi kết nối").ConfigureAwait(false);

                reconnectAttempt++;
                TimeSpan delay = TimeSpan.FromSeconds(Math.Min(30, Math.Pow(2, Math.Min(5, reconnectAttempt))));
                try
                {
                    await Task.Delay(delay, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                continue;
            }

            bool wasReconnect = reconnectAttempt > 0;
            reconnectAttempt = 0;
            UpdateStatus(DeviceStatus.Connected, $"Đã kết nối thụ động ({channel.EndpointDisplay}).");
            await LogConnectionEventAsync(
                wasReconnect ? ConnectionEventType.Reconnected : ConnectionEventType.Connected,
                LogSeverity.Info,
                null,
                $"Kết nối Read-Only thành công: {channel.EndpointDisplay}").ConfigureAwait(false);

            try
            {
                await foreach (RawDataChunk chunk in channel.ReadChunksAsync(ct).ConfigureAwait(false))
                {
                    Interlocked.Increment(ref _chunksReceived);
                    UpdateStatus(DeviceStatus.Receiving, $"Đang nhận dữ liệu ({channel.EndpointDisplay})");
                    await _chunkChannel.Writer.WriteAsync(chunk, ct).ConfigureAwait(false);
                }

                if (!ct.IsCancellationRequested)
                {
                    UpdateStatus(DeviceStatus.Disconnected, "Thiết bị ngắt luồng dữ liệu, chuẩn bị kết nối lại...");
                    await LogConnectionEventAsync(ConnectionEventType.Disconnected, LogSeverity.Warning, "STREAM_EOF", "Luồng dữ liệu bị đóng từ phía thiết bị.").ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                UpdateStatus(DeviceStatus.Error, $"Mất kết nối đột ngột: {ex.Message}");
                await LogConnectionEventAsync(ConnectionEventType.Disconnected, LogSeverity.Error, "READ_EXCEPTION", ex.Message).ConfigureAwait(false);
            }

            if (!ct.IsCancellationRequested)
            {
                reconnectAttempt++;
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(3), ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private async Task RunConsumerLoopAsync(CancellationToken ct)
    {
        FramingMode mode = _profile?.FramingMode ?? FramingMode.CrLf;
        string frameConfigJson = _profile?.FrameConfigJson ?? "{}";
        IFrameExtractor framer = _frameExtractorFactory.Create(_config.DeviceId, mode, frameConfigJson);

        try
        {
            await foreach (RawDataChunk chunk in _chunkChannel.Reader.ReadAllAsync(ct).ConfigureAwait(false))
            {
                if (_diagnosticTapService.IsEnabledForDevice(_config.DeviceId))
                {
                    _diagnosticTapService.RecordFrameIfEnabled(_config.DeviceId, chunk.SourceEndpoint, chunk.Payload.Span);
                    _eventBus.Publish(new DiagnosticFrameCapturedEvent(
                        _config.DeviceId,
                        _config.DeviceCode,
                        chunk.SourceEndpoint,
                        chunk.Payload.ToArray(),
                        chunk.ReceivedAtUtc));
                }

                IReadOnlyList<RawFrame> frames = framer.PushBytes(chunk);
                foreach (RawFrame frame in frames)
                {
                    Interlocked.Increment(ref _framesExtracted);
                    await ProcessFrameAsync(frame, ct).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Kết thúc an toàn
        }
    }

    private async Task ProcessFrameAsync(RawFrame frame, CancellationToken ct)
    {
        string messageHash = HashUtility.ComputeSha256Hex(frame.FrameBytes.Span);

        if (_profile is null || !_profile.IsVerifiedForProduction)
        {
            await PersistEventAsync(
                identifierValue: string.Empty,
                parseStatus: ParseStatus.NeedsConfiguration,
                duplicateStatus: DuplicateStatus.Unique,
                instrumentTimestampUtc: null,
                sourceConnection: frame.SourceEndpoint,
                messageHash: messageHash,
                receivedAtUtc: frame.ReceivedAtUtc,
                ct: ct).ConfigureAwait(false);

            Interlocked.Increment(ref _unparsedOrErrorCount);
            return;
        }

        IProtocolParser parser = _protocolRegistry.Resolve(_profile.ParserKey);
        ProtocolParseOutcome outcome = parser.Parse(frame, _profile, _config.TargetIdentifierType);

        if (outcome.Status != ParseStatus.Success)
        {
            await PersistEventAsync(
                identifierValue: string.Empty,
                parseStatus: outcome.Status,
                duplicateStatus: DuplicateStatus.Unique,
                instrumentTimestampUtc: null,
                sourceConnection: frame.SourceEndpoint,
                messageHash: messageHash,
                receivedAtUtc: frame.ReceivedAtUtc,
                ct: ct).ConfigureAwait(false);

            Interlocked.Increment(ref _unparsedOrErrorCount);
            return;
        }

        ExtractedIdentifierCandidate? candidate = outcome.Candidates
            .FirstOrDefault(c => c.IdentifierType == _config.TargetIdentifierType);

        if (candidate is null)
        {
            await PersistEventAsync(
                identifierValue: string.Empty,
                parseStatus: ParseStatus.Unparsed,
                duplicateStatus: DuplicateStatus.Unique,
                instrumentTimestampUtc: null,
                sourceConnection: frame.SourceEndpoint,
                messageHash: messageHash,
                receivedAtUtc: frame.ReceivedAtUtc,
                ct: ct).ConfigureAwait(false);

            Interlocked.Increment(ref _unparsedOrErrorCount);
            return;
        }

        AppResult<AnalyzerIdentifier> validation = _validationEngine.Validate(candidate.RawValue, _profile);
        if (!validation.IsSuccess)
        {
            await PersistEventAsync(
                identifierValue: string.Empty,
                parseStatus: ParseStatus.InvalidIdentifier,
                duplicateStatus: DuplicateStatus.Unique,
                instrumentTimestampUtc: candidate.InstrumentTimestampUtc,
                sourceConnection: frame.SourceEndpoint,
                messageHash: messageHash,
                receivedAtUtc: frame.ReceivedAtUtc,
                ct: ct).ConfigureAwait(false);

            Interlocked.Increment(ref _unparsedOrErrorCount);
            return;
        }

        AnalyzerIdentifier validId = validation.Value;

        using IServiceScope scope = _scopeFactory.CreateScope();
        IDuplicateDetector duplicateDetector = scope.ServiceProvider.GetRequiredService<IDuplicateDetector>();
        DuplicateStatus dupStatus = await duplicateDetector.ClassifyAsync(
            _config.DeviceId,
            validId,
            _config.TargetIdentifierType,
            _config.DuplicateWindowSeconds,
            ct).ConfigureAwait(false);

        await PersistEventAsync(
            identifierValue: validId.Value,
            parseStatus: ParseStatus.Success,
            duplicateStatus: dupStatus,
            instrumentTimestampUtc: candidate.InstrumentTimestampUtc,
            sourceConnection: frame.SourceEndpoint,
            messageHash: messageHash,
            receivedAtUtc: frame.ReceivedAtUtc,
            ct: ct).ConfigureAwait(false);

        if (dupStatus == DuplicateStatus.DuplicateInWindow)
        {
            Interlocked.Increment(ref _duplicateIdsCount);
        }
        else
        {
            Interlocked.Increment(ref _validIdsCount);
        }

        lock (_stateLock)
        {
            _lastReceivedAtUtc = frame.ReceivedAtUtc;
            _lastCapturedId = validId.Value;
        }
    }

    private async Task PersistEventAsync(
        string identifierValue,
        ParseStatus parseStatus,
        DuplicateStatus duplicateStatus,
        DateTimeOffset? instrumentTimestampUtc,
        string sourceConnection,
        string messageHash,
        DateTimeOffset receivedAtUtc,
        CancellationToken ct)
    {
        var idEvent = new CapturedIdEvent
        {
            DeviceId = _config.DeviceId,
            DeviceCode = _config.DeviceCode,
            DeviceName = _config.DeviceName,
            IdentifierType = _config.TargetIdentifierType,
            IdentifierValue = identifierValue,
            ReceivedAtUtc = receivedAtUtc,
            InstrumentTimestampUtc = instrumentTimestampUtc,
            ParseStatus = parseStatus,
            DuplicateStatus = duplicateStatus,
            SourceConnection = sourceConnection,
            MessageHash = messageHash
        };

        for (int attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                using IServiceScope scope = _scopeFactory.CreateScope();
                IIdEventRepository idRepo = scope.ServiceProvider.GetRequiredService<IIdEventRepository>();
                IUnitOfWork uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

                await idRepo.AddAsync(idEvent, ct).ConfigureAwait(false);
                await uow.SaveChangesAsync(ct).ConfigureAwait(false);
                _eventBus.Publish(new IdCapturedDomainEvent(idEvent));
                return;
            }
            catch (Exception) when (attempt < 3 && !ct.IsCancellationRequested)
            {
                await Task.Delay(100 * attempt, ct).ConfigureAwait(false);
            }
        }
    }

    private async Task LogConnectionEventAsync(
        ConnectionEventType eventType,
        LogSeverity severity,
        string? errorCode,
        string details)
    {
        try
        {
            using IServiceScope scope = _scopeFactory.CreateScope();
            IConnectionLogRepository logRepo = scope.ServiceProvider.GetRequiredService<IConnectionLogRepository>();
            IUnitOfWork uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            await logRepo.AddAsync(new DeviceConnectionLog
            {
                DeviceId = _config.DeviceId,
                DeviceCode = _config.DeviceCode,
                EventType = eventType,
                Severity = severity,
                OccurredAtUtc = _timeProvider.GetUtcNow(),
                ErrorCode = errorCode,
                Details = details.Length > 500 ? details[..500] : details
            }, CancellationToken.None).ConfigureAwait(false);

            await uow.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Không để lỗi ghi log phụ làm sập Worker thu thập ID
        }
    }

    private void UpdateStatus(DeviceStatus status, string note)
    {
        lock (_stateLock)
        {
            _status = status;
            _statusNote = note;
        }

        _eventBus.Publish(new DeviceStatusChangedEvent(
            _config.DeviceId,
            _config.DeviceCode,
            status,
            note,
            _timeProvider.GetUtcNow()));
    }
}
