using System.Collections.Concurrent;

namespace ORIO.Core.Services;

public sealed record DiagnosticFrameRecord(
    Guid DeviceId,
    DateTimeOffset CapturedAtUtc,
    string SourceEndpoint,
    byte[] RawBytes);

public interface IDiagnosticTapService
{
    bool IsEnabledForDevice(Guid deviceId);
    void EnableForDevice(Guid deviceId);
    void DisableForDevice(Guid deviceId);
    void RecordFrameIfEnabled(Guid deviceId, string sourceEndpoint, ReadOnlySpan<byte> payload);
    IReadOnlyList<DiagnosticFrameRecord> GetRecentFrames(Guid deviceId);
    TimeSpan? GetRemainingTime(Guid deviceId);
    void PurgeExpired();
}

public sealed class DiagnosticTapService : IDiagnosticTapService
{
    public const int MaxFramesPerDevice = 50;
    public static readonly TimeSpan SessionTimeToLive = TimeSpan.FromMinutes(10);

    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<Guid, DeviceTapSession> _sessions = new();

    public DiagnosticTapService(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public bool IsEnabledForDevice(Guid deviceId)
    {
        if (!_sessions.TryGetValue(deviceId, out DeviceTapSession? session))
        {
            return false;
        }

        if (_timeProvider.GetUtcNow() >= session.ExpiresAtUtc)
        {
            _sessions.TryRemove(deviceId, out _);
            return false;
        }

        return true;
    }

    public TimeSpan? GetRemainingTime(Guid deviceId)
    {
        if (!_sessions.TryGetValue(deviceId, out DeviceTapSession? session))
        {
            return null;
        }

        TimeSpan remaining = session.ExpiresAtUtc - _timeProvider.GetUtcNow();
        if (remaining <= TimeSpan.Zero)
        {
            _sessions.TryRemove(deviceId, out _);
            return null;
        }

        return remaining;
    }

    public void EnableForDevice(Guid deviceId)
    {
        DateTimeOffset expiresAt = _timeProvider.GetUtcNow().Add(SessionTimeToLive);
        _sessions[deviceId] = new DeviceTapSession(expiresAt);
    }

    public void DisableForDevice(Guid deviceId)
    {
        _sessions.TryRemove(deviceId, out _);
    }

    public void RecordFrameIfEnabled(Guid deviceId, string sourceEndpoint, ReadOnlySpan<byte> payload)
    {
        if (!_sessions.TryGetValue(deviceId, out DeviceTapSession? session))
        {
            return;
        }

        DateTimeOffset nowUtc = _timeProvider.GetUtcNow();
        if (nowUtc >= session.ExpiresAtUtc)
        {
            _sessions.TryRemove(deviceId, out _);
            return;
        }

        var record = new DiagnosticFrameRecord(deviceId, nowUtc, sourceEndpoint, payload.ToArray());
        session.Enqueue(record, MaxFramesPerDevice);
    }

    public IReadOnlyList<DiagnosticFrameRecord> GetRecentFrames(Guid deviceId)
    {
        if (!IsEnabledForDevice(deviceId) || !_sessions.TryGetValue(deviceId, out DeviceTapSession? session))
        {
            return Array.Empty<DiagnosticFrameRecord>();
        }

        return session.Snapshot();
    }

    public void PurgeExpired()
    {
        DateTimeOffset nowUtc = _timeProvider.GetUtcNow();
        foreach (KeyValuePair<Guid, DeviceTapSession> pair in _sessions)
        {
            if (nowUtc >= pair.Value.ExpiresAtUtc)
            {
                _sessions.TryRemove(pair.Key, out _);
            }
        }
    }

    private sealed class DeviceTapSession
    {
        private readonly Lock _syncLock = new();
        private readonly Queue<DiagnosticFrameRecord> _frames = new();

        public DeviceTapSession(DateTimeOffset expiresAtUtc)
        {
            ExpiresAtUtc = expiresAtUtc;
        }

        public DateTimeOffset ExpiresAtUtc { get; }

        public void Enqueue(DiagnosticFrameRecord record, int maxFrames)
        {
            lock (_syncLock)
            {
                while (_frames.Count >= maxFrames)
                {
                    _frames.Dequeue();
                }

                _frames.Enqueue(record);
            }
        }

        public IReadOnlyList<DiagnosticFrameRecord> Snapshot()
        {
            lock (_syncLock)
            {
                return _frames.ToArray();
            }
        }
    }
}
