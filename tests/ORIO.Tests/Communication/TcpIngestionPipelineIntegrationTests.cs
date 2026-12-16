using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using ORIO.Communication.Composition;
using ORIO.Communication.Pipeline;
using ORIO.Core.Composition;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;
using ORIO.Persistence.Composition;
using ORIO.Persistence.Maintenance;
using ORIO.Protocols.Composition;
using ORIO.Protocols.Parsers;
using Xunit;

namespace ORIO.Tests.Communication;

public sealed class TcpIngestionPipelineIntegrationTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _dbPath;

    public TcpIngestionPipelineIntegrationTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"orio_e2e_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _dbPath = Path.Combine(_tempDir, "orio_e2e.db");
    }

    [Fact]
    public async Task EndToEnd_TcpClientTransport_FramesParsesValidatesAndPersistsLeadingZeroIds()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;

            var services = new ServiceCollection();
            services.AddOrioCore();
            services.AddOrioPersistence(_dbPath);
            services.AddOrioProtocols();
            services.AddOrioCommunication();
            services.AddSingleton<IEventBus, NoOpEventBus>();

            await using ServiceProvider provider = services.BuildServiceProvider();

            Guid deviceId;
            using (IServiceScope scope = provider.CreateScope())
            {
                await scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>().InitializeAsync(CancellationToken.None);

                var profile = new ParserProfile
                {
                    ProfileName = "E2E ASTM",
                    ParserKey = AstmE1394Parser.Key,
                    FramingMode = FramingMode.StxEtx,
                    MinIdLength = 4,
                    MaxIdLength = 20,
                    IsVerifiedForProduction = true,
                    CreatedAtUtc = DateTimeOffset.UtcNow,
                    UpdatedAtUtc = DateTimeOffset.UtcNow
                };

                var device = new DeviceConfiguration
                {
                    DeviceCode = "E2E-01",
                    DeviceName = "Máy Kiểm Thử E2E",
                    ConnectionType = ConnectionType.SerialToTcpClient,
                    TcpHost = "127.0.0.1",
                    TcpPort = port,
                    ParserProfileId = profile.ProfileId,
                    TargetIdentifierType = IdentifierType.SampleId,
                    DuplicateWindowSeconds = 300,
                    IsEnabled = true,
                    CreatedAtUtc = DateTimeOffset.UtcNow,
                    UpdatedAtUtc = DateTimeOffset.UtcNow
                };
                deviceId = device.DeviceId;

                await scope.ServiceProvider.GetRequiredService<IParserProfileRepository>().UpsertAsync(profile, CancellationToken.None);
                await scope.ServiceProvider.GetRequiredService<IDeviceRepository>().AddAsync(device, CancellationToken.None);
                await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(CancellationToken.None);
            }

            IDeviceIngestionOrchestrator orchestrator = provider.GetRequiredService<IDeviceIngestionOrchestrator>();
            await orchestrator.StartDeviceAsync(deviceId, CancellationToken.None);

            using TcpClient serverSide = await listener.AcceptTcpClientAsync();
            await using NetworkStream stream = serverSide.GetStream();

            byte[] astm1 = [0x02, .. Encoding.ASCII.GetBytes("1H|\\^&|||SIM\r2P|1||PAT-01\r3O|1|00077889||^^^TSH\r"), 0x03];
            await stream.WriteAsync(astm1);
            await stream.FlushAsync();
            await Task.Delay(250);

            await stream.WriteAsync(astm1);
            await stream.FlushAsync();

            IReadOnlyList<CapturedIdEvent> saved = Array.Empty<CapturedIdEvent>();
            for (int i = 0; i < 30; i++)
            {
                using IServiceScope checkScope = provider.CreateScope();
                saved = await checkScope.ServiceProvider.GetRequiredService<IIdEventRepository>()
                    .QueryAsync(new IdEventFilter(DeviceId: deviceId), CancellationToken.None);
                if (saved.Count >= 2) break;
                await Task.Delay(100);
            }

            await orchestrator.StopAllAsync();

            Assert.Equal(2, saved.Count);
            Assert.All(saved, e => Assert.Equal("00077889", e.IdentifierValue));
            Assert.Contains(saved, e => e.DuplicateStatus == DuplicateStatus.Unique);
            Assert.Contains(saved, e => e.DuplicateStatus == DuplicateStatus.DuplicateInWindow);
        }
        finally
        {
            listener.Stop();
        }
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            try { Directory.Delete(_tempDir, recursive: true); } catch (IOException) { }
        }
    }

    private sealed class NoOpEventBus : IEventBus
    {
        public void Publish<TEvent>(TEvent domainEvent) where TEvent : class { }
        public IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : class => new DummySub();
        private sealed class DummySub : IDisposable { public void Dispose() { } }
    }
}
