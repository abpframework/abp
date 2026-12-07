using System;
using System.Collections.Generic;

namespace Volo.Abp.AspNetCore.Auditing;

public class AbpAspNetCoreAuditingUrlOptions
{
    public bool IncludeSchema { get; set; }
    
    public bool IncludeHost { get; set; }
    
    public bool IncludeQuery { get; set; }

    /// <summary>
    /// Names of the query string parameters that are not written to the audit log URL, like tokens of the links sent by email.
    /// </summary>
    public HashSet<string> ExcludedQueryParameters { get; } = new(StringComparer.OrdinalIgnoreCase);
}