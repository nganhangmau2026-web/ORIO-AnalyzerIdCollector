using System.Globalization;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ORIO.Persistence.Context;

public sealed class UtcDateTimeOffsetToIsoStringConverter : ValueConverter<DateTimeOffset, string>
{
    private const string IsoFormat = "yyyy-MM-ddTHH:mm:ss.fffffffZ";

    public UtcDateTimeOffsetToIsoStringConverter()
        : base(
            value => value.ToUniversalTime().ToString(IsoFormat, CultureInfo.InvariantCulture),
            text => DateTimeOffset.Parse(
                text,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal))
    {
    }
}
