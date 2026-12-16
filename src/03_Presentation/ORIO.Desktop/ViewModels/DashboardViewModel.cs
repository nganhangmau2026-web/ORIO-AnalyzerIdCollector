using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using ORIO.Communication.Pipeline;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;

namespace ORIO.Desktop.ViewModels;

public sealed record HourlyBarItem(string HourLabel, int TotalCount, double BarHeightPx, string TooltipText);

public sealed class DashboardViewModel : ObservableObject, IDisposable
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDeviceIngestionOrchestrator _orchestrator;
    private readonly TimeProvider _timeProvider;
    private readonly IDisposable _idSub;
    private readonly IDisposable _statusSub;

    private int _totalDevices;
    private int _connectedDevices;
    private int _disconnectedDevices;
    private int _todayTotalIds;
    private int _todaySuccessIds;
    private int _todayDuplicateIds;
    private int _todayUnparsedCount;
    private string _lastUpdatedText = "Chưa có dữ liệu mới";

    public DashboardViewModel(
        IServiceScopeFactory scopeFactory,
        IDeviceIngestionOrchestrator orchestrator,
        IEventBus eventBus,
        TimeProvider timeProvider)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _orchestrator = orchestrator ?? throw new ArgumentNullException(nameof(orchestrator));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

        HourlyBars = [];
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);

        _idSub = eventBus.Subscribe<IdCapturedDomainEvent>(_ => ScheduleRefresh());
        _statusSub = eventBus.Subscribe<DeviceStatusChangedEvent>(_ => ScheduleRefresh());
    }

    public ObservableCollection<HourlyBarItem> HourlyBars { get; }
    public IAsyncRelayCommand RefreshCommand { get; }

    public int TotalDevices { get => _totalDevices; private set => SetProperty(ref _totalDevices, value); }
    public int ConnectedDevices { get => _connectedDevices; private set => SetProperty(ref _connectedDevices, value); }
    public int DisconnectedDevices { get => _disconnectedDevices; private set => SetProperty(ref _disconnectedDevices, value); }
    public int TodayTotalIds { get => _todayTotalIds; private set => SetProperty(ref _todayTotalIds, value); }
    public int TodaySuccessIds { get => _todaySuccessIds; private set => SetProperty(ref _todaySuccessIds, value); }
    public int TodayDuplicateIds { get => _todayDuplicateIds; private set => SetProperty(ref _todayDuplicateIds, value); }
    public int TodayUnparsedCount { get => _todayUnparsedCount; private set => SetProperty(ref _todayUnparsedCount, value); }
    public string LastUpdatedText { get => _lastUpdatedText; private set => SetProperty(ref _lastUpdatedText, value); }

    public async Task RefreshAsync()
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IDeviceRepository deviceRepo = scope.ServiceProvider.GetRequiredService<IDeviceRepository>();
        IIdEventRepository idRepo = scope.ServiceProvider.GetRequiredService<IIdEventRepository>();

        IReadOnlyList<DeviceConfiguration> devices = await deviceRepo.GetAllAsync(CancellationToken.None);
        IReadOnlyList<DeviceRuntimeSnapshot> snapshots = _orchestrator.GetSnapshots(devices);

        DateTimeOffset nowUtc = _timeProvider.GetUtcNow();
        DateOnly todayUtc = DateOnly.FromDateTime(nowUtc.UtcDateTime);
        IReadOnlyList<HourlyIdMetric> hourly = await idRepo.GetHourlyMetricsAsync(todayUtc, CancellationToken.None);

        TotalDevices = devices.Count;
        ConnectedDevices = snapshots.Count(s => s.Status is DeviceStatus.Connected or DeviceStatus.Receiving);
        DisconnectedDevices = Math.Max(0, TotalDevices - ConnectedDevices);

        TodayTotalIds = hourly.Sum(h => h.TotalCount);
        TodaySuccessIds = hourly.Sum(h => h.UniqueCount);
        TodayDuplicateIds = hourly.Sum(h => h.DuplicateCount);
        TodayUnparsedCount = hourly.Sum(h => h.UnparsedCount);

        int maxCount = Math.Max(1, hourly.Count > 0 ? hourly.Max(h => h.TotalCount) : 1);
        var byHour = hourly.ToDictionary(h => h.HourOfDay);

        HourlyBars.Clear();
        for (int hour = 0; hour < 24; hour++)
        {
            int count = byHour.TryGetValue(hour, out HourlyIdMetric? metric) ? metric.TotalCount : 0;
            double height = count == 0 ? 4 : Math.Max(10, (double)count / maxCount * 160.0);
            string tooltip = $"{hour:D2}:00 UTC | Tổng: {count}";
            HourlyBars.Add(new HourlyBarItem($"{hour:D2}h", count, height, tooltip));
        }

        LastUpdatedText = $"Cập nhật từ SQLite lúc {nowUtc.ToLocalTime():HH:mm:ss}";
    }

    private void ScheduleRefresh()
    {
        Application.Current?.Dispatcher.BeginInvoke(new Action(() => _ = RefreshAsync()));
    }

    public void Dispose()
    {
        _idSub.Dispose();
        _statusSub.Dispose();
    }
}
