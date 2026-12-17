using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GetCookies.OrchardCore;

/// <summary>
/// Dependency injection registration extensions for GetCookies in Orchard Core CMS.
/// </summary>
public static class GetCookiesOrchardExtensions
{
    internal const string DefaultSectionName = "GetCookies";
    internal const string OrchardTenantSectionName = "OrchardCore_GetCookies";

    /// <summary>
    /// Registers GetCookies services, head script auto-injection, and cookie declaration client
    /// using configuration from <paramref name="sectionName"/> (falling back to <c>OrchardCore_GetCookies</c>
    /// when <paramref name="sectionName"/> is <c>GetCookies</c> and not present).
    /// </summary>
    public static IServiceCollection AddGetCookiesOrchardCore(
        this IServiceCollection services,
        IConfiguration configuration,
        string sectionName = DefaultSectionName)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var section = configuration.GetSection(sectionName);
        if (!section.Exists() && string.Equals(sectionName, DefaultSectionName, StringComparison.Ordinal))
        {
            var orchardSection = configuration.GetSection(OrchardTenantSectionName);
            if (orchardSection.Exists())
            {
                section = orchardSection;
            }
        }

        services.Configure<GetCookiesOrchardOptions>(section);
        return AddGetCookiesOrchardCoreServices(services);
    }

    /// <summary>
    /// Registers GetCookies services, head script auto-injection, and cookie declaration client
    /// using an explicit options configuration delegate.
    /// </summary>
    public static IServiceCollection AddGetCookiesOrchardCore(
        this IServiceCollection services,
        Action<GetCookiesOrchardOptions> configureOptions)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configureOptions);

        services.Configure(configureOptions);
        return AddGetCookiesOrchardCoreServices(services);
    }

    private static IServiceCollection AddGetCookiesOrchardCoreServices(IServiceCollection services)
    {
        services.AddOptions<GetCookiesOrchardOptions>();
        services.AddHttpContextAccessor();
        services.AddMemoryCache();
        services.TryAddSingleton<IGetCookiesOrchardClient, GetCookiesOrchardClient>();
        services.TryAddEnumerable(
            ServiceDescriptor.Transient<ITagHelperComponent, GetCookiesHeadTagHelperComponent>());

        return services;
    }
}
