using System.Threading;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Shouldly;
using Volo.Abp.Uow;

namespace Volo.Abp.AspNetCore.Mvc.Uow;

[IgnoreAntiforgeryToken]
public class UnitOfWorkTestPage : PageModel
{
    private readonly TestUnitOfWorkConfig _testUnitOfWorkConfig;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    private IUnitOfWork CurrentUnitOfWork => _unitOfWorkManager.Current;

    public UnitOfWorkTestPage(TestUnitOfWorkConfig testUnitOfWorkConfig, IUnitOfWorkManager unitOfWorkManager)
    {
        _testUnitOfWorkConfig = testUnitOfWorkConfig;
        _unitOfWorkManager = unitOfWorkManager;
    }

    public IActionResult OnGetRequiresUow()
    {
        CurrentUnitOfWork.ShouldNotBeNull();
        CurrentUnitOfWork.Options.IsTransactional.ShouldBeFalse();

        return Content("OK");
    }

    public IActionResult OnPostRequiresUow()
    {
        CurrentUnitOfWork.ShouldNotBeNull();
        CurrentUnitOfWork.Options.IsTransactional.ShouldBeTrue();

        return Content("OK");
    }

    public IActionResult OnQueryRequiresUow()
    {
        CurrentUnitOfWork.ShouldNotBeNull();
        CurrentUnitOfWork.Options.IsTransactional.ShouldBeFalse();

        return Content("OK");
    }

    [UnitOfWork(isTransactional: true)]
    public ObjectResult OnGetHandledException()
    {
        CurrentUnitOfWork.ShouldNotBeNull();
        CurrentUnitOfWork.Options.IsTransactional.ShouldBeTrue();

        throw new UserFriendlyException("This is a sample exception!");
    }

    [UnitOfWork(isTransactional: true)]
    public ObjectResult OnGetExceptionAfterRequestAborted()
    {
        HttpContext.RequestAborted = new CancellationToken(canceled: true);

        throw new UserFriendlyException("This is a sample exception!");
    }

    [UnitOfWork(isTransactional: true)]
    public ObjectResult OnGetRequestAborted()
    {
        HttpContext.RequestAborted = new CancellationToken(canceled: true);

        //Prevent rendering of pages.
        return new ObjectResult("");
    }

    public ObjectResult OnGetExceptionOnComplete()
    {
        CurrentUnitOfWork.ShouldNotBeNull();
        CurrentUnitOfWork.Options.IsTransactional.ShouldBeFalse();

        _testUnitOfWorkConfig.ThrowExceptionOnComplete = true;

        //Prevent rendering of pages.
        return new ObjectResult("");
    }
}
