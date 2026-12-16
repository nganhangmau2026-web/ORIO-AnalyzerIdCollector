using System.IO;
using System.Collections.ObjectModel;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using ORIO.Api.Hosting;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;
using ORIO.Core.Services;
using ORIO.Core.Shared;

namespace ORIO.Desktop.ViewModels;

public sealed class SystemLogsViewModel : ObservableObject
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDbBackupService _backupService;
    private readonly IReconciliationService _reconciliationService;
    private readonly IEmbeddedApiHost _apiHost;
    private readonly TimeProvider _timeProvider;

    private string _middlewareIdsText = string.Empty;
    private string _reconciliationSummary = "Dán danh sách ID (mỗi dòng 1 mã) từ phần mềm trung gian để đối chiếu với SQLite hôm nay.";
    private string _missingIdsText = string.Empty;
    private string _extraIdsText = string.Empty;

    private string _healthSummary = "Bấm 'Kiểm tra sức khỏe SQLite' để chẩn đoán PRAGMA quick_check.";
    private int _apiPort = 5055;
    private bool _allowLanApi;
    private string _apiKey = string.Empty;
    private string _apiStatusText = "Read-Only REST API đang TẮT (chỉ chạy khi bật thủ công).";
    private string _statusMessage = "Sẵn sàng tra cứu nhật ký hệ thống & Bác sĩ Dữ liệu.";

    public SystemLogsViewModel(
        IServiceScopeFactory scopeFactory,
        IDbBackupService backupService,
        IReconciliationService reconciliationService,
        IEmbeddedApiHost apiHost,
        TimeProvider timeProvider)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _backupService = backupService ?? throw new ArgumentNullException(nameof(backupService));
        _reconciliationService = reconciliationService ?? throw new ArgumentNullException(nameof(reconciliationService));
        _apiHost = apiHost ?? throw new ArgumentNullException(nameof(apiHost));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

        ConnectionLogs = [];
        AuditLogs = [];

        RefreshLogsCommand = new AsyncRelayCommand(LoadAsync);
        ExportLogsCommand = new AsyncRelayCommand(ExportLogsAsync);
        RunReconciliationCommand = new AsyncRelayCommand(RunReconciliationAsync);
        CheckHealthCommand = new AsyncRelayCommand(CheckHealthAsync);
        HotBackupCommand = new AsyncRelayCommand(RunHotBackupAsync);
        ToggleApiCommand = new AsyncRelayCommand(ToggleApiAsync);
    }

    public ObservableCollection<DeviceConnectionLog> ConnectionLogs { get; }
    public ObservableCollection<AuditLogEntry> AuditLogs { get; }

    public IAsyncRelayCommand RefreshLogsCommand { get; }
    public IAsyncRelayCommand ExportLogsCommand { get; }
    public IAsyncRelayCommand RunReconciliationCommand { get; }
    public IAsyncRelayCommand CheckHealthCommand { get; }
    public IAsyncRelayCommand HotBackupCommand { get; }
    public IAsyncRelayCommand ToggleApiCommand { get; }

    public string MiddlewareIdsText { get => _middlewareIdsText; set => SetProperty(ref _middlewareIdsText, value); }
    public string ReconciliationSummary { get => _reconciliationSummary; private set => SetProperty(ref _reconciliationSummary, value); }
    public string MissingIdsText { get => _missingIdsText; private set => SetProperty(ref _missingIdsText, value); }
    public string ExtraIdsText { get => _extraIdsText; private set => SetProperty(ref _extraIdsText, value); }

    public string HealthSummary { get => _healthSummary; private set => SetProperty(ref _healthSummary, value); }
    public int ApiPort { get => _apiPort; set => SetProperty(ref _apiPort, value); }
    public bool AllowLanApi { get => _allowLanApi; set => SetProperty(ref _allowLanApi, value); }
    public string ApiKey { get => _apiKey; set => SetProperty(ref _apiKey, value); }
    public string ApiStatusText { get => _apiStatusText; private set => SetProperty(ref _apiStatusText, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }

    public async Task LoadAsync()
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IConnectionLogRepository connRepo = scope.ServiceProvider.GetRequiredService<IConnectionLogRepository>();
        IAuditLogRepository auditRepo = scope.ServiceProvider.GetRequiredService<IAuditLogRepository>();

        IReadOnlyList<DeviceConnectionLog> connLogs = await connRepo.GetRecentAsync(null, 300, CancellationToken.None);
        ConnectionLogs.Clear();
        foreach (DeviceConnectionLog item in connLogs) ConnectionLogs.Add(item);

        IReadOnlyList<AuditLogEntry> audits = await auditRepo.GetRecentAsync(300, CancellationToken.None);
        AuditLogs.Clear();
        foreach (AuditLogEntry item in audits) AuditLogs.Add(item);

        await CheckHealthAsync();
        StatusMessage = $"Đã tải {ConnectionLogs.Count} nhật ký kết nối và {AuditLogs.Count} nhật ký quản trị.";
    }

    private async Task ExportLogsAsync()
    {
        var dialog = new SaveFileDialog
        {
            Filter = "Text Log (*.txt)|*.txt",
            FileName = $"ORIO_SystemLogs_{DateTime.Now:yyyyMMdd_HHmmss}.txt"
        };

        if (dialog.ShowDialog() != true) return;

        var sb = new StringBuilder();
        sb.AppendLine("=== ORIO ANALYZER ID COLLECTOR - NHẬT KÝ KẾT NỐI ===");
        foreach (DeviceConnectionLog log in ConnectionLogs)
        {
            sb.AppendLine($"[{log.OccurredAtUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}] [{log.Severity}] [{log.DeviceCode}] {log.EventType} ({log.ErrorCode}): {log.Details}");
        }

        sb.AppendLine();
        sb.AppendLine("=== NHẬT KÝ KIỂM TOÁN QUẢN TRỊ ===");
        foreach (AuditLogEntry a in AuditLogs)
        {
            sb.AppendLine($"[{a.OccurredAtUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}] [{a.ActorName}] {a.ActionType} -> {a.TargetEntity} | {a.ChangeSummaryJson}");
        }

        await File.WriteAllTextAsync(dialog.FileName, sb.ToString(), Encoding.UTF8);
        StatusMessage = $"Đã xuất nhật ký bảo trì ra tệp: {dialog.FileName}";
    }

    private async Task RunReconciliationAsync()
    {
        string[] referenceIds = (MiddlewareIdsText ?? string.Empty)
            .Split(['\r', '\n', ',', ';', '\t'], StringSplitOptions.RemoveEmptyEntries);

        DateTime todayLocal = _timeProvider.GetUtcNow().ToLocalTime().Date;
        DateTimeOffset fromUtc = new DateTimeOffset(todayLocal, TimeZoneInfo.Local.GetUtcOffset(todayLocal)).ToUniversalTime();

        using IServiceScope scope = _scopeFactory.CreateScope();
        IIdEventRepository idRepo = scope.ServiceProvider.GetRequiredService<IIdEventRepository>();
        IReadOnlyList<CapturedIdEvent> todayEvents = await idRepo.QueryAsync(
            new IdEventFilter(FromUtc: fromUtc, ParseStatus: ParseStatus.Success, Take: 5000),
            CancellationToken.None);

        ReconciliationResult diff = _reconciliationService.Compare(
            referenceIds,
            todayEvents.Select(e => e.IdentifierValue));

        ReconciliationSummary =
            $"Tỷ lệ khớp: {diff.MatchRatePercent:0.##}% | Khớp 100%: {diff.MatchedIds.Count} | " +
            $"ORIO thiếu: {diff.MissingInOrio.Count} | ORIO dư/ngoài danh sách: {diff.ExtraInOrio.Count}";
        MissingIdsText = diff.MissingInOrio.Count == 0 ? "(Không thiếu ID nào)" : string.Join(Environment.NewLine, diff.MissingInOrio);
        ExtraIdsText = diff.ExtraInOrio.Count == 0 ? "(Không có ID dư)" : string.Join(Environment.NewLine, diff.ExtraInOrio);
    }

    private async Task CheckHealthAsync()
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IDbHealthService healthService = scope.ServiceProvider.GetRequiredService<IDbHealthService>();
        DatabaseHealthReport report = await healthService.InspectHealthAsync(CancellationToken.None);

        HealthSummary =
            $"Trạng thái: {(report.IsHealthy ? "KHỎE MẠNH (OK)" : "CẢNH BÁO")} | " +
            $"PRAGMA quick_check: {report.IntegrityResult} | Journal Mode: {report.JournalMode.ToUpperInvariant()} | " +
            $"Dung lượng: {report.DatabaseSizeBytes / 1024.0:0.0} KB | Thiết bị: {report.TotalDevices} | Tổng sự kiện ID: {report.TotalCapturedEvents}\n" +
            $"Đường dẫn DB: {report.DatabasePath}";
    }

    private async Task RunHotBackupAsync()
    {
        string backupDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ORIO",
            "AnalyzerIdCollector",
            "Backups");

        AppResult<string> result = await _backupService.CreateHotBackupAsync(backupDir, CancellationToken.None);
        StatusMessage = result.IsSuccess ? $"Sao lưu nóng thành công: {result.Value}" : (result.ErrorMessage ?? "Sao lưu thất bại.");
    }

    private async Task ToggleApiAsync()
    {
        if (_apiHost.IsRunning)
        {
            await _apiHost.StopAsync(CancellationToken.None);
            ApiStatusText = "Read-Only REST API đã TẮT.";
            return;
        }

        AppResult<string> startResult = await _apiHost.StartAsync(
            new ApiHostOptions(ApiPort, AllowLanApi, string.IsNullOrWhiteSpace(ApiKey) ? null : ApiKey.Trim()),
            CancellationToken.None);

        ApiStatusText = startResult.IsSuccess
            ? $"ĐANG CHẠY (Chỉ đọc - GET): {startResult.Value}/api/ids/latest | {startResult.Value}/api/devices"
            : $"KHÔNG THỂ BẬT API: {startResult.ErrorMessage}";
    }
}
