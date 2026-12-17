using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Options;

namespace GetCookies.OrchardCore;

/// <summary>
/// Renders the synchronous GetCookies widget loader script tag manually in Razor layouts or views.
/// Automatically suppresses duplicate output if the head component has already rendered it.
/// </summary>
[HtmlTargetElement("getcookies-head")]
public sealed class GetCookiesHeadTagHelper : TagHelper
{
    private readonly IOptions<GetCookiesOrchardOptions> _options;
    private readonly IHttpContextAccessor? _httpContextAccessor;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCookiesHeadTagHelper"/>.
    /// </summary>
    public GetCookiesHeadTagHelper(
        IOptions<GetCookiesOrchardOptions> options,
        IHttpContextAccessor? httpContextAccessor = null)
    {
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
    /// Gets or sets an optional preview mode override for this tag.
    /// </summary>
    [HtmlAttributeName("preview")]
    public bool? Preview { get; set; }

    /// <inheritdoc />
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        output.TagName = null;

        var httpContext = ViewContext?.HttpContext ?? _httpContextAccessor?.HttpContext;
        if (httpContext is not null && httpContext.Items.ContainsKey(GetCookiesHeadTagHelperComponent.HeadRenderedItemKey))
        {
            output.SuppressOutput();
            return;
        }

        var markup = HeadScriptBuilder.Build(_options.Value, httpContext, Preview);
        output.Content.SetHtmlContent(markup);

        if (httpContext is not null)
        {
            httpContext.Items[GetCookiesHeadTagHelperComponent.HeadRenderedItemKey] = true;
        }
    }
}
