using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;

namespace Volo.Abp.AspNetCore.Mvc.Redirects;

[Route("api/redirect-test")]
public class RedirectTestController : AbpController
{
    [HttpGet]
    public Task<RedirectResult> RedirectAsync(string returnUrl, string returnUrlHash)
    {
        return RedirectSafelyAsync(returnUrl, returnUrlHash);
    }
}
