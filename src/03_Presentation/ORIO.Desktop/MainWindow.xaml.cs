using System.ComponentModel;
using System.Windows;
using ORIO.Communication.Pipeline;
using ORIO.Desktop.ViewModels;

namespace ORIO.Desktop;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private readonly IDeviceIngestionOrchestrator _orchestrator;

    public MainWindow(MainWindowViewModel viewModel, IDeviceIngestionOrchestrator orchestrator)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _orchestrator = orchestrator ?? throw new ArgumentNullException(nameof(orchestrator));
        DataContext = _viewModel;
        Loaded += OnWindowLoaded;
        Closing += OnWindowClosing;
    }

    private async void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnWindowLoaded;
        await _viewModel.InitializeAsync();
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (!_orchestrator.HasActiveWorkers)
        {
            return;
        }

        MessageBoxResult answer = MessageBox.Show(
            "Hiện đang có thiết bị xét nghiệm đang thu thập ID.\nBạn có chắc chắn muốn dừng an toàn toàn bộ luồng kết nối và thoát ORIO?",
            "Xác nhận thoát an toàn (Graceful Shutdown)",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (answer != MessageBoxResult.Yes)
        {
            e.Cancel = true;
        }
    }
}
