using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using ORIO.Api.Hosting;
using ORIO.Communication.Pipeline;
using ORIO.Desktop.Composition;
using ORIO.Persistence.Maintenance;

namespace ORIO.Desktop;

public partial class App : Application
{
    private ServiceProvider? _serviceProvider;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            _serviceProvider = DependencyInjection.BuildServiceProvider();

            using (IServiceScope scope = _serviceProvider.CreateScope())
            {
                IDatabaseInitializer initializer = scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>();
                await initializer.InitializeAsync(CancellationToken.None);
            }

            MainWindow mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
            MainWindow = mainWindow;
            mainWindow.Show();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Không thể khởi động ORIO – ANALYZER ID COLLECTOR:\n{ex.Message}",
                "Lỗi khởi động hệ thống",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_serviceProvider is not null)
        {
            try
            {
                IDeviceIngestionOrchestrator orchestrator = _serviceProvider.GetRequiredService<IDeviceIngestionOrchestrator>();
                await orchestrator.StopAllAsync();

                IEmbeddedApiHost apiHost = _serviceProvider.GetRequiredService<IEmbeddedApiHost>();
                await apiHost.StopAsync(CancellationToken.None);
            }
            finally
            {
                await _serviceProvider.DisposeAsync();
            }
        }

        base.OnExit(e);
    }
}
