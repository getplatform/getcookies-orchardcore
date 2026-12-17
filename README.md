# GetCookies for Orchard Core CMS

[![NuGet](https://img.shields.io/nuget/v/GetCookies.OrchardCore.svg)](https://www.nuget.org/packages/GetCookies.OrchardCore)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](https://opensource.org/licenses/MIT)

GDPR/CCPA-compliant cookie consent management and live cookie declaration for **Orchard Core CMS** (.NET 8 & .NET 9) powered by [GetCookies](https://getcookies.co).

Built strictly on `Microsoft.NET.Sdk.Razor` and `Microsoft.AspNetCore.App` with **zero external `OrchardCore.*` package dependencies**, so it installs cleanly across **Orchard Core 1.8.x, 2.0.x, and 2.1.x** without assembly version lock-in.

## Features

- **Automatic First-in-`<head>` Injection**: Synchronous GetCookies loader (`Order = int.MinValue`) guarantees Google Consent Mode v2, Microsoft UET Consent Mode, and automatic script blocking initialize before analytics/marketing tags.
- **Orchard Core Admin Route Exclusion**: Automatically suppresses banner injection on `/Admin`, `/admin`, `/Admin/...` routes and when `HttpContext.Items["IsAdmin"]` is `true`, while keeping content routes like `/admin-guide` active.
- **Multi-Tenant Orchard Core Config Support**: Binds from `"GetCookies"` or Orchard Core's tenant-scoped `"OrchardCore_GetCookies"` configuration section.
- **CSP Nonce Support**: Reads per-request Content Security Policy nonces from `HttpContext.Items["CspNonce"]` (configurable).
- **Live Cookie Declaration** *(paid GetCookies plan)*: Server-rendered HTML or client-side embed with `accordion`, `table`, `cards`, and `flat` layouts, `IMemoryCache` caching, and automatic `CultureInfo.CurrentUICulture` detection (including `nb`/`nn` -> `no`).
- **Preferences Trigger TagHelper**: `<getcookies-preferences-button />` for footer links and privacy pages.

---

## Installation

```bash
dotnet add package GetCookies.OrchardCore
```

---

## Quick Start

### 1. Register Services (`Program.cs`)

```csharp
using GetCookies.OrchardCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOrchardCms();
builder.Services.AddGetCookiesOrchardCore(builder.Configuration);

var app = builder.Build();
app.UseOrchardCore();
app.Run();
```

Or configure programmatically:

```csharp
builder.Services.AddGetCookiesOrchardCore(options =>
{
    options.DomainId = "your-domain-id";
    options.DeclarationLayout = "cards";
    options.AdminPathPrefix = "/Admin";
});
```

### 2. Configure `appsettings.json` (Single Site or Multi-Tenant)

#### Standard `appsettings.json`

```json
{
  "GetCookies": {
    "DomainId": "your-domain-id",
    "EnableAutoBlocking": true,
    "EnableUetConsentMode": true,
    "AutoInjectHeadScript": true,
    "AdminPathPrefix": "/Admin",
    "UseRequestCultureForDeclaration": true,
    "DefaultLanguage": "en",
    "DeclarationLayout": "accordion",
    "DeclarationColumns": "name,provider,duration,description",
    "DeclarationMode": "server",
    "DeclarationIncludeStyles": true,
    "DeclarationCacheMinutes": 30
  }
}
```

#### Multi-Tenant Orchard Core (`OrchardCore` `appsettings.json` / Environment Variables)

In multi-tenant Orchard Core setups, per-tenant settings inside `"OrchardCore": { "<TenantName>": { ... } }` are surfaced to the tenant's `IConfiguration`. `AddGetCookiesOrchardCore` checks `"GetCookies"` first and automatically falls back to `"OrchardCore_GetCookies"`:

```json
{
  "OrchardCore": {
    "Default": {
      "OrchardCore_GetCookies": {
        "DomainId": "tenant-default-domain-id",
        "DeclarationLayout": "accordion"
      }
    },
    "TenantNordics": {
      "OrchardCore_GetCookies": {
        "DomainId": "tenant-nordics-domain-id",
        "DefaultLanguage": "no",
        "DeclarationLayout": "cards"
      }
    }
  }
}
```

Or via environment variables:

```bash
OrchardCore__TenantNordics__OrchardCore_GetCookies__DomainId=tenant-nordics-domain-id
```

### 3. Enable TagHelpers in Razor Views (`_ViewImports.cshtml`)

If you use the manual TagHelpers in your Orchard Core theme (`Views/_ViewImports.cshtml`):

```cshtml
@addTagHelper *, GetCookies.OrchardCore
```

*(Note: Automatic `<head>` injection via `GetCookiesHeadTagHelperComponent` works out of the box without adding any tag to your theme layout.)*

---

## Usage in Razor & Liquid Themes

### Head Script (Automatic + Manual)

When `AutoInjectHeadScript` is `true` (default), `GetCookiesHeadTagHelperComponent` automatically injects the synchronous `<script>` tag as the first child of `<head>` and deduplicates via `HttpContext.Items`.

If you set `"AutoInjectHeadScript": false` and want explicit placement in `Layout.cshtml`:

```cshtml
<head>
    <getcookies-head />
    ...
</head>
```

Or in an Orchard Core Liquid template:

```liquid
{% helper "getcookies-head" %}
```

### Live Cookie Declaration

> **Note:** Live Cookie Declaration requires a paid GetCookies plan ([https://getcookies.co/pricing](https://getcookies.co/pricing)). On Free plans (HTTP `403`), `<getcookies-declaration />` gracefully renders an HTML comment without breaking your page.

In Razor (`CookiePolicy.cshtml` or theme view):

```cshtml
<getcookies-declaration layout="accordion" />

<!-- Override language, columns, or rendering mode -->
<getcookies-declaration
    language="no"
    layout="cards"
    columns="name,provider,duration,description"
    mode="server"
    include-styles="true" />
```

In Orchard Core Liquid templates:

```liquid
{% helper "getcookies-declaration", layout: "cards", mode: "server" %}
```

Available layouts: `accordion` (default), `table`, `cards`, `flat`.
Available modes: `server` (default, cached via `IMemoryCache`) or `embed` (client-side script).

### Cookie Preferences Button

In Razor footer (`Layout.cshtml`):

```cshtml
<getcookies-preferences-button label="Cookie settings" class="btn btn-link nav-link" />
```

In Orchard Core Liquid templates:

```liquid
{% helper "getcookies-preferences-button", label: "Cookie settings", class: "btn btn-link" %}
```

### Paid Mode Admin Studio (`<getcookies-admin-studio />`)

Drop the self-contained Admin Studio TagHelper into an authenticated Orchard Core admin view:

```cshtml
<getcookies-admin-studio />
<!-- or <getcookies-orchard-studio /> -->
```

- **1-Click Connect**: Captures `DomainId` and `PluginToken` (`gcpat_...`) automatically.
- **1-Click "Match My Site's Design"** (`MatchSiteStyleAsync`): Extracts your tenant's palette, font, and corner radius and applies them to your live banner (Paid Mode).
- **Custom Banner Styling** (`UpdateAppearanceAsync`): Customize colors, layout (`box|banner|bar`), position, and border radius directly inside Orchard Core (Paid Mode).
- **Always-Updated Cookie Page & Visibility Controls** (`UpdateDeclarationSettingsAsync`): Toggle which detected cookies appear in `<getcookies-declaration />` and automatically invalidate `IMemoryCache`.
- **Free / Unconnected Mode**: Displays a locked **Paid Mode Preview** with detected cookies and an **"Activate Paid Mode on GetCookies.co →"** CTA.

---

## Orchard Core Admin Exclusion

By default, `AdminPathPrefix` is `"/Admin"`. Requests to `/Admin`, `/admin`, `/Admin/Contents`, or any request where `HttpContext.Items["IsAdmin"]` is `true` will suppress banner script injection. Segment matching ensures public content paths like `/admin-guide` still receive the consent banner.

If you customized Orchard Core's admin path prefix (e.g. `"/Manage"`), set:

```json
{
  "GetCookies": {
    "DomainId": "your-domain-id",
    "AdminPathPrefix": "/Manage"
  }
}
```

---

## Configuration Options

| Option | Type | Default | Description |
| --- | --- | --- | --- |
| `DomainId` | `string` | `""` | Your GetCookies Domain ID |
| `ApiKey` | `string` | `""` | Optional GetCookies API key |
| `ApiUrl` | `string` | `"https://api.getcookies.co"` | GetCookies API base URL |
| `LoaderUrl` | `string` | `"https://api.getcookies.co/api/v1/widget/loader.js"` | Synchronous loader script URL |
| `DeclarationScriptUrl` | `string` | `"https://api.getcookies.co/api/v1/widget/cookie-declaration.js"` | Embed script URL for `mode="embed"` |
| `EnableAutoBlocking` | `bool` | `true` | Enables automatic script/cookie blocking |
| `EnableUetConsentMode` | `bool` | `true` | Enables Microsoft UET Consent Mode |
| `EnablePreviewMode` | `bool` | `false` | Enables GetCookies preview mode |
| `AutoInjectHeadScript` | `bool` | `true` | Automatically injects loader as first tag in `<head>` |
| `AdminPathPrefix` | `string` | `"/Admin"` | Orchard Core admin route prefix to exclude |
| `UseRequestCultureForDeclaration` | `bool` | `true` | Uses `CultureInfo.CurrentUICulture` (`nb`/`nn` -> `no`) |
| `DefaultLanguage` | `string` | `"en"` | Fallback ISO 639-1 language code |
| `DeclarationLayout` | `string` | `"accordion"` | `accordion`, `table`, `cards`, or `flat` |
| `DeclarationColumns` | `string` | `"name,provider,duration,description"` | Comma-separated table/card columns |
| `DeclarationMode` | `string` | `"server"` | `server` or `embed` |
| `DeclarationIncludeStyles` | `bool` | `true` | Includes built-in declaration CSS |
| `DeclarationCacheMinutes` | `int` | `30` | `IMemoryCache` TTL in minutes |
| `CspNonceHttpContextItemKey` | `string` | `"CspNonce"` | `HttpContext.Items` key containing CSP nonce |

---

## Support & Links

- Website & Dashboard: [https://getcookies.co](https://getcookies.co)
- Issue Tracker: [https://github.com/getplatform/getcookies-orchardcore/issues](https://github.com/getplatform/getcookies-orchardcore/issues)
- License: [MIT](https://opensource.org/licenses/MIT)
