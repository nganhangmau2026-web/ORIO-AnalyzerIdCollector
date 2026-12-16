using Microsoft.Extensions.Time.Testing;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;
using ORIO.Core.Domain.ValueObjects;
using ORIO.Core.Services;
using Xunit;

namespace ORIO.Tests.Core;

public sealed class DuplicateDetectorTests
{
    [Fact]
    public async Task ClassifyAsync_DistinguishesUnique_DuplicateInWindow_AndRepeatHistorical()
    {
        var startTime = new DateTimeOffset(2026, 12, 16, 8, 0, 0, TimeSpan.Zero);
        var fakeTime = new FakeTimeProvider(startTime);
        var deviceId = Guid.NewGuid();
        var repo = new StubIdRepo();
        var detector = new DuplicateDetector(repo, fakeTime);

        var id = new AnalyzerIdentifier("00112233");

        Assert.Equal(DuplicateStatus.Unique, await detector.ClassifyAsync(deviceId, id, IdentifierType.SampleId, 300, CancellationToken.None));

        repo.Seed(deviceId, "00112233", IdentifierType.SampleId, startTime);
        fakeTime.Advance(TimeSpan.FromSeconds(120));
        Assert.Equal(DuplicateStatus.DuplicateInWindow, await detector.ClassifyAsync(deviceId, id, IdentifierType.SampleId, 300, CancellationToken.None));

        fakeTime.Advance(TimeSpan.FromSeconds(200));
        Assert.Equal(DuplicateStatus.RepeatHistorical, await detector.ClassifyAsync(deviceId, id, IdentifierType.SampleId, 300, CancellationToken.None));
    }

    private sealed class StubIdRepo : IIdEventRepository
    {
        private readonly List<CapturedIdEvent> _items = [];

        public void Seed(Guid deviceId, string val, IdentifierType type, DateTimeOffset ts) =>
            _items.Add(new CapturedIdEvent { DeviceId = deviceId, IdentifierValue = val, IdentifierType = type, ReceivedAtUtc = ts });

        public Task AddAsync(CapturedIdEvent idEvent, CancellationToken ct) { _items.Add(idEvent); return Task.CompletedTask; }

        public Task<DateTimeOffset?> GetLatestReceivedTimeAsync(Guid deviceId, string val, IdentifierType type, CancellationToken ct) =>
            Task.FromResult(_items.Where(x => x.DeviceId == deviceId && x.IdentifierValue == val && x.IdentifierType == type)
                .OrderByDescending(x => x.ReceivedAtUtc)
                .Select(x => (DateTimeOffset?)x.ReceivedAtUtc)
                .FirstOrDefault());

        public Task<IReadOnlyList<CapturedIdEvent>> QueryAsync(IdEventFilter filter, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CapturedIdEvent>>(_items);

        public Task<CapturedIdEvent?> GetByEventIdAsync(long eventId, CancellationToken ct) =>
            Task.FromResult(_items.FirstOrDefault(x => x.EventId == eventId));

        public Task<IReadOnlyList<HourlyIdMetric>> GetHourlyMetricsAsync(DateOnly utcDate, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<HourlyIdMetric>>(Array.Empty<HourlyIdMetric>());
    }
}
