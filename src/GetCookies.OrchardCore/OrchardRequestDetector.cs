using System.Globalization;
using Microsoft.AspNetCore.Http;

namespace GetCookies.OrchardCore;

/// <summary>
/// Helpers for detecting Orchard Core admin routes, resolving declaration languages,
/// and reading Content Security Policy (CSP) nonces from the current request.
/// </summary>
public static class OrchardRequestDetector
{
    /// <summary>
    /// Determines whether the current HTTP request targets the Orchard Core admin dashboard.
    /// </summary>
    /// <param name="context">The current <see cref="HttpContext"/>.</param>
    /// <param name="adminPrefix">The configured admin path prefix (e.g. <c>/Admin</c>).</param>
    /// <returns><c>true</c> if the request should be treated as an Orchard Core admin request; otherwise <c>false</c>.</returns>
    public static bool IsOrchardAdminRequest(HttpContext? context, string? adminPrefix)
    {
        if (context is null)
        {
            return false;
        }

        if (context.Items.TryGetValue("IsAdmin", out var isAdminObj) && isAdminObj is true)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(adminPrefix))
        {
            return false;
        }

        var normalizedPrefix = adminPrefix.Trim();
        if (!normalizedPrefix.StartsWith('/'))
        {
            normalizedPrefix = "/" + normalizedPrefix;
        }

        if (normalizedPrefix.Length > 1)
        {
            normalizedPrefix = normalizedPrefix.TrimEnd('/');
        }

        var requestPath = context.Request.Path.Value;
        if (string.IsNullOrEmpty(requestPath))
        {
            return false;
        }

        if (normalizedPrefix == "/")
        {
            return true;
        }

        return requestPath.Equals(normalizedPrefix, StringComparison.OrdinalIgnoreCase)
            || requestPath.StartsWith(normalizedPrefix + "/", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Resolves the language code to use for cookie declaration requests.
    /// </summary>
    /// <param name="explicitLanguage">An explicitly requested language code, if any.</param>
    /// <param name="options">The GetCookies Orchard Core options.</param>
    /// <returns>A normalized two-letter language code.</returns>
    public static string ResolveLanguage(string? explicitLanguage, GetCookiesOrchardOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!string.IsNullOrWhiteSpace(explicitLanguage))
        {
            return NormalizeLanguageCode(explicitLanguage);
        }

        if (options.UseRequestCultureForDeclaration)
        {
            var iso = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            if (!string.IsNullOrWhiteSpace(iso) && !iso.Equals("iv", StringComparison.OrdinalIgnoreCase))
            {
                return NormalizeLanguageCode(iso);
            }
        }

        return string.IsNullOrWhiteSpace(options.DefaultLanguage)
            ? "en"
            : NormalizeLanguageCode(options.DefaultLanguage);
    }

    /// <summary>
    /// Resolves a CSP nonce value from <see cref="HttpContext.Items"/>.
    /// </summary>
    /// <param name="context">The current <see cref="HttpContext"/>.</param>
    /// <param name="itemKey">The key in <see cref="HttpContext.Items"/> holding the nonce.</param>
    /// <returns>The nonce string, or <c>null</c> if unavailable.</returns>
    public static string? ResolveCspNonce(HttpContext? context, string? itemKey)
    {
        if (context is null || string.IsNullOrWhiteSpace(itemKey))
        {
            return null;
        }

        if (context.Items.TryGetValue(itemKey, out var value)
            && value is string nonce
            && !string.IsNullOrWhiteSpace(nonce))
        {
            return nonce.Trim();
        }

        return null;
    }

    private static string NormalizeLanguageCode(string language)
    {
        var trimmed = language.Trim().ToLowerInvariant();
        var separatorIndex = trimmed.IndexOfAny(['-', '_']);
        var code = separatorIndex > 0 ? trimmed[..separatorIndex] : trimmed;

        return code switch
        {
            "nb" or "nn" => "no",
            _ => code
        };
    }
}
