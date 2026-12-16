namespace ORIO.Core.Shared;

public static class IdMaskingUtility
{
    public static string Mask(string? identifierValue, int visiblePrefix = 2, int visibleSuffix = 2)
    {
        if (string.IsNullOrEmpty(identifierValue))
        {
            return string.Empty;
        }

        if (visiblePrefix < 0) visiblePrefix = 0;
        if (visibleSuffix < 0) visibleSuffix = 0;

        int totalVisible = visiblePrefix + visibleSuffix;
        if (identifierValue.Length <= totalVisible)
        {
            return new string('*', identifierValue.Length);
        }

        string prefix = visiblePrefix > 0 ? identifierValue[..visiblePrefix] : string.Empty;
        string suffix = visibleSuffix > 0 ? identifierValue[^visibleSuffix..] : string.Empty;
        int maskedLength = identifierValue.Length - totalVisible;

        return string.Concat(prefix, new string('*', maskedLength), suffix);
    }
}
