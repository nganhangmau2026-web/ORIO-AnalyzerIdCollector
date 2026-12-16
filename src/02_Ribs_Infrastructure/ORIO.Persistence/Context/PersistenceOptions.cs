namespace ORIO.Persistence.Context;

public sealed class PersistenceOptions
{
    public string DatabaseFilePath { get; set; } = string.Empty;
    public int BusyTimeoutMs { get; set; } = 5000;
}
