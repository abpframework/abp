```json
//[doc-seo]
{
    "Description": "Explore ABP's official theming system, featuring the LeptonX and Basic themes, to enhance your application's UI effortlessly."
}
```

# The Official Themes
ABP provides a complete UI theming system. While you can build your own themes, you can directly use the following pre-built themes in your applications.

## The LeptonX Theme

[LeptonX Theme](https://x.leptontheme.com/) is the official and default theme when you create a new ABP solution. A screenshot from the LeptonX theme:

![LeptonX Lite application layout](../images/leptonx-theme-users-page.png)

LeptonX theme has two versions:

* [LeptonX Theme](lepton-x/index.md) is included in commercial licenses.
* [LeptonX Lite Theme](lepton-x-lite/index.md) is provided as free.

> If you are looking for the legacy Lepton Theme documentation, please [click here](lepton/index.md).

## The Basic Theme

The Basic Theme is a minimalist theme that doesn't add any styling on top of the plain [Bootstrap](https://getbootstrap.com/) styles. You can take the Basic Theme as the base theme and build your own theme or styling on top of it. Here, a screenshot from the theme:

![basic-theme-application-layout](../images/basic-theme-application-layout.png)

See the following documents based on the UI type you are using:

- [Basic Theme - MVC UI](../framework/ui/mvc-razor-pages/basic-theme.md)
- [Basic Theme - Blazor UI](../framework/ui/blazor/basic-theme.md)
- [Basic Theme - Angular UI](../framework/ui/angular/basic-theme.md)

## Blazor UI Library

When you create an ABP solution with a Blazor host (Blazor Server, Blazor WebAssembly or Blazor WebApp), you can additionally choose the underlying Blazor component library:

* **MudBlazor** — the default for new solutions. A Material Design component library. Each official theme has a MudBlazor version (e.g. `MudBlazorLeptonXTheme`, `MudBlazorLeptonXLiteTheme`, `MudBlazorBasicTheme`).
* **Blazorise** — based on Bootstrap. It was the default before MudBlazor and is still supported.

The choice is made at solution creation time in the ABP Studio new-solution wizard or via the `--blazor-ui-library` option (`abp new ... -bul blazorise` creates a Blazorise solution). It is stored as `blazorUiLibrary` in the `creatingStudioConfiguration` section of the `.abpsln` file, and modules added to the solution later use the same library, as do the web applications added to a microservice solution from ABP Studio. `abp new-module` also accepts `--blazor-ui-library` to use another one.

Solutions created before this value was stored don't have it, so ABP Studio detects the library from the projects of the solution. If it picks the wrong one, add `"blazorUiLibrary": "blazorise"` (or `"mudblazor"`) to the `creatingStudioConfiguration` section of the `.abpsln` file.

## See Also

* [Theming - MVC UI](../framework/ui/mvc-razor-pages/theming.md)
* [Theming - Blazor UI](../framework/ui/blazor/theming.md)
* [Theming - Angular UI](../framework/ui/angular/theming.md)