using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http.Extensions;
using Volo.Abp.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Volo.Abp.Account.Web.ProfileManagement;
using Volo.Abp.Validation;

namespace Volo.Abp.Account.Web.Pages.Account;

public class ManageModel : AccountPageModel
{
    [HiddenInput]
    [BindProperty(SupportsGet = true)]
    public string ReturnUrl { get; set; }

    public ProfileManagementPageCreationContext ProfileManagementPageCreationContext { get; private set; }

    protected ProfileManagementPageOptions Options { get; }

    public ManageModel(IOptions<ProfileManagementPageOptions> options)
    {
        Options = options.Value;
    }

    public virtual async Task<IActionResult> OnGetAsync()
    {
        ProfileManagementPageCreationContext = new ProfileManagementPageCreationContext(ServiceProvider);

        foreach (var contributor in Options.Contributors)
        {
            await contributor.ConfigureAsync(ProfileManagementPageCreationContext);
        }

        await CheckReturnUrlAsync();

        return Page();
    }

    public virtual async Task<IActionResult> OnPostAsync()
    {
        ProfileManagementPageCreationContext = new ProfileManagementPageCreationContext(ServiceProvider);

        foreach (var contributor in Options.Contributors)
        {
            await contributor.ConfigureAsync(ProfileManagementPageCreationContext);
        }

        await CheckReturnUrlAsync();

        return Page();
    }

    protected virtual async Task CheckReturnUrlAsync()
    {
        if (ReturnUrl == null ||
            Url.IsLocalUrl(ReturnUrl) ||
            IsCurrentAppUrl(ReturnUrl) ||
            await AppUrlProvider.IsRedirectAllowedUrlAsync(ReturnUrl))
        {
            return;
        }

        ReturnUrl = null;
    }

    protected virtual bool IsCurrentAppUrl(string url)
    {
        var queryOrFragmentStart = url.IndexOfAny(['?', '#']);
        return !(queryOrFragmentStart < 0 ? url : url.Substring(0, queryOrFragmentStart)).Contains('\\') &&
               !url.Any(char.IsControl) &&
               Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
               Uri.TryCreate(UriHelper.BuildAbsolute(Request.Scheme, Request.Host, Request.PathBase).EnsureEndsWith('/'), UriKind.Absolute, out var appUri) &&
               uri.UserInfo.IsNullOrEmpty() &&
               uri.Scheme == appUri.Scheme &&
               uri.Host == appUri.Host &&
               uri.Port == appUri.Port &&
               uri.AbsolutePath.EnsureEndsWith('/').StartsWith(appUri.AbsolutePath, StringComparison.Ordinal);
    }
}
