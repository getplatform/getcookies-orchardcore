using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Options;

namespace GetCookies.OrchardCore;

/// <summary>
/// Renders a live GetCookies Cookie Declaration via server-side HTML or client-side script embed.
/// </summary>
[HtmlTargetElement("getcookies-declaration")]
public sealed class GetCookiesDeclarationTagHelper : TagHelper
{
    internal const string PaidPlanComment =
        "<!-- GetCookies.OrchardCore: Live Cookie Declaration requires a paid GetCookies plan (https://getcookies.co/pricing) -->";

    private readonly IGetCookiesOrchardClient _client;
    private readonly IOptions<GetCookiesOrchardOptions> _options;
    private readonly IHttpContextAccessor? _httpContextAccessor;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCookiesDeclarationTagHelper"/>.
    /// </summary>
    public GetCookiesDeclarationTagHelper(
        IGetCookiesOrchardClient client,
        IOptions<GetCookiesOrchardOptions> options,
        IHttpContextAccessor? httpContextAccessor = null)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _httpContextAccessor = httpContextAccessor;
    }

    /// <summary>
    /// Gets or sets the current <see cref="Microsoft.AspNetCore.Mvc.Rendering.ViewContext"/>.
    /// </summary>
    [ViewContext]
    [HtmlAttributeNotBound]
    public ViewContext? ViewContext { get; set; }

    /// <summary>
    /// Gets or sets the declaration language override (e.g. <c>en</c>, <c>no</c>, <c>de</c>).
    /// </summary>
    [HtmlAttributeName("language")]
    public string? Language { get; set; }

    /// <summary>
    /// Gets or sets the declaration layout (<c>accordion</c>, <c>table</c>, <c>cards</c>, or <c>flat</c>).
    /// </summary>
    [HtmlAttributeName("layout")]
    public string? Layout { get; set; }

    /// <summary>
    /// Gets or sets the comma-separated list of declaration columns.
    /// </summary>
    [HtmlAttributeName("columns")]
    public string? Columns { get; set; }

    /// <summary>
    /// Gets or sets the rendering mode (<c>server</c> or <c>embed</c>).
    /// </summary>
    [HtmlAttributeName("mode")]
    public string? Mode { get; set; }

    /// <summary>
    /// Gets or sets whether default styles should be included in server mode.
    /// </summary>
    [HtmlAttributeName("include-styles")]
    public bool? IncludeStyles { get; set; }

    /// <inheritdoc />
    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        output.TagName = null;

        var opts = _options.Value;
        if (string.IsNullOrWhiteSpace(opts.DomainId))
        {
            output.Content.SetHtmlContent("<!-- GetCookies.OrchardCore: DomainId is not configured -->");
            return;
        }

        var httpContext = ViewContext?.HttpContext ?? _httpContextAccessor?.HttpContext;
        var effectiveMode = string.IsNullOrWhiteSpace(Mode) ? opts.DeclarationMode : Mode.Trim();
        var effectiveLanguage = OrchardRequestDetector.ResolveLanguage(Language, opts);
        var effectiveLayout = string.IsNullOrWhiteSpace(Layout) ? opts.DeclarationLayout : Layout.Trim().ToLowerInvariant();
        var effectiveColumns = string.IsNullOrWhiteSpace(Columns) ? opts.DeclarationColumns : Columns.Trim();
        var effectiveIncludeStyles = IncludeStyles ?? opts.DeclarationIncludeStyles;

        if (string.Equals(effectiveMode, "embed", StringComparison.OrdinalIgnoreCase))
        {
            var scriptUrl = string.IsNullOrWhiteSpace(opts.DeclarationScriptUrl)
                ? "https://api.getcookies.co/api/v1/widget/cookie-declaration.js"
                : opts.DeclarationScriptUrl.Trim();

            var domainId = opts.DomainId.Trim();
            var nonce = OrchardRequestDetector.ResolveCspNonce(httpContext, opts.CspNonceHttpContextItemKey);
            var nonceAttr = string.IsNullOrWhiteSpace(nonce)
                ? string.Empty
                : $" nonce=\"{WebUtility.HtmlEncode(nonce)}\"";

            var embedMarkup =
                $"<div id=\"getcookies-declaration\" data-getcookies-declaration=\"true\" data-domain-id=\"{WebUtility.HtmlEncode(domainId)}\" data-language=\"{WebUtility.HtmlEncode(effectiveLanguage)}\" data-layout=\"{WebUtility.HtmlEncode(effectiveLayout)}\" data-columns=\"{WebUtility.HtmlEncode(effectiveColumns)}\" data-include-styles=\"{(effectiveIncludeStyles ? "true" : "false")}\"></div>" +
                $"<script src=\"{WebUtility.HtmlEncode(scriptUrl)}?id={Uri.EscapeDataString(domainId)}\" data-platform=\"orchardcore\" data-cfasync=\"false\" data-language=\"{WebUtility.HtmlEncode(effectiveLanguage)}\" data-layout=\"{WebUtility.HtmlEncode(effectiveLayout)}\" data-columns=\"{WebUtility.HtmlEncode(effectiveColumns)}\" data-include-styles=\"{(effectiveIncludeStyles ? "true" : "false")}\"{nonceAttr} async></script>";

            output.Content.SetHtmlContent(embedMarkup);
            return;
        }

        var cancellationToken = httpContext?.RequestAborted ?? CancellationToken.None;
        var html = await _client.GetDeclarationHtmlAsync(
            effectiveLanguage,
            effectiveLayout,
            effectiveColumns,
            effectiveIncludeStyles,
            cancellationToken).ConfigureAwait(false);

        output.Content.SetHtmlContent(html ?? PaidPlanComment);
    }
}
