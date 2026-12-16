using System.Collections.ObjectModel;
using System.Text;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;
using ORIO.Core.Domain.ValueObjects;
using ORIO.Core.Services;
using ORIO.Core.Shared;
using ORIO.Protocols.Diagnostics;

namespace ORIO.Desktop.ViewModels;

public sealed class ProtocolConfigViewModel : ObservableObject, IDisposable
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IProtocolRegistry _protocolRegistry;
    private readonly IIdValidationEngine _validationEngine;
    private readonly IDiagnosticTapService _diagnosticTapService;
    private readonly TimeProvider _timeProvider;
    private readonly IDisposable _tapSub;

    private ParserProfile? _selectedProfile;
    private Guid? _editingProfileId;
    private string _profileName = string.Empty;
    private string _parserKey = "ASTM_E1394";
    private FramingMode _framingMode = FramingMode.StxEtx;
    private string _frameConfigJson = "{\"MaxBufferBytes\":65536}";
    private string _extractionRulesJson = "{\"FieldDelimiter\":\"|\",\"ComponentDelimiter\":\"^\",\"PatientIdFieldIndex\":3,\"OrderSampleIdFieldIndex\":2}";
    private int _minIdLength = 4;
    private int _maxIdLength = 24;
    private string _allowedPattern = "^[A-Za-z0-9\\-_\\.]+$";
    private bool _isVerifiedForProduction;

    private DeviceConfiguration? _selectedXRayDevice;
    private string _xRayHexText = string.Empty;
    private string _xRayAsciiText = string.Empty;
    private string _xRayAdvisorText = "Chọn thiết bị và bấm 'Bật soi X-Ray (10 phút)' để quan sát gói tin thật (tự hủy sau 10 phút).";

    private IdentifierType _sandboxTargetType = IdentifierType.SampleId;
    private string _sandboxSampleInput = "1H|\\^&|||ROCHE-COBAS\r2P|1||PAT-9988\r3O|1|00012345||^^^TSH\r4R|1|^^^TSH|2.45";
    private string _sandboxResultSummary = "Chưa chạy kiểm thử Sandbox.";
    private bool _sandboxPassed;
    private string _statusMessage = "Mọi Parser Profile mới bắt buộc kiểm thử Sandbox đạt trước khi chuyển sang Production.";

    public ProtocolConfigViewModel(
        IServiceScopeFactory scopeFactory,
        IProtocolRegistry protocolRegistry,
        IIdValidationEngine validationEngine,
        IDiagnosticTapService diagnosticTapService,
        IEventBus eventBus,
        TimeProvider timeProvider)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _protocolRegistry = protocolRegistry ?? throw new ArgumentNullException(nameof(protocolRegistry));
        _validationEngine = validationEngine ?? throw new ArgumentNullException(nameof(validationEngine));
        _diagnosticTapService = diagnosticTapService ?? throw new ArgumentNullException(nameof(diagnosticTapService));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

        Profiles = [];
        Devices = [];
        ParserKeys = _protocolRegistry.RegisteredParserKeys.OrderBy(x => x).ToList();
        FramingModes = Enum.GetValues<FramingMode>();
        IdentifierTypes = Enum.GetValues<IdentifierType>();

        LoadCommand = new AsyncRelayCommand(LoadAsync);
        NewProfileCommand = new RelayCommand(PrepareNewProfile);
        RunSandboxTestCommand = new RelayCommand(RunSandboxTest);
        SaveProfileCommand = new AsyncRelayCommand(SaveProfileAsync);
        EnableXRayCommand = new RelayCommand(EnableXRay);
        DisableXRayCommand = new RelayCommand(DisableXRay);
        CaptureLatestToSandboxCommand = new RelayCommand(CaptureLatestToSandbox);

        _tapSub = eventBus.Subscribe<DiagnosticFrameCapturedEvent>(OnDiagnosticFrameCaptured);
    }

    public ObservableCollection<ParserProfile> Profiles { get; }
    public ObservableCollection<DeviceConfiguration> Devices { get; }
    public IReadOnlyList<string> ParserKeys { get; }
    public IReadOnlyList<FramingMode> FramingModes { get; }
    public IReadOnlyList<IdentifierType> IdentifierTypes { get; }

    public IAsyncRelayCommand LoadCommand { get; }
    public IRelayCommand NewProfileCommand { get; }
    public IRelayCommand RunSandboxTestCommand { get; }
    public IAsyncRelayCommand SaveProfileCommand { get; }
    public IRelayCommand EnableXRayCommand { get; }
    public IRelayCommand DisableXRayCommand { get; }
    public IRelayCommand CaptureLatestToSandboxCommand { get; }

    public ParserProfile? SelectedProfile
    {
        get => _selectedProfile;
        set
        {
            if (SetProperty(ref _selectedProfile, value) && value is not null)
            {
                _editingProfileId = value.ProfileId;
                ProfileName = value.ProfileName;
                ParserKey = value.ParserKey;
                FramingMode = value.FramingMode;
                FrameConfigJson = value.FrameConfigJson;
                ExtractionRulesJson = value.ExtractionRulesJson;
                MinIdLength = value.MinIdLength;
                MaxIdLength = value.MaxIdLength;
                AllowedPattern = value.AllowedCharactersPattern ?? string.Empty;
                IsVerifiedForProduction = value.IsVerifiedForProduction;
                SandboxPassed = value.IsVerifiedForProduction;
            }
        }
    }

    public string ProfileName { get => _profileName; set => SetProperty(ref _profileName, value); }
    public string ParserKey { get => _parserKey; set { if (SetProperty(ref _parserKey, value)) SandboxPassed = false; } }
    public FramingMode FramingMode { get => _framingMode; set => SetProperty(ref _framingMode, value); }
    public string FrameConfigJson { get => _frameConfigJson; set => SetProperty(ref _frameConfigJson, value); }
    public string ExtractionRulesJson { get => _extractionRulesJson; set { if (SetProperty(ref _extractionRulesJson, value)) SandboxPassed = false; } }
    public int MinIdLength { get => _minIdLength; set { if (SetProperty(ref _minIdLength, value)) SandboxPassed = false; } }
    public int MaxIdLength { get => _maxIdLength; set { if (SetProperty(ref _maxIdLength, value)) SandboxPassed = false; } }
    public string AllowedPattern { get => _allowedPattern; set { if (SetProperty(ref _allowedPattern, value)) SandboxPassed = false; } }
    public bool IsVerifiedForProduction { get => _isVerifiedForProduction; set => SetProperty(ref _isVerifiedForProduction, value); }

    public DeviceConfiguration? SelectedXRayDevice
    {
        get => _selectedXRayDevice;
        set { if (SetProperty(ref _selectedXRayDevice, value)) RefreshXRaySnapshot(); }
    }

    public string XRayHexText { get => _xRayHexText; private set => SetProperty(ref _xRayHexText, value); }
    public string XRayAsciiText { get => _xRayAsciiText; private set => SetProperty(ref _xRayAsciiText, value); }
    public string XRayAdvisorText { get => _xRayAdvisorText; private set => SetProperty(ref _xRayAdvisorText, value); }

    public IdentifierType SandboxTargetType { get => _sandboxTargetType; set => SetProperty(ref _sandboxTargetType, value); }
    public string SandboxSampleInput { get => _sandboxSampleInput; set => SetProperty(ref _sandboxSampleInput, value); }
    public string SandboxResultSummary { get => _sandboxResultSummary; private set => SetProperty(ref _sandboxResultSummary, value); }
    public bool SandboxPassed { get => _sandboxPassed; private set => SetProperty(ref _sandboxPassed, value); }
    public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }

    public async Task LoadAsync()
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IParserProfileRepository profileRepo = scope.ServiceProvider.GetRequiredService<IParserProfileRepository>();
        IDeviceRepository deviceRepo = scope.ServiceProvider.GetRequiredService<IDeviceRepository>();

        IReadOnlyList<ParserProfile> profiles = await profileRepo.GetAllAsync(CancellationToken.None);
        Profiles.Clear();
        foreach (ParserProfile p in profiles) Profiles.Add(p);

        IReadOnlyList<DeviceConfiguration> devices = await deviceRepo.GetAllAsync(CancellationToken.None);
        Guid? prevXRayId = SelectedXRayDevice?.DeviceId;
        Devices.Clear();
        foreach (DeviceConfiguration d in devices) Devices.Add(d);

        SelectedXRayDevice = prevXRayId.HasValue
            ? Devices.FirstOrDefault(d => d.DeviceId == prevXRayId.Value) ?? Devices.FirstOrDefault()
            : Devices.FirstOrDefault();
    }

    public void FocusDeviceForXRay(Guid deviceId)
    {
        SelectedXRayDevice = Devices.FirstOrDefault(d => d.DeviceId == deviceId);
        RefreshXRaySnapshot();
    }

    private void PrepareNewProfile()
    {
        _editingProfileId = null;
        SelectedProfile = null;
        ProfileName = string.Empty;
        ParserKey = "ASTM_E1394";
        FramingMode = FramingMode.StxEtx;
        FrameConfigJson = "{\"MaxBufferBytes\":65536}";
        ExtractionRulesJson = "{\"FieldDelimiter\":\"|\",\"ComponentDelimiter\":\"^\",\"PatientIdFieldIndex\":3,\"OrderSampleIdFieldIndex\":2}";
        MinIdLength = 4;
        MaxIdLength = 24;
        AllowedPattern = "^[A-Za-z0-9\\-_\\.]+$";
        IsVerifiedForProduction = false;
        SandboxPassed = false;
        StatusMessage = "Đang tạo Parser Profile mới (chưa kiểm chứng).";
    }

    private void RunSandboxTest()
    {
        var candidateProfile = BuildProfileEntity();
        IProtocolParser parser = _protocolRegistry.Resolve(candidateProfile.ParserKey);

        byte[] rawBytes = Encoding.UTF8.GetBytes(SandboxSampleInput ?? string.Empty);
        var frame = new RawFrame(Guid.Empty, rawBytes, _timeProvider.GetUtcNow(), "SANDBOX");
        ProtocolParseOutcome outcome = parser.Parse(frame, candidateProfile, SandboxTargetType);

        if (outcome.Status != ParseStatus.Success)
        {
            SandboxPassed = false;
            IsVerifiedForProduction = false;
            SandboxResultSummary = $"KHÔNG ĐẠT ({outcome.Status}): {outcome.DiagnosticReason}";
            return;
        }

        ExtractedIdentifierCandidate? target = outcome.Candidates.FirstOrDefault(c => c.IdentifierType == SandboxTargetType);
        if (target is null)
        {
            SandboxPassed = false;
            IsVerifiedForProduction = false;
            SandboxResultSummary = "KHÔNG ĐẠT: Không trích xuất được đúng trường định danh mục tiêu.";
            return;
        }

        AppResult<AnalyzerIdentifier> validation = _validationEngine.Validate(target.RawValue, candidateProfile);
        if (!validation.IsSuccess)
        {
            SandboxPassed = false;
            IsVerifiedForProduction = false;
            SandboxResultSummary = $"KHÔNG ĐẠT KIỂM TRA ID ({validation.ErrorCode}): {validation.ErrorMessage}";
            return;
        }

        SandboxPassed = true;
        string others = string.Join(", ", outcome.Candidates
            .Where(c => c.IdentifierType != SandboxTargetType)
            .Select(c => $"{c.IdentifierType}='{c.RawValue}' (bỏ qua)"));

        SandboxResultSummary =
            $"ĐẠT SANDBOX ✓ | ID trích xuất: \"{validation.Value.Value}\" | Độ dài: {validation.Value.Length} | " +
            $"Giữ số 0 đầu: {(validation.Value.HasLeadingZero ? "CÓ ✓" : "Không có số 0 đầu")} | Đường dẫn: {target.FieldPathDescription}" +
            (string.IsNullOrEmpty(others) ? string.Empty : $" | Trường khác: {others}");
    }

    private async Task SaveProfileAsync()
    {
        if (string.IsNullOrWhiteSpace(ProfileName))
        {
            StatusMessage = "Vui lòng nhập Tên Parser Profile.";
            return;
        }

        if (IsVerifiedForProduction && !SandboxPassed)
        {
            StatusMessage = "KHÓA AN TOÀN: Không được bật Production khi chưa chạy kiểm thử Sandbox ĐẠT.";
            return;
        }

        using IServiceScope scope = _scopeFactory.CreateScope();
        IParserProfileRepository repo = scope.ServiceProvider.GetRequiredService<IParserProfileRepository>();
        IAuditLogRepository auditRepo = scope.ServiceProvider.GetRequiredService<IAuditLogRepository>();
        IUnitOfWork uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        ParserProfile entity = BuildProfileEntity();
        await repo.UpsertAsync(entity, CancellationToken.None);
        await auditRepo.AddAsync(new AuditLogEntry
        {
            ActorName = Environment.UserName,
            ActionType = "PARSER_PROFILE_SAVED",
            TargetEntity = $"ParserProfile:{entity.ProfileName}",
            ChangeSummaryJson = $"{{\"ParserKey\":\"{entity.ParserKey}\",\"Verified\":{entity.IsVerifiedForProduction.ToString().ToLowerInvariant()}}}",
            OccurredAtUtc = _timeProvider.GetUtcNow()
        }, CancellationToken.None);

        await uow.SaveChangesAsync(CancellationToken.None);
        await LoadAsync();
        SelectedProfile = Profiles.FirstOrDefault(p => p.ProfileId == entity.ProfileId);
        StatusMessage = $"Đã lưu Parser Profile '{entity.ProfileName}' (Production: {(entity.IsVerifiedForProduction ? "ĐÃ KÍCH HOẠT" : "Chưa bật")}).";
    }

    private void EnableXRay()
    {
        if (SelectedXRayDevice is null)
        {
            XRayAdvisorText = "Vui lòng chọn một thiết bị trước khi bật soi X-Ray.";
            return;
        }

        _diagnosticTapService.EnableForDevice(SelectedXRayDevice.DeviceId);
        XRayAdvisorText = $"Đã BẬT X-Ray cho {SelectedXRayDevice.DeviceCode} (tối đa 50 gói trong RAM, tự hủy sau 10 phút). Đang chờ dữ liệu...";
        RefreshXRaySnapshot();
    }

    private void DisableXRay()
    {
        if (SelectedXRayDevice is not null)
        {
            _diagnosticTapService.DisableForDevice(SelectedXRayDevice.DeviceId);
        }

        XRayHexText = string.Empty;
        XRayAsciiText = string.Empty;
        XRayAdvisorText = "Đã TẮT X-Ray và xóa sạch bộ đệm gói tin thô khỏi RAM.";
    }

    private void CaptureLatestToSandbox()
    {
        if (SelectedXRayDevice is null) return;
        IReadOnlyList<DiagnosticFrameRecord> frames = _diagnosticTapService.GetRecentFrames(SelectedXRayDevice.DeviceId);
        if (frames.Count == 0)
        {
            StatusMessage = "Chưa có gói tin X-Ray nào để chụp sang Sandbox.";
            return;
        }

        byte[] latest = frames[^1].RawBytes;
        SandboxSampleInput = Encoding.UTF8.GetString(latest).Trim('\x02', '\x03', '\x17');
        StatusMessage = $"Đã chụp gói tin gần nhất ({latest.Length} bytes) sang Bàn kiểm thử Sandbox.";
    }

    private void OnDiagnosticFrameCaptured(DiagnosticFrameCapturedEvent ev)
    {
        if (SelectedXRayDevice is null || SelectedXRayDevice.DeviceId != ev.DeviceId)
        {
            return;
        }

        Application.Current?.Dispatcher.BeginInvoke(new Action(RefreshXRaySnapshot));
    }

    private void RefreshXRaySnapshot()
    {
        if (SelectedXRayDevice is null) return;
        IReadOnlyList<DiagnosticFrameRecord> frames = _diagnosticTapService.GetRecentFrames(SelectedXRayDevice.DeviceId);
        if (frames.Count == 0) return;

        DiagnosticFrameRecord latest = frames[^1];
        FormattedDiagnosticPacket formatted = HexAsciiFormatter.Format(latest.RawBytes);
        FramingRecommendation advice = AutoFramingAdvisor.Analyze(latest.RawBytes);
        TimeSpan? ttl = _diagnosticTapService.GetRemainingTime(SelectedXRayDevice.DeviceId);

        XRayHexText = formatted.HexDump;
        XRayAsciiText = formatted.AnnotatedAscii;
        XRayAdvisorText = $"Gói gần nhất ({formatted.ByteCount} bytes | Còn lại {ttl?.Minutes ?? 0}p{ttl?.Seconds ?? 0:D2}s): " +
                          $"Gợi ý cắt khung = {advice.SuggestedMode} | Parser = {advice.SuggestedParserKey} ({advice.Explanation})";
    }

    private ParserProfile BuildProfileEntity()
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        return new ParserProfile
        {
            ProfileId = _editingProfileId ?? Guid.NewGuid(),
            ProfileName = ProfileName.Trim(),
            ParserKey = ParserKey,
            FramingMode = FramingMode,
            FrameConfigJson = string.IsNullOrWhiteSpace(FrameConfigJson) ? "{}" : FrameConfigJson.Trim(),
            ExtractionRulesJson = string.IsNullOrWhiteSpace(ExtractionRulesJson) ? "{}" : ExtractionRulesJson.Trim(),
            MinIdLength = Math.Clamp(MinIdLength, 1, 64),
            MaxIdLength = Math.Clamp(MaxIdLength, 1, 128),
            AllowedCharactersPattern = string.IsNullOrWhiteSpace(AllowedPattern) ? null : AllowedPattern.Trim(),
            IsVerifiedForProduction = IsVerifiedForProduction && SandboxPassed,
            CreatedAtUtc = SelectedProfile?.CreatedAtUtc ?? now,
            UpdatedAtUtc = now
        };
    }

    public void Dispose() => _tapSub.Dispose();
}
