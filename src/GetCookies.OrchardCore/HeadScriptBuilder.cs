using System.Net;
using Microsoft.AspNetCore.Http;

namespace GetCookies.OrchardCore;

/// <summary>
/// Builds the synchronous GetCookies widget loader &lt;script&gt; tag for Orchard Core pages.
/// </summary>
public static class HeadScriptBuilder
{
    /// <summary>
    /// Builds the GetCookies head script markup or a diagnostic HTML comment when suppressed or unconfigured.
    /// </summary>
    /// <param name="options">The configured <see cref="GetCookiesOrchardOptions"/>.</param>
    /// <param name="httpContext">Optional current <see cref="HttpContext"/> for admin detection and CSP nonce lookup.</param>
    /// <param name="previewOverride">Optional override to force preview mode on or off.</param>
    /// <returns>The HTML markup string for the head script or diagnostic comment.</returns>
    public static string Build(
        GetCookiesOrchardOptions options,
        HttpContext? httpContext = null,
        bool? previewOverride = null)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (OrchardRequestDetector.IsOrchardAdminRequest(httpContext, options.AdminPathPrefix))
        {
            return "<!-- GetCookies.OrchardCore: Suppressed on Orchard Core Admin route -->";
        }

        if (string.IsNullOrWhiteSpace(options.DomainId))
        {
            return "<!-- GetCookies.OrchardCore: DomainId is not configured -->";
        }

        var loaderUrl = string.IsNullOrWhiteSpace(options.LoaderUrl)
            ? "https://api.getcookies.co/api/v1/widget/loader.js"
            : options.LoaderUrl.Trim();

        var domainId = options.DomainId.Trim();
        var encodedLoaderUrl = WebUtility.HtmlEncode(loaderUrl);
        var escapedDomainId = Uri.EscapeDataString(domainId);

        var blocking = options.EnableAutoBlocking
            ? string.Empty
            : " data-blocking=\"false\"";

        var uet = options.EnableUetConsentMode
            ? " data-uet=\"true\""
            : " data-uet=\"false\"";

        var isPreview = previewOverride ?? options.EnablePreviewMode;
        var preview = isPreview
            ? " data-preview=\"true\""
            : string.Empty;

        var nonce = OrchardRequestDetector.ResolveCspNonce(httpContext, options.CspNonceHttpContextItemKey);
        var nonceAttr = string.IsNullOrWhiteSpace(nonce)
            ? string.Empty
            : $" nonce=\"{WebUtility.HtmlEncode(nonce)}\"";

        return $"<script src=\"{encodedLoaderUrl}?id={escapedDomainId}\" data-platform=\"orchardcore\" data-cfasync=\"false\" data-no-optimize=\"1\" data-no-defer=\"1\"{blocking}{uet}{preview}{nonceAttr}></script>";
    }
}
