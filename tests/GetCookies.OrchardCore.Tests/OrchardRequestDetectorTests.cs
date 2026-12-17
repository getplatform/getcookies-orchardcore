using System.Globalization;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace GetCookies.OrchardCore.Tests;

public class OrchardRequestDetectorTests
{
    [Theory]
    [InlineData("/Admin", true)]
    [InlineData("/admin", true)]
    [InlineData("/Admin/Contents", true)]
    [InlineData("/admin/Settings/General", true)]
    [InlineData("/admin-guide", false)]
    [InlineData("/admin-guide/intro", false)]
    [InlineData("/blog/my-post", false)]
    [InlineData("/", false)]
    public void IsOrchardAdminRequest_MatchesOnlyExactPrefixOrSegment(string path, bool expected)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = path;

        var result = OrchardRequestDetector.IsOrchardAdminRequest(httpContext, "/Admin");

        Assert.Equal(expected, result);
    }

    [Fact]
    public void IsOrchardAdminRequest_WhenIsAdminItemIsTrue_ReturnsTrue()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = "/some-custom-route";
        httpContext.Items["IsAdmin"] = true;

        var result = OrchardRequestDetector.IsOrchardAdminRequest(httpContext, "/Admin");

        Assert.True(result);
    }

    [Theory]
    [InlineData("nb-NO", "no")]
    [InlineData("nn-NO", "no")]
    [InlineData("de-DE", "de")]
    [InlineData("fr", "fr")]
    public void ResolveLanguage_MapsNorwegianCulturesToNo(string cultureName, string expectedLanguage)
    {
        var original = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(cultureName);
            var options = new GetCookiesOrchardOptions
            {
                UseRequestCultureForDeclaration = true,
                DefaultLanguage = "en"
            };

            var resolved = OrchardRequestDetector.ResolveLanguage(null, options);

            Assert.Equal(expectedLanguage, resolved);
        }
        finally
        {
            CultureInfo.CurrentUICulture = original;
        }
    }

    [Fact]
    public void ResolveLanguage_ExplicitLanguageTakesPrecedenceAndNormalizesNbNn()
    {
        var options = new GetCookiesOrchardOptions
        {
            UseRequestCultureForDeclaration = true,
            DefaultLanguage = "en"
        };

        Assert.Equal("no", OrchardRequestDetector.ResolveLanguage("nb", options));
        Assert.Equal("no", OrchardRequestDetector.ResolveLanguage("nn", options));
        Assert.Equal("es", OrchardRequestDetector.ResolveLanguage("es", options));
    }

    [Fact]
    public void ResolveCspNonce_ReturnsNonceFromHttpContextItems()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Items["CspNonce"] = "nonce-value";

        Assert.Equal("nonce-value", OrchardRequestDetector.ResolveCspNonce(httpContext, "CspNonce"));
        Assert.Null(OrchardRequestDetector.ResolveCspNonce(httpContext, "MissingKey"));
        Assert.Null(OrchardRequestDetector.ResolveCspNonce(null, "CspNonce"));
    }
}
