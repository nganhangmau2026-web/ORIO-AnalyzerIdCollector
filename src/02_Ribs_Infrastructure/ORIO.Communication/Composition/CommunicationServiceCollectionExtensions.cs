using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ORIO.Communication.Discovery;
using ORIO.Communication.Factory;
using ORIO.Communication.Pipeline;
using ORIO.Core.Contracts;

namespace ORIO.Communication.Composition;

public static class CommunicationServiceCollectionExtensions
{
    public static IServiceCollection AddOrioCommunication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<ITransportFactory, TransportFactory>();
        services.TryAddSingleton<IComPortScanner, WindowsComPortScanner>();
        services.TryAddSingleton<IDeviceIngestionOrchestrator, DeviceIngestionOrchestrator>();

        return services;
    }
}
