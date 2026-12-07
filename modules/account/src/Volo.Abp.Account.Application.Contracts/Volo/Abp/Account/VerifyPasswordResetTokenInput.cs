using System;
using System.ComponentModel.DataAnnotations;
using Volo.Abp.Auditing;

namespace Volo.Abp.Account;

public class VerifyPasswordResetTokenInput
{
    public Guid UserId { get; set; }

    [Required]
    [DisableAuditing]
    public string ResetToken { get; set; }
}
