using System.IO;
using Microsoft.Extensions.DependencyInjection;
using ORIO.Api.Composition;
using ORIO.Communication.Composition;
using ORIO.Core.Composition;
using ORIO.Core.Contracts;
using ORIO.Desktop.Infrastructure;
using ORIO.Desktop.Services;
using ORIO.Desktop.ViewModels;
using ORIO.Persistence.Composition;
using ORIO.Protocols.Composition;

namespace ORIO.Desktop.Composition;

public static class DependencyInjection
{
    public static ServiceProvider BuildServiceProvider()
    {
        string appDataRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ORIO",
            "AnalyzerIdCollector");

        string databasePath = Path.Combine(appDataRoot, "orio_collector.db");

        var services = new ServiceCollection();

        services.AddOrioCore();
        services.AddOrioPersistence(databasePath);
        services.AddOrioProtocols();
        services.AddOrioCommunication();
        services.AddOrioApi();

        services.AddSingleton<IEventBus, InMemoryEventBus>();
        services.AddSingleton<SimulatorPresetSeeder>();

        services.AddSingleton<DashboardViewModel>();
        services.AddSingleton<DeviceMonitorViewModel>();
        services.AddSingleton<IdMonitorViewModel>();
        services.AddSingleton<DeviceConfigurationViewModel>();
        services.AddSingleton<ProtocolConfigViewModel>();
        services.AddSingleton<SystemLogsViewModel>();
        services.AddSingleton<MainWindowViewModel>();
        services.AddSingleton<MainWindow>();

        return services.BuildServiceProvider();
    }
}
