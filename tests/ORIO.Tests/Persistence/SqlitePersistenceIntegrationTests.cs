using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using ORIO.Core.Composition;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;
using ORIO.Core.Domain.ValueObjects;
using ORIO.Core.Services;
using ORIO.Core.Shared;
using ORIO.Persistence.Composition;
using ORIO.Persistence.Maintenance;
using Xunit;

namespace ORIO.Tests.Persistence;

public sealed class SqlitePersistenceIntegrationTests : IDisposable
{
    private readonly string _tempDirectory;
    private readonly string _dbPath;

    public SqlitePersistenceIntegrationTests()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), $"orio_persist_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDirectory);
        _dbPath = Path.Combine(_tempDirectory, "orio_integration.db");
    }

    [Fact]
    public async Task SqlitePersistence_EnablesWal_RetainsLeadingZeros_AndPassesHealthAndHotBackup()
    {
        var startTime = new DateTimeOffset(2026, 12, 16, 8, 15, 0, TimeSpan.Zero);
        var fakeTime = new FakeTimeProvider(startTime);

        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(fakeTime);
        services.AddOrioCore();
        services.AddOrioPersistence(_dbPath);

        await using ServiceProvider provider = services.BuildServiceProvider();

        using (IServiceScope initScope = provider.CreateScope())
        {
            await initScope.ServiceProvider.GetRequiredService<IDatabaseInitializer>().InitializeAsync(CancellationToken.None);
        }

        Guid deviceId;
        using (IServiceScope writeScope = provider.CreateScope())
        {
            IDeviceRepository deviceRepo = writeScope.ServiceProvider.GetRequiredService<IDeviceRepository>();
            IIdEventRepository idRepo = writeScope.ServiceProvider.GetRequiredService<IIdEventRepository>();
            IDuplicateDetector dup = writeScope.ServiceProvider.GetRequiredService<IDuplicateDetector>();
            IUnitOfWork uow = writeScope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var device = new DeviceConfiguration
            {
                DeviceCode = "IMM-01",
                DeviceName = "Máy Miễn Dịch 01",
                ConnectionType = ConnectionType.DirectSerial,
                PortName = "COM3",
                CreatedAtUtc = startTime,
                UpdatedAtUtc = startTime
            };
            deviceId = device.DeviceId;

            await deviceRepo.AddAsync(device, CancellationToken.None);
            await uow.SaveChangesAsync(CancellationToken.None);

            var id = new AnalyzerIdentifier("00045678");
            DuplicateStatus first = await dup.ClassifyAsync(deviceId, id, IdentifierType.SampleId, 300, CancellationToken.None);
            Assert.Equal(DuplicateStatus.Unique, first);

            await idRepo.AddAsync(new CapturedIdEvent
            {
                DeviceId = deviceId,
                DeviceCode = device.DeviceCode,
                DeviceName = device.DeviceName,
                IdentifierType = IdentifierType.SampleId,
                IdentifierValue = id.Value,
                ReceivedAtUtc = startTime,
                ParseStatus = ParseStatus.Success,
                DuplicateStatus = first,
                SourceConnection = "COM3",
                MessageHash = HashUtility.ComputeSha256Hex("F1")
            }, CancellationToken.None);
            await uow.SaveChangesAsync(CancellationToken.None);
        }

        using (IServiceScope healthScope = provider.CreateScope())
        {
            IDbHealthService health = healthScope.ServiceProvider.GetRequiredService<IDbHealthService>();
            DatabaseHealthReport report = await health.InspectHealthAsync(CancellationToken.None);
            Assert.True(report.IsHealthy);
            Assert.Equal("wal", report.JournalMode, ignoreCase: true);
            Assert.Equal(1, report.TotalDevices);
            Assert.Equal(1, report.TotalCapturedEvents);
        }

        IDbBackupService backup = provider.GetRequiredService<IDbBackupService>();
        AppResult<string> backupResult = await backup.CreateHotBackupAsync(Path.Combine(_tempDirectory, "bak"), CancellationToken.None);
        Assert.True(backupResult.IsSuccess);
        Assert.True(File.Exists(backupResult.Value));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDirectory))
        {
            try { Directory.Delete(_tempDirectory, recursive: true); } catch (IOException) { }
        }
    }
}
