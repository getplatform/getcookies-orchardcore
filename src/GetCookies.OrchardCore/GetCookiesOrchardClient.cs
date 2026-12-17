using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace GetCookies.OrchardCore;

/// <summary>
/// Client for retrieving live cookie declarations from the GetCookies public API.
/// </summary>
public interface IGetCookiesOrchardClient
{
    /// <summary>
    /// Fetches the server-rendered HTML cookie declaration for the configured domain.
    /// Returns <c>null</c> when the domain is unconfigured, on a Free plan (HTTP 403), or unavailable.
    /// </summary>
    Task<string?> GetDeclarationHtmlAsync(
        string? language = null,
        string? layout = null,
        string? columns = null,
        bool? includeStyles = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Fetches the typed JSON cookie declaration for the configured domain.
    /// Returns <c>null</c> when the domain is unconfigured, on a Free plan (HTTP 403), or unavailable.
    /// </summary>
    Task<CookieDeclaration?> GetDeclarationAsync(
        string? language = null,
        CancellationToken cancellationToken = default);

    Task<GetCookiesPluginStatus?> GetPluginStatusAsync(
        string? language = null,
        CancellationToken cancellationToken = default);

    Task<GetCookiesMatchStyleResult> MatchSiteStyleAsync(
        string? siteUrl = null,
        bool apply = true,
        string paletteSource = "page",
        CancellationToken cancellationToken = default);

    Task<GetCookiesAppearanceUpdateResult> UpdateAppearanceAsync(
        GetCookiesAppearanceUpdate request,
        CancellationToken cancellationToken = default);

    Task<GetCookiesDeclarationSettingsResult> UpdateDeclarationSettingsAsync(
        GetCookiesDeclarationSettingsUpdate request,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Default implementation of <see cref="IGetCookiesOrchardClient"/> backed by <see cref="IMemoryCache"/>.
/// </summary>
public sealed class GetCookiesOrchardClient : IGetCookiesOrchardClient
{
    private static readonly HttpClient SharedHttpClient = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    })
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient _httpClient;
    private readonly IMemoryCache _cache;
    private readonly IOptions<GetCookiesOrchardOptions> _options;
    private readonly ILogger<GetCookiesOrchardClient> _logger;
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _cacheTokens = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Initializes a new instance of <see cref="GetCookiesOrchardClient"/> for dependency injection.
    /// </summary>
    [ActivatorUtilitiesConstructor]
    public GetCookiesOrchardClient(
        IOptions<GetCookiesOrchardOptions> options,
        IMemoryCache cache,
        ILogger<GetCookiesOrchardClient>? logger = null)
        : this(SharedHttpClient, options, cache, logger)
    {
    }

    internal GetCookiesOrchardClient(
        HttpClient httpClient,
        IOptions<GetCookiesOrchardOptions> options,
        IMemoryCache cache,
        ILogger<GetCookiesOrchardClient>? logger = null)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _logger = logger ?? NullLogger<GetCookiesOrchardClient>.Instance;
    }

