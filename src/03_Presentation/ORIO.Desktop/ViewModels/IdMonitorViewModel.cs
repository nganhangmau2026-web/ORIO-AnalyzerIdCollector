using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;
using ORIO.Core.Shared;
using ORIO.Desktop.Services;

namespace ORIO.Desktop.ViewModels;

public sealed class IdEventRowItem
{
    public IdEventRowItem(CapturedIdEvent entity, bool maskIdentifier)
    {
        Entity = entity;
        EventId = entity.EventId;
        TimeText = entity.ReceivedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
        DeviceDisplay = $"{entity.DeviceCode} – {entity.DeviceName}";
        IdentifierTypeText = entity.IdentifierType.ToString();
        DisplayId = string.IsNullOrEmpty(entity.IdentifierValue)
            ? "(Không trích xuất được)"
            : (maskIdentifier ? IdMaskingUtility.Mask(entity.IdentifierValue) : entity.IdentifierValue);
        ParseStatusText = entity.ParseStatus switch
        {
            ParseStatus.Success => "Thành công",
            ParseStatus.Unparsed => "Chưa phân tích",
            ParseStatus.NeedsConfiguration => "Chưa cấu hình Parser",
            ParseStatus.InvalidIdentifier => "ID không hợp lệ",
            _ => "Lỗi phân tích"
        };
        DuplicateStatusText = entity.DuplicateStatus switch
        {
            DuplicateStatus.Unique => "Mới",
            DuplicateStatus.DuplicateInWindow => "Trùng (trong cửa sổ)",
            DuplicateStatus.RepeatHistorical => "Lặp lịch sử",
            _ => entity.DuplicateStatus.ToString()
        };
        SourceConnection = entity.SourceConnection;
    }

    public CapturedIdEvent Entity { get; }
    public long EventId { get; }
    public string TimeText { get; }
    public string DeviceDisplay { get; }
    public string IdentifierTypeText { get; }
    public string DisplayId { get; }
    public string ParseStatusText { get; }
    public string DuplicateStatusText { get; }
    public string SourceConnection { get; }
}

