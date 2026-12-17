# MudBlazor vs Blazorise: Choosing a Blazor UI Library for Your ABP Application

ABP's Blazor UI supports two component libraries: Blazorise and MudBlazor. Blazorise is a paid commercial library, while MudBlazor is free and open source under the MIT license. Both can build a complete ABP application, but they are not equally simple to work with, or to license. This article compares them side by side to help you choose one for your next ABP Blazor project.

## Overview

![How Blazorise and MudBlazor turn your Razor code into a styled page](blazorise-vs-mudblazor-architecture.png)

- **[Blazorise](https://github.com/Megabit/Blazorise)** is a component library that renders through a CSS framework of your choice, such as Bootstrap, Bulma, Fluent UI or Tailwind. It puts an abstraction between your code and the page: you write `<Button>`, a provider translates it into the markup of a CSS framework, and that framework does the styling. In ABP this is Bootstrap 5, so you work with two styling systems: Blazorise's theme and Bootstrap's CSS.
- **[MudBlazor](https://github.com/MudBlazor/MudBlazor)** is an open-source Material Design component library, written in C# with minimal JavaScript. It has no such layer. Its components ship with their own Material Design styles, and a single C# `MudTheme` controls the look, including dark mode.

## Feature comparison

| | MudBlazor | Blazorise |
|---|---|---|
| **Design and styling** | | |
| Design language | Material Design | Taken from the CSS framework (Bootstrap 5 in ABP) |
| Styling systems to learn | One: `MudTheme` | Two: Blazorise `Theme` and the CSS framework |
| Library's own static assets | One stylesheet, one script | Bootstrap, Blazorise styles and JavaScript modules |
| **Components** | | |
| Data grid | ✓ | Separate package |
| Charts | ✓ | Separate package |
| Tree view | ✓ | Separate package |
| Autocomplete | ✓ | Separate package |
| Date, time and color pickers | ✓ | ✓ |
| File upload | ✓ | ✓ |
| Packages to reference | One | Core, provider, icons and extensions |
| **License and community** | | |
| License | MIT, open source | Commercial, source-available |
| Cost | Free | Paid per developer (per project only below €25,000 annual revenue) |
| Without a license | Full use | Evaluation mode: a banner, and components such as DataGrid, Charts, Autocomplete and TreeView limit the items they show |
| Product token in your app | None | Required (`ProductToken`) |
| NuGet downloads (Dec 2026) | 45.7M | 7.6M |
| GitHub stars (Dec 2026) | ~10.7k | ~3.5k |
| **In ABP** | | |
| Themes, modules, ABP Suite, ABP Studio | ✓ | ✓ |
| Default for new solutions | From ABP 11.1 | Before ABP 11.1 |
| Version in ABP 11.x | 9.7.0 | 2.3.0 |

On components, the two are close; the real differences are in setup, styling and licensing. MudBlazor is one package with one styling system and no license to buy. Blazorise works through a CSS framework and needs extra packages and a product token.

## Performance and documentation

Performance rarely decides between the two. Both render through the same Blazor runtime, and both data grids support virtualization and server-side data loading. In our local tests, the two libraries were only a few milliseconds apart on a paged grid, while with 1,000 rows on a single page MudBlazor loaded the page **about twice as fast** and sorted the table **about three times faster**.

Both libraries are well documented: every component has its own page with live examples and an API reference. MudBlazor also has an online playground, [Try MudBlazor](https://try.mudblazor.com), for trying components without creating a project.

## Licensing

![MudBlazor is MIT licensed; Blazorise is commercially licensed](licensing.png)

For a team, this difference adds up. Blazorise's Professional and Enterprise licenses are counted per developer, and every application has to be configured with a product token. **With MudBlazor there is nothing to buy, count or renew.**

## Using each library in ABP

Pick the library in ABP Studio's New Solution wizard or with the CLI's `--blazor-ui-library` option:

```bash
abp new MyApp -u blazor-server --blazor-ui-library mudblazor
abp new MyApp -u blazor-server --blazor-ui-library blazorise
```

**From ABP 11.1, MudBlazor is the default**, so the option can be left out; passing it explicitly gives the same result on older CLI versions that still default to Blazorise. Each solution uses one library, and modules you add to it later, in ABP Studio or with `abp new-module`, use the same library.

## When to choose which

![A short decision flow for choosing between Blazorise and MudBlazor](decision.png)

**For most ABP projects, MudBlazor is the better choice:** it is free under the MIT license, simpler to set up and style, faster when a grid shows many rows at once, and has the larger community.

## Conclusion

MudBlazor gives ABP Blazor applications a complete, free and actively developed component library, supported across ABP's themes, modules and tooling. To start, create a solution with `abp new MyApp -u blazor-server --blazor-ui-library mudblazor`.

Finally, a note for ABP customers: the licensing agreement between Volosoft and Blazorise concludes at the end of 2026.

Blazorise licenses obtained through ABP remain valid until their current expiration date, with updates, patch releases and technical support from Blazorise until then; no action is required. If you have an eligible ABP commercial subscription and have not claimed your Blazorise license yet, you can request it through the Blazorise support system until December 31, 2026.

From January 1, 2027, no new Blazorise licenses or renewals are issued through ABP, and renewing your ABP subscription does not extend your Blazorise license. After expiration, you can keep using the last Blazorise version covered by your license, including in production. For further updates, patch releases or technical support, you need a license directly from Blazorise; see their [pricing page](https://blazorise.com/pricing).

This change does not affect ABP's support for Blazor. We would like to thank the Blazorise team for their valuable collaboration over the years.

## References

- [MudBlazor documentation](https://mudblazor.com/) and [GitHub repository](https://github.com/MudBlazor/MudBlazor)
- [Blazorise documentation](https://blazorise.com/docs), [GitHub repository](https://github.com/Megabit/Blazorise), [pricing](https://blazorise.com/pricing) and [license](https://blazorise.com/license)
- [ABP Blazor UI](https://abp.io/docs/11.1/framework/ui/blazor/overall)
- [ABP UI themes: Blazor UI library](https://abp.io/docs/11.1/ui-themes)
- [ABP CLI](https://abp.io/docs/11.1/cli)
