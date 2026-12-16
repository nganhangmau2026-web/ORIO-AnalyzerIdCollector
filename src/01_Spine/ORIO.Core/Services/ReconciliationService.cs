namespace ORIO.Core.Services;

public sealed record ReconciliationResult(
    IReadOnlyList<string> MatchedIds,
    IReadOnlyList<string> MissingInOrio,
    IReadOnlyList<string> ExtraInOrio)
{
    public double MatchRatePercent =>
        (MatchedIds.Count + MissingInOrio.Count) == 0
            ? 100.0
            : Math.Round((double)MatchedIds.Count * 100.0 / (MatchedIds.Count + MissingInOrio.Count), 2);
}

public interface IReconciliationService
{
    ReconciliationResult Compare(IEnumerable<string> middlewareReferenceIds, IEnumerable<string> orioCapturedIds);
}

/// <summary>
/// So khớp chính xác từng ký tự (bảo toàn số 0 đầu) giữa danh sách ID phần mềm trung gian và ORIO.
/// </summary>
public sealed class ReconciliationService : IReconciliationService
{
    public ReconciliationResult Compare(
        IEnumerable<string> middlewareReferenceIds,
        IEnumerable<string> orioCapturedIds)
    {
        ArgumentNullException.ThrowIfNull(middlewareReferenceIds);
        ArgumentNullException.ThrowIfNull(orioCapturedIds);

        var referenceSet = new HashSet<string>(
            middlewareReferenceIds
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim()),
            StringComparer.Ordinal);

        var orioSet = new HashSet<string>(
            orioCapturedIds
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim()),
            StringComparer.Ordinal);

        List<string> matched = referenceSet.Intersect(orioSet, StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList();
        List<string> missingInOrio = referenceSet.Except(orioSet, StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList();
        List<string> extraInOrio = orioSet.Except(referenceSet, StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList();

        return new ReconciliationResult(matched, missingInOrio, extraInOrio);
    }
}