public sealed class IdMonitorViewModel : ObservableObject, IDisposable
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly IDisposable _idSub;

    private string _searchText = string.Empty;
    private DeviceConfiguration? _selectedDeviceFilter;
    private string _selectedStatusFilter = "Tất cả";
    private bool _maskIdsOnScreen;
    private bool _onlyToday = true;
    private IdEventRowItem? _selectedRow;
    private string _statusMessage = "Sẵn sàng theo dõi ID thời gian thực.";

    public IdMonitorViewModel(
        IServiceScopeFactory scopeFactory,
        IEventBus eventBus,
        TimeProvider timeProvider)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

        Rows = [];
        DeviceFilters = [];
        StatusFilters = ["Tất cả", "Thành công", "Trùng (trong cửa sổ)", "Chưa phân tích / Lỗi"];

        RefreshCommand = new AsyncRelayCommand(LoadAsync);
        CopySelectedIdCommand = new RelayCommand(CopySelectedId);
        ExportCsvCommand = new AsyncRelayCommand(ExportCsvAsync);

        _idSub = eventBus.Subscribe<IdCapturedDomainEvent>(_ => ScheduleLoad());
    }

    public ObservableCollection<IdEventRowItem> Rows { get; }
    public ObservableCollection<DeviceConfiguration> DeviceFilters { get; }
    public IReadOnlyList<string> StatusFilters { get; }

    public IAsyncRelayCommand RefreshCommand { get; }
    public IRelayCommand CopySelectedIdCommand { get; }
    public IAsyncRelayCommand ExportCsvCommand { get; }

    public string SearchText { get => _searchText; set => SetProperty(ref _searchText, value); }
    public DeviceConfiguration? SelectedDeviceFilter { get => _selectedDeviceFilter; set => SetProperty(ref _selectedDeviceFilter, value); }
    public string SelectedStatusFilter { get => _selectedStatusFilter; set => SetProperty(ref _selectedStatusFilter, value); }

    public bool MaskIdsOnScreen
    {
        get => _maskIdsOnScreen;
        set
        {
            if (SetProperty(ref _maskIdsOnScreen, value))
            {
                _ = LoadAsync();
            }
        }
    }

    public bool OnlyToday { get => _onlyToday; set => SetProperty(ref _onlyToday, value); }
    public IdEventRowItem? SelectedRow { get => _selectedRow; set => SetProperty(ref _selectedRow, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }

    public async Task LoadAsync()
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IDeviceRepository deviceRepo = scope.ServiceProvider.GetRequiredService<IDeviceRepository>();
        IIdEventRepository idRepo = scope.ServiceProvider.GetRequiredService<IIdEventRepository>();

        IReadOnlyList<DeviceConfiguration> devices = await deviceRepo.GetAllAsync(CancellationToken.None);
        Guid? prevSelectedId = SelectedDeviceFilter?.DeviceId;

        DeviceFilters.Clear();
        var allStub = new DeviceConfiguration { DeviceId = Guid.Empty, DeviceCode = "ALL", DeviceName = "Tất cả thiết bị" };
        DeviceFilters.Add(allStub);
        foreach (DeviceConfiguration d in devices)
        {
            DeviceFilters.Add(d);
        }

        SelectedDeviceFilter = prevSelectedId.HasValue
            ? DeviceFilters.FirstOrDefault(d => d.DeviceId == prevSelectedId.Value) ?? allStub
            : allStub;

        DateTimeOffset? fromUtc = null;
        if (OnlyToday)
        {
            DateTime todayLocal = _timeProvider.GetUtcNow().ToLocalTime().Date;
            fromUtc = new DateTimeOffset(todayLocal, TimeZoneInfo.Local.GetUtcOffset(todayLocal)).ToUniversalTime();
        }

        Guid? filterDeviceId = SelectedDeviceFilter is { DeviceId: var id } && id != Guid.Empty ? id : null;
        ParseStatus? parseFilter = SelectedStatusFilter switch
        {
            "Thành công" => ParseStatus.Success,
            "Chưa phân tích / Lỗi" => ParseStatus.Unparsed,
            _ => null
        };
        DuplicateStatus? dupFilter = SelectedStatusFilter == "Trùng (trong cửa sổ)"
            ? DuplicateStatus.DuplicateInWindow
            : null;

        IReadOnlyList<CapturedIdEvent> items = await idRepo.QueryAsync(
            new IdEventFilter(
                FromUtc: fromUtc,
                DeviceId: filterDeviceId,
                SearchIdentifier: string.IsNullOrWhiteSpace(SearchText) ? null : SearchText,
                ParseStatus: parseFilter,
                DuplicateStatus: dupFilter,
                Take: 500),
            CancellationToken.None);

        Rows.Clear();
        foreach (CapturedIdEvent item in items)
        {
            Rows.Add(new IdEventRowItem(item, MaskIdsOnScreen));
        }

        StatusMessage = $"Hiển thị {Rows.Count} sự kiện nhận ID từ SQLite.";
    }

    private void CopySelectedId()
    {
        if (SelectedRow is null || string.IsNullOrEmpty(SelectedRow.Entity.IdentifierValue))
        {
            StatusMessage = "Vui lòng chọn một dòng có ID hợp lệ để sao chép.";
            return;
        }

        Clipboard.SetText(SelectedRow.Entity.IdentifierValue);
        StatusMessage = MaskIdsOnScreen
            ? "Đã sao chép ID đầy đủ vào Clipboard (đang bật ẩn bớt trên màn hình)."
            : $"Đã sao chép chính xác ID '{SelectedRow.Entity.IdentifierValue}' vào Clipboard.";
    }

    private async Task ExportCsvAsync()
    {
        if (Rows.Count == 0)
        {
            StatusMessage = "Không có dữ liệu để xuất CSV.";
            return;
        }

        var dialog = new SaveFileDialog
        {
            Filter = "CSV files (*.csv)|*.csv",
            FileName = $"ORIO_IDs_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        await CsvExportService.ExportIdEventsAsync(dialog.FileName, Rows.Select(r => r.Entity), CancellationToken.None);
        StatusMessage = $"Đã xuất {Rows.Count} bản ghi ra CSV (giữ nguyên số 0 đầu): {dialog.FileName}";
    }

    private void ScheduleLoad()
    {
        Application.Current?.Dispatcher.BeginInvoke(new Action(() => _ = LoadAsync()));
    }

    public void Dispose() => _idSub.Dispose();
}
