using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DotnetApiDiff;

/// <summary>Registers the API diff pipeline in a <see cref="IServiceCollection"/>.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds the default API diff components. Every registration uses "try add" semantics, so a service
    /// registered before this call (for example a custom <see cref="IApiComparer"/>) is kept and not duplicated.
    /// </summary>
    /// <param name="services">The service collection to add to.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddApiDiff(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<IApiSurfaceExtractor, MetadataApiSurfaceExtractor>();
        services.TryAddSingleton<IApiComparer, ApiComparer>();
        services.TryAddSingleton<IBreakingChangeClassifier, SemVerBreakingChangeClassifier>();
        services.TryAddTransient<IApiDiffEngine>(serviceProvider => new ApiDiffEngine(
            serviceProvider.GetRequiredService<IApiSurfaceExtractor>(),
            serviceProvider.GetRequiredService<IApiComparer>(),
            serviceProvider.GetRequiredService<IBreakingChangeClassifier>()));

        return services;
    }
}
