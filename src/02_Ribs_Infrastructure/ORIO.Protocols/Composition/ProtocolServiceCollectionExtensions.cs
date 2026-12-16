using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ORIO.Core.Contracts;
using ORIO.Protocols.Framing;
using ORIO.Protocols.Parsers;
using ORIO.Protocols.Registry;

namespace ORIO.Protocols.Composition;

public static class ProtocolServiceCollectionExtensions
{
    public static IServiceCollection AddOrioProtocols(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<IFrameExtractorFactory, FrameExtractorFactory>();

        services.AddSingleton<IProtocolParser, AstmE1394Parser>();
        services.AddSingleton<IProtocolParser, Hl7V2Parser>();
        services.AddSingleton<IProtocolParser, RegexTextParser>();
        services.AddSingleton<IProtocolParser, BinaryOffsetParser>();
        services.AddSingleton<IProtocolParser, UnconfiguredParser>();

        services.TryAddSingleton<IProtocolRegistry, ProtocolRegistry>();

        return services;
    }
}
