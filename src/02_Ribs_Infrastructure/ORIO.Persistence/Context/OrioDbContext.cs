using Microsoft.EntityFrameworkCore;
using ORIO.Core.Domain.Entities;

namespace ORIO.Persistence.Context;

public sealed class OrioDbContext : DbContext
{
    public OrioDbContext(DbContextOptions<OrioDbContext> options)
        : base(options)
    {
    }

    public DbSet<DeviceConfiguration> Devices => Set<DeviceConfiguration>();
    public DbSet<ParserProfile> ParserProfiles => Set<ParserProfile>();
    public DbSet<CapturedIdEvent> CapturedIdEvents => Set<CapturedIdEvent>();
    public DbSet<DeviceConnectionLog> DeviceConnectionLogs => Set<DeviceConnectionLog>();
    public DbSet<AuditLogEntry> AuditLogs => Set<AuditLogEntry>();
    public DbSet<ApplicationSetting> ApplicationSettings => Set<ApplicationSetting>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTimeOffset>()
            .HaveConversion<UtcDateTimeOffsetToIsoStringConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrioDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
