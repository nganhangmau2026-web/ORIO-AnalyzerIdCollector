using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ORIO.Api.Hosting;

namespace ORIO.Api.Composition;

public static class ApiServiceCollectionExtensions
{
    public static IServiceCollection AddOrioApi(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<IEmbeddedApiHost, EmbeddedApiHost>();
        return services;
    }
}
