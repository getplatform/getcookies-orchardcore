using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Options;
using Xunit;

namespace GetCookies.OrchardCore.Tests;

public class HeadTagHelperComponentTests
{
    [Fact]
    public async Task ProcessAsync_HeadElement_InjectsFirstInHeadAndDeduplicates()
    {
        var options = Options.Create(new GetCookiesOrchardOptions
        {
            DomainId = "dom_head_test",
            AutoInjectHeadScript = true
        });

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = "/articles/hello-world";
        var accessor = new HttpContextAccessor { HttpContext = httpContext };
        var component = new GetCookiesHeadTagHelperComponent(options, accessor);

        Assert.Equal(int.MinValue, component.Order);

        var output1 = CreateHeadOutput();
        await component.ProcessAsync(CreateContext("head"), output1);

        var preContent1 = output1.PreContent.GetContent();
        Assert.Contains("src=\"https://api.getcookies.co/api/v1/widget/loader.js?id=dom_head_test\"", preContent1);
        Assert.Contains("data-platform=\"orchardcore\"", preContent1);

        // Second invocation on the same HttpContext must be deduplicated
        var output2 = CreateHeadOutput();
        await component.ProcessAsync(CreateContext("head"), output2);
        Assert.Equal(string.Empty, output2.PreContent.GetContent());

        // Manual <getcookies-head /> tag helper must also suppress duplicate output
        var headTagHelper = new GetCookiesHeadTagHelper(options, accessor)
        {
            ViewContext = new ViewContext { HttpContext = httpContext }
        };
        var tagHelperOutput = CreateHeadOutput("getcookies-head");
        await headTagHelper.ProcessAsync(CreateContext("getcookies-head"), tagHelperOutput);
        Assert.True(tagHelperOutput.IsContentModified || tagHelperOutput.TagName is null);
        Assert.Equal(string.Empty, tagHelperOutput.Content.GetContent());
    }

    [Fact]
    public async Task ProcessAsync_OrchardAdminRoute_SuppressesHeadInjection()
    {
        var options = Options.Create(new GetCookiesOrchardOptions
        {
            DomainId = "dom_head_test",
            AutoInjectHeadScript = true,
            AdminPathPrefix = "/Admin"
        });

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = "/Admin/Contents";
        var accessor = new HttpContextAccessor { HttpContext = httpContext };
        var component = new GetCookiesHeadTagHelperComponent(options, accessor);

        var output = CreateHeadOutput();
        await component.ProcessAsync(CreateContext("head"), output);

        Assert.Equal(string.Empty, output.PreContent.GetContent());
        Assert.False(httpContext.Items.ContainsKey(GetCookiesHeadTagHelperComponent.HeadRenderedItemKey));
    }

    [Fact]
    public async Task ProcessAsync_NonAdminGuideRoute_StillInjectsScript()
    {
        var options = Options.Create(new GetCookiesOrchardOptions
        {
            DomainId = "dom_head_test",
            AutoInjectHeadScript = true,
            AdminPathPrefix = "/Admin"
        });

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = "/admin-guide";
        var accessor = new HttpContextAccessor { HttpContext = httpContext };
        var component = new GetCookiesHeadTagHelperComponent(options, accessor);

        var output = CreateHeadOutput();
        await component.ProcessAsync(CreateContext("head"), output);

        Assert.Contains("<script", output.PreContent.GetContent());
    }

    private static TagHelperContext CreateContext(string tagName) =>
        new(
            tagName: tagName,
            allAttributes: new TagHelperAttributeList(),
            items: new Dictionary<object, object>(),
            uniqueId: Guid.NewGuid().ToString("N"));

    private static TagHelperOutput CreateHeadOutput(string tagName = "head") =>
        new(
            tagName: tagName,
            attributes: new TagHelperAttributeList(),
            getChildContentAsync: (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
}
