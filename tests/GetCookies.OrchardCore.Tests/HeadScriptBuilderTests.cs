using Microsoft.AspNetCore.Http;
using Xunit;

namespace GetCookies.OrchardCore.Tests;

public class HeadScriptBuilderTests
{
    [Fact]
    public void Build_DefaultOptions_EmitsSynchronousOrchardCoreLoaderScript()
    {
        var options = new GetCookiesOrchardOptions
        {
            DomainId = "dom_orchard_123"
        };

        var html = HeadScriptBuilder.Build(options);

        Assert.Contains("src=\"https://api.getcookies.co/api/v1/widget/loader.js?id=dom_orchard_123\"", html);
        Assert.Contains("data-platform=\"orchardcore\"", html);
        Assert.Contains("data-cfasync=\"false\"", html);
        Assert.Contains("data-no-optimize=\"1\"", html);
        Assert.Contains("data-no-defer=\"1\"", html);
        Assert.Contains("data-uet=\"true\"", html);
        Assert.DoesNotContain(" async", html);
        Assert.DoesNotContain(" defer", html);
        Assert.DoesNotContain("data-blocking=\"false\"", html);
        Assert.DoesNotContain("data-preview=", html);
        Assert.DoesNotContain("nonce=", html);
    }

    [Fact]
    public void Build_WithDisabledBlockingAndUetAndPreviewAndNonce_IncludesExpectedAttributes()
    {
        var options = new GetCookiesOrchardOptions
        {
            DomainId = "dom/with spaces",
            EnableAutoBlocking = false,
            EnableUetConsentMode = false,
            EnablePreviewMode = true,
            CspNonceHttpContextItemKey = "MyNonce"
        };

        var httpContext = new DefaultHttpContext();
        httpContext.Items["MyNonce"] = "abc-123-nonce";

        var html = HeadScriptBuilder.Build(options, httpContext);

        Assert.Contains("?id=dom%2Fwith%20spaces", html);
        Assert.Contains("data-blocking=\"false\"", html);
        Assert.Contains("data-uet=\"false\"", html);
        Assert.Contains("data-preview=\"true\"", html);
        Assert.Contains("nonce=\"abc-123-nonce\"", html);
        Assert.DoesNotContain(" async", html);
        Assert.DoesNotContain(" defer", html);
    }

    [Fact]
    public void Build_WithEmptyDomainId_ReturnsHtmlComment()
    {
        var options = new GetCookiesOrchardOptions { DomainId = "" };

        var html = HeadScriptBuilder.Build(options);

        Assert.StartsWith("<!--", html);
        Assert.Contains("DomainId", html);
        Assert.DoesNotContain("<script", html);
    }

    [Fact]
    public void Build_OnOrchardAdminRoute_ReturnsSuppressedComment()
    {
        var options = new GetCookiesOrchardOptions { DomainId = "dom_123" };
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = "/Admin/Settings";

        var html = HeadScriptBuilder.Build(options, httpContext);

        Assert.StartsWith("<!--", html);
        Assert.Contains("Admin", html);
        Assert.DoesNotContain("<script", html);
    }
}
