using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Options;

namespace GetCookies.OrchardCore;

/// <summary>
/// Automatically injects the GetCookies synchronous loader script as the first tag inside &lt;head&gt;.
/// </summary>
public sealed class GetCookiesHeadTagHelperComponent : TagHelperComponent
{
    internal const string HeadRenderedItemKey = "GetCookies.OrchardCore.HeadRendered";

    private readonly IOptions<GetCookiesOrchardOptions> _options;
    private readonly IHttpContextAccessor? _httpContextAccessor;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCookiesHeadTagHelperComponent"/>.
    /// </summary>
    public GetCookiesHeadTagHelperComponent(
        IOptions<GetCookiesOrchardOptions> options,
        IHttpContextAccessor? httpContextAccessor = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _httpContextAccessor = httpContextAccessor;
    }

    /// <inheritdoc />
    public override int Order => int.MinValue;

    /// <inheritdoc />
    public override Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        if (!string.Equals(context.TagName, "head", StringComparison.OrdinalIgnoreCase))
        {
            return Task.CompletedTask;
        }

        var opts = _options.Value;
        if (!opts.AutoInjectHeadScript)
        {
            return Task.CompletedTask;
        }

        var httpContext = _httpContextAccessor?.HttpContext;
        if (OrchardRequestDetector.IsOrchardAdminRequest(httpContext, opts.AdminPathPrefix))
        {
            return Task.CompletedTask;
        }

        if (httpContext is not null && httpContext.Items.ContainsKey(HeadRenderedItemKey))
        {
            return Task.CompletedTask;
        }

        var markup = HeadScriptBuilder.Build(opts, httpContext);
        output.PreContent.AppendHtml(markup + "\n");

        if (httpContext is not null)
        {
            httpContext.Items[HeadRenderedItemKey] = true;
        }

        return Task.CompletedTask;
    }
}
