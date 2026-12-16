using ORIO.Core.Contracts;
using ORIO.Core.Domain.Enums;
using ORIO.Core.Domain.ValueObjects;

namespace ORIO.Core.Services;

public interface IDuplicateDetector
{
    Task<DuplicateStatus> ClassifyAsync(
        Guid deviceId,
        AnalyzerIdentifier identifier,
        IdentifierType identifierType,
        int duplicateWindowSeconds,
        CancellationToken cancellationToken);
}

public sealed class DuplicateDetector : IDuplicateDetector
{
    private readonly IIdEventRepository _idEventRepository;
    private readonly TimeProvider _timeProvider;

    public DuplicateDetector(IIdEventRepository idEventRepository, TimeProvider timeProvider)
    {
        _idEventRepository = idEventRepository ?? throw new ArgumentNullException(nameof(idEventRepository));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<DuplicateStatus> ClassifyAsync(
        Guid deviceId,
        AnalyzerIdentifier identifier,
        IdentifierType identifierType,
        int duplicateWindowSeconds,
        CancellationToken cancellationToken)
    {
        DateTimeOffset? lastReceivedUtc = await _idEventRepository
            .GetLatestReceivedTimeAsync(deviceId, identifier.Value, identifierType, cancellationToken)
            .ConfigureAwait(false);

        if (lastReceivedUtc is null)
        {
            return DuplicateStatus.Unique;
        }

        if (duplicateWindowSeconds <= 0)
        {
            return DuplicateStatus.RepeatHistorical;
        }

        DateTimeOffset nowUtc = _timeProvider.GetUtcNow();
        TimeSpan elapsed = nowUtc - lastReceivedUtc.Value;

        return elapsed <= TimeSpan.FromSeconds(duplicateWindowSeconds)
            ? DuplicateStatus.DuplicateInWindow
            : DuplicateStatus.RepeatHistorical;
    }
}
