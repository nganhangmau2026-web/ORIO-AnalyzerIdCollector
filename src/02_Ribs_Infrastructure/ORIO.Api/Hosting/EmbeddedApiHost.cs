using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ORIO.Api.Middleware;
using ORIO.Communication.Pipeline;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Shared;

namespace ORIO.Api.Hosting;

public sealed record ApiHostOptions(
    int Port = 5055,
    bool AllowLanAccess = false,
    string? ApiKey = null);

public interface IEmbeddedApiHost : IAsyncDisposable
{
    bool IsRunning { get; }
    string BaseUrl { get; }
    Task<AppResult<string>> StartAsync(ApiHostOptions options, CancellationToken cancellationToken);
    Task StopAsync(CancellationToken cancellationToken);
}

/// <summary>
/// REST API chỉ đọc (Read-Only) mặc định lắng nghe trên 127.0.0.1.
/// Khi bật truy cập LAN bắt buộc phải thiết lập API Key xác thực.
/// </summary>
public sealed class EmbeddedApiHost : IEmbeddedApiHost
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDeviceIngestionOrchestrator _orchestrator;
    private WebApplication? _app;

    public EmbeddedApiHost(IServiceScopeFactory scopeFactory, IDeviceIngestionOrchestrator orchestrator)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _orchestrator = orchestrator ?? throw new ArgumentNullException(nameof(orchestrator));
    }

    public bool IsRunning => _app is not null;
    public string BaseUrl { get; private set; } = string.Empty;

    public async Task<AppResult<string>> StartAsync(ApiHostOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.Port is < 1024 or > 65535)
        {
            return AppResult<string>.Failure("API_INVALID_PORT", "Cổng API phải nằm trong khoảng 1024–65535.");
        }

        if (options.AllowLanAccess && string.IsNullOrWhiteSpace(options.ApiKey))
        {
            return AppResult<string>.Failure(
                "API_KEY_REQUIRED_FOR_LAN",
                "Khi mở truy cập qua mạng LAN, bắt buộc phải cấu hình API Key bảo vệ.");
        }

        await StopAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            string host = options.AllowLanAccess ? "0.0.0.0" : "127.0.0.1";
            string listenUrl = $"http://{host}:{options.Port}";

            WebApplicationBuilder builder = WebApplication.CreateBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.UseUrls(listenUrl);

            WebApplication app = builder.Build();

            if (!string.IsNullOrWhiteSpace(options.ApiKey))
            {
                app.UseMiddleware<ApiKeyAuthMiddleware>(options.ApiKey);
            }

            MapReadOnlyEndpoints(app);

            await app.StartAsync(cancellationToken).ConfigureAwait(false);
            _app = app;
            BaseUrl = $"http://{(options.AllowLanAccess ? "localhost" : "127.0.0.1")}:{options.Port}";

            return AppResult<string>.Success(BaseUrl);
        }
        catch (Exception ex)
        {
            return AppResult<string>.Failure("API_START_FAILED", $"Không thể khởi chạy Read-Only API: {ex.Message}");
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_app is null)
        {
            return;
        }

        WebApplication app = _app;
        _app = null;
        BaseUrl = string.Empty;

        try
        {
            await app.StopAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await app.DisposeAsync().ConfigureAwait(false);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private void MapReadOnlyEndpoints(WebApplication app)
    {
        app.MapGet("/api/health", async (CancellationToken ct) =>
        {
            using IServiceScope scope = _scopeFactory.CreateScope();
            IDbHealthService health = scope.ServiceProvider.GetRequiredService<IDbHealthService>();
            DatabaseHealthReport report = await health.InspectHealthAsync(ct).ConfigureAwait(false);
            return Results.Ok(report);
        });

        app.MapGet("/api/devices", async (CancellationToken ct) =>
        {
            using IServiceScope scope = _scopeFactory.CreateScope();
            IDeviceRepository repo = scope.ServiceProvider.GetRequiredService<IDeviceRepository>();
            IReadOnlyList<DeviceConfiguration> devices = await repo.GetAllAsync(ct).ConfigureAwait(false);
            return Results.Ok(_orchestrator.GetSnapshots(devices));
        });

        app.MapGet("/api/devices/{id:guid}/status", async (Guid id, CancellationToken ct) =>
        {
            using IServiceScope scope = _scopeFactory.CreateScope();
            IDeviceRepository repo = scope.ServiceProvider.GetRequiredService<IDeviceRepository>();
            DeviceConfiguration? device = await repo.GetByIdAsync(id, ct).ConfigureAwait(false);
            if (device is null)
            {
                return Results.NotFound();
            }

            return Results.Ok(_orchestrator.GetDeviceSnapshot(device));
        });

        app.MapGet("/api/ids/latest", async (int? take, CancellationToken ct) =>
        {
            using IServiceScope scope = _scopeFactory.CreateScope();
            IIdEventRepository repo = scope.ServiceProvider.GetRequiredService<IIdEventRepository>();
            IReadOnlyList<CapturedIdEvent> items = await repo.QueryAsync(
                new IdEventFilter(Take: Math.Clamp(take ?? 50, 1, 500)),
                ct).ConfigureAwait(false);
            return Results.Ok(items);
        });

        app.MapGet("/api/ids", async (DateTimeOffset? from, DateTimeOffset? to, Guid? deviceId, int? take, CancellationToken ct) =>
        {
            using IServiceScope scope = _scopeFactory.CreateScope();
            IIdEventRepository repo = scope.ServiceProvider.GetRequiredService<IIdEventRepository>();
            IReadOnlyList<CapturedIdEvent> items = await repo.QueryAsync(
                new IdEventFilter(FromUtc: from, ToUtc: to, DeviceId: deviceId, Take: Math.Clamp(take ?? 200, 1, 2000)),
                ct).ConfigureAwait(false);
            return Results.Ok(items);
        });

        app.MapGet("/api/ids/{eventId:long}", async (long eventId, CancellationToken ct) =>
        {
            using IServiceScope scope = _scopeFactory.CreateScope();
            IIdEventRepository repo = scope.ServiceProvider.GetRequiredService<IIdEventRepository>();
            CapturedIdEvent? item = await repo.GetByEventIdAsync(eventId, ct).ConfigureAwait(false);
            return item is null ? Results.NotFound() : Results.Ok(item);
        });
    }
}
