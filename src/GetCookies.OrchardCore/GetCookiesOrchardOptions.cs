namespace GetCookies.OrchardCore;

/// <summary>
/// Configuration options for GetCookies integration in Orchard Core CMS.
/// </summary>
public sealed class GetCookiesOrchardOptions
{
    /// <summary>
    /// Gets or sets the GetCookies Domain ID for this Orchard Core site or tenant.
    /// </summary>
    public string DomainId { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the optional GetCookies API key.
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the GetCookies Plugin API token (<c>gcpat_...</c> or <c>olc_...</c>).
    /// When set, takes precedence over <see cref="ApiKey"/> on plugin management calls.
    /// </summary>
    public string PluginToken { get; set; } = string.Empty;

    internal string ResolveApiToken()
        => !string.IsNullOrWhiteSpace(PluginToken) ? PluginToken.Trim() : ApiKey.Trim();

    /// <summary>
    /// Gets or sets the GetCookies API base URL.
    /// </summary>
    public string ApiUrl { get; set; } = "https://api.getcookies.co";

    /// <summary>
    /// Gets or sets the URL of the synchronous GetCookies widget loader script.
    /// </summary>
    public string LoaderUrl { get; set; } = "https://api.getcookies.co/api/v1/widget/loader.js";

    /// <summary>
    /// Gets or sets the URL of the client-side cookie declaration embed script.
    /// </summary>
    public string DeclarationScriptUrl { get; set; } = "https://api.getcookies.co/api/v1/widget/cookie-declaration.js";

    /// <summary>
    /// Gets or sets whether GetCookies automatic script and cookie blocking is enabled.
    /// </summary>
    public bool EnableAutoBlocking { get; set; } = true;

    /// <summary>
    /// Gets or sets whether Microsoft UET Consent Mode integration is enabled.
    /// </summary>
    public bool EnableUetConsentMode { get; set; } = true;

    /// <summary>
    /// Gets or sets whether preview mode is enabled on the loader script tag.
    /// </summary>
    public bool EnablePreviewMode { get; set; }

    /// <summary>
    /// Gets or sets whether the GetCookies loader script is automatically injected as the first tag in &lt;head&gt;.
    /// </summary>
    public bool AutoInjectHeadScript { get; set; } = true;

    /// <summary>
    /// Gets or sets the Orchard Core admin route prefix where banner injection is suppressed.
    /// </summary>
    public string AdminPathPrefix { get; set; } = "/Admin";

    /// <summary>
    /// Gets or sets whether <see cref="System.Globalization.CultureInfo.CurrentUICulture"/> is used
    /// to resolve the cookie declaration language when no explicit language is specified.
    /// </summary>
    public bool UseRequestCultureForDeclaration { get; set; } = true;

    /// <summary>
    /// Gets or sets the fallback ISO 639-1 language code for the cookie declaration.
    /// </summary>
    public string DefaultLanguage { get; set; } = "en";

    /// <summary>
    /// Gets or sets the cookie declaration layout (<c>accordion</c>, <c>table</c>, <c>cards</c>, or <c>flat</c>).
    /// </summary>
    public string DeclarationLayout { get; set; } = "accordion";

    /// <summary>
    /// Gets or sets the comma-separated columns to display in the cookie declaration.
    /// </summary>
    public string DeclarationColumns { get; set; } = "name,provider,duration,description";

    /// <summary>
    /// Gets or sets the cookie declaration rendering mode (<c>server</c> or <c>embed</c>).
    /// </summary>
    public string DeclarationMode { get; set; } = "server";

    /// <summary>
    /// Gets or sets whether default styles are included in the server-rendered cookie declaration.
    /// </summary>
    public bool DeclarationIncludeStyles { get; set; } = true;

    /// <summary>
    /// Gets or sets the cache duration in minutes for cookie declaration API responses.
    /// </summary>
    public int DeclarationCacheMinutes { get; set; } = 30;

    /// <summary>
    /// Gets or sets the <see cref="Microsoft.AspNetCore.Http.HttpContext.Items"/> key used to read a CSP nonce.
    /// </summary>
    public string CspNonceHttpContextItemKey { get; set; } = "CspNonce";
}