    /// <inheritdoc />
    public async Task<string?> GetDeclarationHtmlAsync(
        string? language = null,
        string? layout = null,
        string? columns = null,
        bool? includeStyles = null,
        CancellationToken cancellationToken = default)
    {
        var opts = _options.Value;
        if (string.IsNullOrWhiteSpace(opts.DomainId))
        {
            return null;
        }

        var domainId = opts.DomainId.Trim();
        var effectiveLanguage = OrchardRequestDetector.ResolveLanguage(language, opts);
        var effectiveLayout = string.IsNullOrWhiteSpace(layout)
            ? opts.DeclarationLayout
            : layout.Trim().ToLowerInvariant();
        var effectiveColumns = string.IsNullOrWhiteSpace(columns)
            ? opts.DeclarationColumns
            : columns.Trim();
        var effectiveIncludeStyles = includeStyles ?? opts.DeclarationIncludeStyles;

        var cacheKey = $"GetCookies:OrchardCore:DeclHtml:{domainId}:{effectiveLanguage}:{effectiveLayout}:{effectiveColumns}:{effectiveIncludeStyles}";
        if (opts.DeclarationCacheMinutes > 0
            && _cache.TryGetValue<CacheEntry<string>>(cacheKey, out var cached)
            && cached is not null)
        {
            return cached.Value;
        }

        var relativePath =
            $"api/v1/public/cookie-declaration/domains/{Uri.EscapeDataString(domainId)}" +
            $"?format=html" +
            $"&language={Uri.EscapeDataString(effectiveLanguage)}" +
            $"&layout={Uri.EscapeDataString(effectiveLayout)}" +
            $"&columns={Uri.EscapeDataString(effectiveColumns)}" +
            $"&include_styles={(effectiveIncludeStyles ? "true" : "false")}";

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, BuildRequestUri(relativePath, opts.ApiUrl));
            request.Headers.Accept.ParseAdd("text/html");

            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                _logger.LogInformation(
                    "GetCookies live cookie declaration for domain {DomainId} returned HTTP 403 (requires paid plan).",
                    domainId);
                CacheIfEnabled(cacheKey, new CacheEntry<string>(null), opts.DeclarationCacheMinutes, domainId);
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "GetCookies cookie declaration HTML request failed with status {StatusCode} for domain {DomainId}.",
                    (int)response.StatusCode,
                    domainId);
                return null;
            }

            var html = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            CacheIfEnabled(cacheKey, new CacheEntry<string>(html), opts.DeclarationCacheMinutes, domainId);
            return html;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error fetching GetCookies cookie declaration HTML for domain {DomainId}.", domainId);
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<CookieDeclaration?> GetDeclarationAsync(
        string? language = null,
        CancellationToken cancellationToken = default)
    {
        var opts = _options.Value;
        if (string.IsNullOrWhiteSpace(opts.DomainId))
        {
            return null;
        }

        var domainId = opts.DomainId.Trim();
        var effectiveLanguage = OrchardRequestDetector.ResolveLanguage(language, opts);

        var cacheKey = $"GetCookies:OrchardCore:DeclJson:{domainId}:{effectiveLanguage}";
        if (opts.DeclarationCacheMinutes > 0
            && _cache.TryGetValue<CacheEntry<CookieDeclaration>>(cacheKey, out var cached)
            && cached is not null)
        {
            return cached.Value;
        }

        var relativePath =
            $"api/v1/public/cookie-declaration/domains/{Uri.EscapeDataString(domainId)}" +
            $"?language={Uri.EscapeDataString(effectiveLanguage)}";

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, BuildRequestUri(relativePath, opts.ApiUrl));
            request.Headers.Accept.ParseAdd("application/json");

            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                _logger.LogInformation(
                    "GetCookies live cookie declaration for domain {DomainId} returned HTTP 403 (requires paid plan).",
                    domainId);
                CacheIfEnabled(cacheKey, new CacheEntry<CookieDeclaration>(null), opts.DeclarationCacheMinutes, domainId);
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "GetCookies cookie declaration JSON request failed with status {StatusCode} for domain {DomainId}.",
                    (int)response.StatusCode,
                    domainId);
                return null;
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var declaration = JsonSerializer.Deserialize<CookieDeclaration>(json, JsonOptions);
            CacheIfEnabled(cacheKey, new CacheEntry<CookieDeclaration>(declaration), opts.DeclarationCacheMinutes, domainId);
            return declaration;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error fetching GetCookies cookie declaration JSON for domain {DomainId}.", domainId);
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<GetCookiesPluginStatus?> GetPluginStatusAsync(
        string? language = null,
        CancellationToken cancellationToken = default)
    {
        var opts = _options.Value;
        if (string.IsNullOrWhiteSpace(opts.DomainId))
        {
            return null;
        }

        var domainId = opts.DomainId.Trim();
        var lang = OrchardRequestDetector.ResolveLanguage(language, opts);
        var relativePath = $"api/v1/plugin/domains/{Uri.EscapeDataString(domainId)}/status?language={Uri.EscapeDataString(lang)}";

        try
        {
            using var request = CreatePluginRequest(HttpMethod.Get, relativePath, opts);
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("GetCookies plugin status request failed with status {StatusCode}.", (int)response.StatusCode);
                return null;
            }

            return await response.Content.ReadFromJsonAsync<GetCookiesPluginStatus>(JsonOptions, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error fetching GetCookies plugin status for domain {DomainId}.", domainId);
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<GetCookiesMatchStyleResult> MatchSiteStyleAsync(
        string? siteUrl = null,
        bool apply = true,
        string paletteSource = "page",
        CancellationToken cancellationToken = default)
    {
        var opts = _options.Value;
        if (string.IsNullOrWhiteSpace(opts.DomainId))
        {
            return new GetCookiesMatchStyleResult { Success = false, StatusCode = 400, Error = "DomainId is not configured." };
        }

        var domainId = opts.DomainId.Trim();
        var relativePath = $"api/v1/plugin/domains/{Uri.EscapeDataString(domainId)}/match-style";
        var payload = new
        {
            url = string.IsNullOrWhiteSpace(siteUrl) ? null : siteUrl.Trim(),
            palette_source = string.Equals(paletteSource, "logo", StringComparison.OrdinalIgnoreCase) ? "logo" : "page",
            apply
        };

        try
        {
            using var request = CreatePluginRequest(HttpMethod.Post, relativePath, opts, payload);
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return new GetCookiesMatchStyleResult
                {
                    Success = false,
                    StatusCode = (int)response.StatusCode,
                    Error = await ReadErrorDetailAsync(response, cancellationToken).ConfigureAwait(false)
                };
            }

            var parsed = await response.Content.ReadFromJsonAsync<GetCookiesMatchStyleResult>(JsonOptions, cancellationToken).ConfigureAwait(false);
            return (parsed ?? new GetCookiesMatchStyleResult()) with { Success = true, StatusCode = (int)response.StatusCode };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error matching site style for domain {DomainId}.", domainId);
            return new GetCookiesMatchStyleResult { Success = false, StatusCode = 502, Error = ex.Message };
        }
    }

    /// <inheritdoc />
    public async Task<GetCookiesAppearanceUpdateResult> UpdateAppearanceAsync(
        GetCookiesAppearanceUpdate requestBody,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(requestBody);

        var opts = _options.Value;
        if (string.IsNullOrWhiteSpace(opts.DomainId))
        {
            return new GetCookiesAppearanceUpdateResult { Success = false, StatusCode = 400, Error = "DomainId is not configured." };
        }

        var domainId = opts.DomainId.Trim();
        var relativePath = $"api/v1/plugin/domains/{Uri.EscapeDataString(domainId)}/appearance";

        try
        {
            using var request = CreatePluginRequest(HttpMethod.Patch, relativePath, opts, requestBody);
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return new GetCookiesAppearanceUpdateResult
                {
                    Success = false,
                    StatusCode = (int)response.StatusCode,
                    Error = await ReadErrorDetailAsync(response, cancellationToken).ConfigureAwait(false)
                };
            }

            var parsed = await response.Content.ReadFromJsonAsync<GetCookiesAppearanceUpdateResult>(JsonOptions, cancellationToken).ConfigureAwait(false);
            return (parsed ?? new GetCookiesAppearanceUpdateResult()) with { Success = true, StatusCode = (int)response.StatusCode };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error updating banner appearance for domain {DomainId}.", domainId);
            return new GetCookiesAppearanceUpdateResult { Success = false, StatusCode = 502, Error = ex.Message };
        }
    }

    /// <inheritdoc />
    public async Task<GetCookiesDeclarationSettingsResult> UpdateDeclarationSettingsAsync(
        GetCookiesDeclarationSettingsUpdate requestBody,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(requestBody);

        var opts = _options.Value;
        if (string.IsNullOrWhiteSpace(opts.DomainId))
        {
            return new GetCookiesDeclarationSettingsResult { Success = false, StatusCode = 400, Error = "DomainId is not configured." };
        }

        var domainId = opts.DomainId.Trim();
        var relativePath = $"api/v1/plugin/domains/{Uri.EscapeDataString(domainId)}/declaration";

        try
        {
            using var request = CreatePluginRequest(HttpMethod.Put, relativePath, opts, requestBody);
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return new GetCookiesDeclarationSettingsResult
                {
                    Success = false,
                    StatusCode = (int)response.StatusCode,
                    Error = await ReadErrorDetailAsync(response, cancellationToken).ConfigureAwait(false)
                };
            }

            var parsed = await response.Content.ReadFromJsonAsync<GetCookiesDeclarationSettingsResult>(JsonOptions, cancellationToken).ConfigureAwait(false);
            InvalidateDomainCache(domainId);
            return (parsed ?? new GetCookiesDeclarationSettingsResult()) with { Success = true, StatusCode = (int)response.StatusCode };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error updating declaration settings for domain {DomainId}.", domainId);
            return new GetCookiesDeclarationSettingsResult { Success = false, StatusCode = 502, Error = ex.Message };
        }
    }

    private HttpRequestMessage CreatePluginRequest(
        HttpMethod method,
        string relativePath,
        GetCookiesOrchardOptions opts,
        object? jsonBody = null)
    {
        var request = new HttpRequestMessage(method, BuildRequestUri(relativePath, opts.ApiUrl));
        var token = opts.ResolveApiToken();
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.TryAddWithoutValidation("X-API-Key", token);
        }

        if (jsonBody is not null)
        {
            var json = JsonSerializer.Serialize(jsonBody, JsonOptions);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }

        return request;
    }

    private static async Task<string> ReadErrorDetailAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var raw = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(raw))
            {
                using var doc = JsonDocument.Parse(raw);
                if (doc.RootElement.TryGetProperty("detail", out var detail) && detail.ValueKind == JsonValueKind.String)
                {
                    return detail.GetString() ?? $"HTTP {(int)response.StatusCode}";
                }
            }
        }
        catch
        {
            // Ignore malformed error body
        }

        return $"Request failed with HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).";
    }

    private Uri BuildRequestUri(string relativePath, string apiUrl)
    {
        if (_httpClient.BaseAddress is not null)
        {
            return new Uri(relativePath, UriKind.Relative);
        }

        var baseUrl = string.IsNullOrWhiteSpace(apiUrl)
            ? "https://api.getcookies.co"
            : apiUrl.Trim();

        if (!baseUrl.EndsWith('/'))
        {
            baseUrl += "/";
        }

        return new Uri(new Uri(baseUrl, UriKind.Absolute), relativePath);
    }

    private void CacheIfEnabled<T>(string key, CacheEntry<T> entry, int cacheMinutes, string? domainId = null)
    {
        if (cacheMinutes <= 0)
        {
            return;
        }

        var entryOptions = new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(cacheMinutes)
        };
        if (!string.IsNullOrWhiteSpace(domainId))
        {
            entryOptions.AddExpirationToken(GetCacheToken(domainId));
        }

        _cache.Set(key, entry, entryOptions);
    }

    private IChangeToken GetCacheToken(string domainId)
    {
        var key = domainId.Trim().ToLowerInvariant();
        var cts = _cacheTokens.GetOrAdd(key, _ => new CancellationTokenSource());
        if (cts.IsCancellationRequested)
        {
            var fresh = new CancellationTokenSource();
            if (_cacheTokens.TryUpdate(key, fresh, cts))
            {
                cts.Dispose();
                cts = fresh;
            }
            else
            {
                fresh.Dispose();
                cts = _cacheTokens.GetOrAdd(key, _ => new CancellationTokenSource());
            }
        }
        return new CancellationChangeToken(cts.Token);
    }

    private void InvalidateDomainCache(string domainId)
    {
        var key = domainId.Trim().ToLowerInvariant();
        if (_cacheTokens.TryRemove(key, out var cts))
        {
            try
            {
                cts.Cancel();
            }
            finally
            {
                cts.Dispose();
            }
        }
    }

    private sealed record CacheEntry<T>(T? Value);
}

/// <summary>
/// Typed cookie declaration payload returned by the GetCookies public API.
/// </summary>
public sealed class CookieDeclaration
{
    [JsonPropertyName("domain_id")]
    public string DomainId { get; set; } = string.Empty;

    [JsonPropertyName("language")]
    public string Language { get; set; } = "en";

    [JsonPropertyName("last_scanned_at")]
    public string? LastScannedAt { get; set; }

    [JsonPropertyName("total_cookies")]
    public int TotalCookies { get; set; }

    [JsonPropertyName("categories")]
    public List<CookieCategoryGroup> Categories { get; set; } = [];
}

/// <summary>
/// A cookie category group within a <see cref="CookieDeclaration"/>.
/// </summary>
public sealed class CookieCategoryGroup
{
    [JsonPropertyName("key")]
    public string Key { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("cookies")]
    public List<CookieDeclarationItem> Cookies { get; set; } = [];
}

/// <summary>
/// An individual cookie entry within a <see cref="CookieCategoryGroup"/>.
/// </summary>
public sealed class CookieDeclarationItem
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("provider")]
    public string? Provider { get; set; }

    [JsonPropertyName("category")]
    public string? Category { get; set; }

    [JsonPropertyName("duration")]
    public string? Duration { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }
}
