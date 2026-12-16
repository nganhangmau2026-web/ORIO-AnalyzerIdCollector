using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ORIO.Desktop.ViewModels;

public sealed class MainWindowViewModel : ObservableObject
{
    private readonly DashboardViewModel _dashboardVm;
    private readonly DeviceMonitorViewModel _deviceMonitorVm;
    private readonly IdMonitorViewModel _idMonitorVm;
    private readonly DeviceConfigurationViewModel _deviceConfigVm;
    private readonly ProtocolConfigViewModel _protocolConfigVm;
    private readonly SystemLogsViewModel _systemLogsVm;

    private ObservableObject _currentViewModel;

    public MainWindowViewModel(
        DashboardViewModel dashboardVm,
        DeviceMonitorViewModel deviceMonitorVm,
        IdMonitorViewModel idMonitorVm,
        DeviceConfigurationViewModel deviceConfigVm,
        ProtocolConfigViewModel protocolConfigVm,
        SystemLogsViewModel systemLogsVm)
    {
        _dashboardVm = dashboardVm ?? throw new ArgumentNullException(nameof(dashboardVm));
        _deviceMonitorVm = deviceMonitorVm ?? throw new ArgumentNullException(nameof(deviceMonitorVm));
        _idMonitorVm = idMonitorVm ?? throw new ArgumentNullException(nameof(idMonitorVm));
        _deviceConfigVm = deviceConfigVm ?? throw new ArgumentNullException(nameof(deviceConfigVm));
        _protocolConfigVm = protocolConfigVm ?? throw new ArgumentNullException(nameof(protocolConfigVm));
        _systemLogsVm = systemLogsVm ?? throw new ArgumentNullException(nameof(systemLogsVm));

        _currentViewModel = _dashboardVm;
        NavigateCommand = new AsyncRelayCommand<string>(NavigateToAsync);

        _deviceMonitorVm.RegisterXRayNavigator(deviceId =>
        {
            _ = OpenXRayAsync(deviceId);
        });
    }

    public string VersionTag => "v1.0.0-LTS | Spine & Ribs";

    public ObservableObject CurrentViewModel
    {
        get => _currentViewModel;
        private set => SetProperty(ref _currentViewModel, value);
    }

    public IAsyncRelayCommand<string> NavigateCommand { get; }

    public async Task InitializeAsync()
    {
        await _deviceConfigVm.LoadDevicesAsync();
        await _dashboardVm.RefreshAsync();
    }

    private async Task OpenXRayAsync(Guid deviceId)
    {
        CurrentViewModel = _protocolConfigVm;
        await _protocolConfigVm.LoadAsync();
        _protocolConfigVm.FocusDeviceForXRay(deviceId);
    }

    private async Task NavigateToAsync(string? sectionKey)
    {
        switch (sectionKey)
        {
            case "Dashboard":
                CurrentViewModel = _dashboardVm;
                await _dashboardVm.RefreshAsync();
                break;
            case "DeviceMonitor":
                CurrentViewModel = _deviceMonitorVm;
                await _deviceMonitorVm.RefreshAsync();
                break;
            case "IdMonitor":
                CurrentViewModel = _idMonitorVm;
                await _idMonitorVm.LoadAsync();
                break;
            case "DevicesConfig":
                CurrentViewModel = _deviceConfigVm;
                await _deviceConfigVm.LoadDevicesAsync();
                break;
            case "ProtocolConfig":
                CurrentViewModel = _protocolConfigVm;
                await _protocolConfigVm.LoadAsync();
                break;
            case "SystemLogs":
                CurrentViewModel = _systemLogsVm;
                await _systemLogsVm.LoadAsync();
                break;
        }
    }
}
