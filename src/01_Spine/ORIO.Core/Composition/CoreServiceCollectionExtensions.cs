using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ORIO.Core.Services;

namespace ORIO.Core.Composition;

public static class CoreServiceCollectionExtensions
{
    public static IServiceCollection AddOrioCore(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IIdValidationEngine, IdValidationEngine>();
        services.TryAddSingleton<IDiagnosticTapService, DiagnosticTapService>();
        services.TryAddSingleton<IReconciliationService, ReconciliationService>();
        services.TryAddScoped<IDuplicateDetector, DuplicateDetector>();

        return services;
    }
}
