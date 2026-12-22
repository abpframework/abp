using System.Collections.Generic;

namespace Volo.Abp.OpenIddict.WildcardDomains;

public class AbpOpenIddictWildcardDomainOptions
{
    public bool EnableWildcardDomainSupport { get; set; }

    /// <summary>
    /// Wildcard domains format. For example, https://{0}.example.com binds the subdomain to the current tenant,
    /// while https://*.example.com trusts every matching subdomain. Callbacks must also be registered on the parent domain.
    /// </summary>
    public HashSet<string> WildcardDomainsFormat { get; }

    public AbpOpenIddictWildcardDomainOptions()
    {
        WildcardDomainsFormat = new HashSet<string>();
    }
}
