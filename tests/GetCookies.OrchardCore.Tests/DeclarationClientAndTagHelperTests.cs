using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace GetCookies.OrchardCore.Tests;

public class DeclarationClientAndTagHelperTests
{
    [Fact]
    public async Task GetDeclarationHtmlAsync_RequestsExpectedRouteWithLayoutAndCachesResult()
    {
        var handler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<div class=\"gc-cards\">Cookies</div>", Encoding.UTF8, "text/html")
            });

        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.getcookies.co/")
        };
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var options = Options.Create(new GetCookiesOrchardOptions
        {
            DomainId = "dom_orchard",
            DefaultLanguage = "en",
            UseRequestCultureForDeclaration = false,
            DeclarationCacheMinutes = 30
        });

        var client = new GetCookiesOrchardClient(httpClient, options, cache);

        var first = await client.GetDeclarationHtmlAsync(language: "no", layout: "cards", columns: "name,duration", includeStyles: false);
        var second = await client.GetDeclarationHtmlAsync(language: "no", layout: "cards", columns: "name,duration", includeStyles: false);

        Assert.Equal("<div class=\"gc-cards\">Cookies</div>", first);
        Assert.Equal(first, second);
        Assert.Equal(1, handler.CallCount);

        var requestUri = handler.LastRequestUri!.ToString();
        Assert.Contains("api/v1/public/cookie-declaration/domains/dom_orchard", requestUri);
        Assert.Contains("format=html", requestUri);
        Assert.Contains("language=no", requestUri);
        Assert.Contains("layout=cards", requestUri);
        Assert.Contains("columns=name%2Cduration", requestUri);
        Assert.Contains("include_styles=false", requestUri);
    }

    [Fact]
    public async Task GetDeclarationAsync_DeserializesTypedCookieDeclaration()
    {
        const string json = """
            {
              "domain_id": "dom_orchard",
              "language": "en",
              "total_cookies": 1,
              "categories": [
                {
                  "key": "necessary",
                  "name": "Necessary",
                  "cookies": [
                    {
                      "name": ".AspNetCore.Antiforgery",
                      "provider": "Orchard Core",
                      "duration": "Session",
                      "description": "CSRF protection"
                    }
                  ]
                }
              ]
            }
            """;

        var handler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });

        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.getcookies.co/")
        };
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var options = Options.Create(new GetCookiesOrchardOptions
        {
            DomainId = "dom_orchard",
            UseRequestCultureForDeclaration = false
        });

        var client = new GetCookiesOrchardClient(httpClient, options, cache);
        var result = await client.GetDeclarationAsync("en");

        Assert.NotNull(result);
        Assert.Equal("dom_orchard", result.DomainId);
        Assert.Equal(1, result.TotalCookies);
        Assert.Single(result.Categories);
        Assert.Equal(".AspNetCore.Antiforgery", result.Categories[0].Cookies[0].Name);
        Assert.Contains("api/v1/public/cookie-declaration/domains/dom_orchard?language=en", handler.LastRequestUri!.ToString());
    }

    [Fact]
    public async Task DeclarationTagHelper_WhenHttp403FreePlan_OutputsPaidPlanComment()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));

        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.getcookies.co/")
        };
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var options = Options.Create(new GetCookiesOrchardOptions
        {
            DomainId = "dom_free",
            UseRequestCultureForDeclaration = false
        });

        var client = new GetCookiesOrchardClient(httpClient, options, cache);
        var tagHelper = new GetCookiesDeclarationTagHelper(client, options)
        {
            ViewContext = new ViewContext { HttpContext = new DefaultHttpContext() }
        };

        var output = CreateOutput("getcookies-declaration");
        await tagHelper.ProcessAsync(CreateContext("getcookies-declaration"), output);

        var rendered = output.Content.GetContent();
        Assert.Equal(
            "<!-- GetCookies.OrchardCore: Live Cookie Declaration requires a paid GetCookies plan (https://getcookies.co/pricing) -->",
            rendered);
    }

    [Fact]
    public async Task DeclarationTagHelper_EmbedMode_RendersContainerAndEmbedScriptWithNonce()
    {
        var client = Substitute.For<IGetCookiesOrchardClient>();
        var options = Options.Create(new GetCookiesOrchardOptions
        {
            DomainId = "dom_embed",
            UseRequestCultureForDeclaration = false,
            DefaultLanguage = "en"
        });

        var httpContext = new DefaultHttpContext();
        httpContext.Items["CspNonce"] = "embed-nonce";

        var tagHelper = new GetCookiesDeclarationTagHelper(client, options)
        {
            Mode = "embed",
            Layout = "cards",
            Language = "no",
            ViewContext = new ViewContext { HttpContext = httpContext }
        };

        var output = CreateOutput("getcookies-declaration");
        await tagHelper.ProcessAsync(CreateContext("getcookies-declaration"), output);

        var rendered = output.Content.GetContent();
        Assert.Contains("id=\"getcookies-declaration\"", rendered);
        Assert.Contains("src=\"https://api.getcookies.co/api/v1/widget/cookie-declaration.js?id=dom_embed\"", rendered);
        Assert.Contains("data-platform=\"orchardcore\"", rendered);
        Assert.Contains("data-layout=\"cards\"", rendered);
        Assert.Contains("data-language=\"no\"", rendered);
        Assert.Contains("nonce=\"embed-nonce\"", rendered);
        await client.DidNotReceiveWithAnyArgs().GetDeclarationHtmlAsync();
    }

    [Fact]
    public void AddGetCookiesOrchardCore_BindsOrchardCoreTenantSectionWhenDefaultSectionIsEmpty()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["OrchardCore_GetCookies:DomainId"] = "dom_tenant_a",
                ["OrchardCore_GetCookies:DeclarationLayout"] = "cards",
                ["OrchardCore_GetCookies:AdminPathPrefix"] = "/TenantAdmin"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddGetCookiesOrchardCore(config);

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<GetCookiesOrchardOptions>>().Value;

        Assert.Equal("dom_tenant_a", options.DomainId);
        Assert.Equal("cards", options.DeclarationLayout);
        Assert.Equal("/TenantAdmin", options.AdminPathPrefix);
        Assert.NotNull(provider.GetService<IGetCookiesOrchardClient>());
        Assert.Contains(provider.GetServices<ITagHelperComponent>(), c => c is GetCookiesHeadTagHelperComponent);
    }

    [Fact]
    public async Task PreferencesButtonTagHelper_RendersAccessibleButtonWithLabelAndClass()
    {
        var tagHelper = new GetCookiesPreferencesButtonTagHelper
        {
            Label = "Manage cookies",
            CssClass = "btn btn-secondary"
        };

        var output = CreateOutput("getcookies-preferences-button");
        await tagHelper.ProcessAsync(CreateContext("getcookies-preferences-button"), output);

        Assert.Equal("button", output.TagName);
        Assert.Equal("button", output.Attributes["type"].Value);
        Assert.Equal("true", output.Attributes["data-getcookies-preferences"].Value);
        Assert.Equal("btn btn-secondary", output.Attributes["class"].Value);
        Assert.Contains("openPreferences", output.Attributes["onclick"].Value?.ToString());
        Assert.Equal("Manage cookies", output.Content.GetContent());
    }

    private static TagHelperContext CreateContext(string tagName) =>
        new(
            tagName: tagName,
            allAttributes: new TagHelperAttributeList(),
            items: new Dictionary<object, object>(),
            uniqueId: Guid.NewGuid().ToString("N"));

    private static TagHelperOutput CreateOutput(string tagName) =>
        new(
            tagName: tagName,
            attributes: new TagHelperAttributeList(),
            getChildContentAsync: (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            _responder = responder;
        }

        public int CallCount { get; private set; }
        public Uri? LastRequestUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            LastRequestUri = request.RequestUri;
            return Task.FromResult(_responder(request));
        }
    }
}
