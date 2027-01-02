using System;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Volo.Abp.AspNetCore.Mvc.Authorization;

[Authorize]
public class AuthTestPage : PageModel
{
    public static Guid FakeUserId { get; } = Guid.NewGuid();

    public ActionResult OnGet()
    {
        return Content("OK");
    }
}
