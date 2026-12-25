using Microsoft.AspNetCore.Mvc;

namespace Volo.Abp.AspNetCore.Mvc.Authentication;

[Route("api/challenge-account-test/[action]")]
public class TestChallengeAccountController : ChallengeAccountController
{
    public TestChallengeAccountController()
        : base(["Cookie"])
    {
    }
}
