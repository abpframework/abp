```json
//[doc-seo]
{
    "Description": "Test the permissions, validation and tenant separation of an ABP application with tests that run the whole backend in memory."
}
```

# Book Store Tutorial with React - Part 3: The Tests

````json
//[doc-nav]
{
  "Previous": {
    "Name": "Part 2: The Book Page",
    "Path": "tutorials/book-store-react/part-02"
  },
  "Next": {
    "Name": "Part 4: The Authors",
    "Path": "tutorials/book-store-react/part-04"
  }
}
````

In this part, you test the book API. The tests in the `Acme.BookStore.Tests` project start the whole backend in memory with an empty SQLite database. They call the HTTP API like the React application does, so they also test the permissions and the validation.

## The Book Tests

Create `Acme.BookStore.Tests/BookTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using Acme.BookStore.Entities;
using Acme.BookStore.Services.Dtos;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.MultiTenancy;
using Xunit;

namespace Acme.BookStore;

public class BookTests : BookStoreTestBase
{
    private const string Url = "/api/app/book";

    [Fact]
    public async Task Should_Create_And_Find_A_Book()
    {
        await LoginAsync();

        var response = await Client.PostAsJsonAsync(Url, NewBook("1984"));
        await Client.PostAsJsonAsync(Url, NewBook("Dune"));

        response.IsSuccessStatusCode.ShouldBeTrue();
        var books = await Client.GetFromJsonAsync<PagedResultDto<BookDto>>(Url + "?filter=19");
        books!.TotalCount.ShouldBe(1);
        books.Items[0].Name.ShouldBe("1984");
    }

    [Fact]
    public async Task Should_Not_Accept_An_Empty_Name()
    {
        await LoginAsync();

        var response = await Client.PostAsJsonAsync(Url, NewBook(""));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Should_Not_Show_The_Books_Without_The_Permission()
    {
        await WithUnitOfWorkAsync(async services =>
        {
            var userManager = services.GetRequiredService<IdentityUserManager>();
            var user = new IdentityUser(Guid.NewGuid(), "john", "john@abp.io");
            (await userManager.CreateAsync(user, "1q2w3E*")).Succeeded.ShouldBeTrue();
        });
        await LoginAsync("john");

        var response = await Client.GetAsync(Url);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Should_Not_Show_The_Books_Of_A_Tenant_To_Others()
    {
        await WithUnitOfWorkAsync(async services =>
        {
            using (services.GetRequiredService<ICurrentTenant>().Change(Guid.NewGuid()))
            {
                await services.GetRequiredService<IRepository<Book, Guid>>()
                    .InsertAsync(new Book(Guid.NewGuid(), "1984", new DateOnly(1949, 6, 8), 20));
            }
        });
        await LoginAsync();

        var books = await Client.GetFromJsonAsync<PagedResultDto<BookDto>>(Url);

        books!.TotalCount.ShouldBe(0);
    }

    private static CreateUpdateBookDto NewBook(string name)
    {
        return new CreateUpdateBookDto { Name = name, PublishDate = new DateOnly(1949, 6, 8), Price = 20 };
    }
}
```

* `LoginAsync` logs in as the given user, or as `admin`.
* `Client` calls the HTTP API.
* `WithUnitOfWorkAsync` runs your code directly in the backend. Use it to prepare data that the API can not create.

Each test has its own database, so the tests don't affect each other.

## Run the Tests

Stop the backend and run this in the solution folder:

```bash
dotnet test
```

Every test should pass. To see that the tests really protect the books, remove the `[Authorize]` attribute of the `BookAppService` class and run them again: the permission test fails. Then put the attribute back.

These three checks are worth repeating for every feature: a user without the permission is refused, invalid data is refused, and a tenant does not see the data of another.
