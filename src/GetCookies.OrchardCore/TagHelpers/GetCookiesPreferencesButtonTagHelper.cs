using Microsoft.AspNetCore.Razor.TagHelpers;

namespace GetCookies.OrchardCore;

/// <summary>
/// Renders an accessible button that opens the GetCookies cookie preferences modal.
/// </summary>
[HtmlTargetElement("getcookies-preferences-button")]
public sealed class GetCookiesPreferencesButtonTagHelper : TagHelper
{
    /// <summary>
    /// Gets or sets the button text label. Defaults to <c>Cookie settings</c>.
    /// </summary>
    [HtmlAttributeName("label")]
    public string Label { get; set; } = "Cookie settings";

    /// <summary>
    /// Gets or sets the CSS class attribute applied to the rendered &lt;button&gt;.
    /// </summary>
    [HtmlAttributeName("class")]
    public string? CssClass { get; set; }

    /// <inheritdoc />
    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        output.TagName = "button";
        output.TagMode = TagMode.StartTagAndEndTag;

        if (!output.Attributes.ContainsName("type"))
        {
            output.Attributes.SetAttribute("type", "button");
        }

        output.Attributes.SetAttribute("data-getcookies-preferences", "true");
        output.Attributes.SetAttribute(
            "onclick",
            "window.GetCookies?.openPreferences?.() ?? window.GetCookies?.showBanner?.()");

        if (!string.IsNullOrWhiteSpace(CssClass))
        {
            output.Attributes.SetAttribute("class", CssClass.Trim());
        }

        var childContent = await output.GetChildContentAsync().ConfigureAwait(false);
        if (!childContent.IsEmptyOrWhiteSpace)
        {
            output.Content.SetHtmlContent(childContent);
        }
        else
        {
            output.Content.SetContent(string.IsNullOrWhiteSpace(Label) ? "Cookie settings" : Label);
        }
    }
}
