```json
//[doc-seo]
{
    "Description": "Create the backend of the bookstore: an entity, its database table, permissions and an application service that ABP exposes as an HTTP API."
}
```

# Book Store Tutorial with React - Part 1: The Backend

````json
//[doc-nav]
{
  "Previous": {
    "Name": "Overview",
    "Path": "tutorials/book-store-react/index"
  },
  "Next": {
    "Name": "Part 2: The Book Page",
    "Path": "tutorials/book-store-react/part-02"
  }
}
````

In this part, you create the book entity and an HTTP API to manage the books.

## The Entity

Create `Acme.BookStore/Entities/Book.cs`:

```csharp
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace Acme.BookStore.Entities;

public class Book : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public const int MaxNameLength = 128;

    public Guid? TenantId { get; private set; }

    public string Name { get; private set; } = null!;

    public DateOnly PublishDate { get; set; }

    public decimal Price { get; set; }

    protected Book()
    {
        // For Entity Framework Core
    }

    public Book(Guid id, string name, DateOnly publishDate, decimal price)
        : base(id)
    {
        SetName(name);
        PublishDate = publishDate;
        Price = price;
    }

    public void SetName(string name)
    {
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), MaxNameLength);
    }
}
```

* `AuditedAggregateRoot` adds the `Id` and who created and changed the book, and when. ABP fills these values.
* `IMultiTenant` separates the books of the [tenants](../../framework/architecture/multi-tenancy/index.md). ABP sets `TenantId` and filters the queries, so a tenant never sees the books of another.
* `Name` has a private setter, so no code can create a book without a valid name.

See [Entities](../../framework/architecture/domain-driven-design/entities.md) for more.

## The Database Table

Add a `DbSet` to the class in `Acme.BookStore/Data/BookStoreDbContext.cs`:

```csharp
public DbSet<Book> Books { get; set; }
```

Add the mapping to the end of its `OnModelCreating` method:

```csharp
builder.Entity<Book>(b =>
{
    b.ToTable(DbTablePrefix + "Books");
    b.ConfigureByConvention();
    b.Property(x => x.Name).IsRequired().HasMaxLength(Book.MaxNameLength);
    b.Property(x => x.Price).HasPrecision(18, 2);
});
```

Add this line to the beginning of the same file:

```csharp
using Acme.BookStore.Entities;
```

`ConfigureByConvention` maps the properties of the base class, so call it for every entity.

## The Permissions

Replace the content of `Acme.BookStore/Permissions/BookStorePermissions.cs`:

```csharp
namespace Acme.BookStore.Permissions;

public static class BookStorePermissions
{
    public const string GroupName = "BookStore";

    public static class Books
    {
        public const string Default = GroupName + ".Books";
        public const string Create = Default + ".Create";
        public const string Edit = Default + ".Edit";
        public const string Delete = Default + ".Delete";
    }
}
```

Then define them in the `Define` method in `Acme.BookStore/Permissions/BookStorePermissionDefinitionProvider.cs`, after the `group` variable:

```csharp
var books = group.AddPermission(BookStorePermissions.Books.Default, L("Permission:Books"));
books.AddChild(BookStorePermissions.Books.Create, L("Permission:Create"));
books.AddChild(BookStorePermissions.Books.Edit, L("Permission:Edit"));
books.AddChild(BookStorePermissions.Books.Delete, L("Permission:Delete"));
```

The permissions now appear in the permission window of the users and the roles.

## The Texts

Add these lines to the `texts` in `Acme.BookStore/Localization/BookStore/en.json`:

```json
"Permission:Books": "Books",
"Permission:Create": "Create",
"Permission:Edit": "Edit",
"Permission:Delete": "Delete",
"Books": "Books",
"NewBook": "New book",
"Name": "Name",
"PublishDate": "Publish date",
"Price": "Price",
"BookDeletionConfirmation": "The book {0} will be deleted."
```

The last six are for the page in the next part. Add the translations to `tr.json` in the same folder. A text that has no translation is shown in English.

## The Application Service

The application service uses three classes to receive and return data. Create `Acme.BookStore/Services/Dtos/BookDto.cs`:

```csharp
using Volo.Abp.Application.Dtos;

namespace Acme.BookStore.Services.Dtos;

public class BookDto : EntityDto<Guid>
{
    public string Name { get; set; } = null!;

    public DateOnly PublishDate { get; set; }

    public decimal Price { get; set; }
}
```

Create `Acme.BookStore/Services/Dtos/CreateUpdateBookDto.cs`:

```csharp
using System.ComponentModel.DataAnnotations;
using Acme.BookStore.Entities;

namespace Acme.BookStore.Services.Dtos;

public class CreateUpdateBookDto
{
    [Required]
    [StringLength(Book.MaxNameLength)]
    public string Name { get; set; } = null!;

    public DateOnly PublishDate { get; set; }

    [Range(0, 1_000_000)]
    public decimal Price { get; set; }
}
```

Create `Acme.BookStore/Services/Dtos/GetBooksInput.cs`:

```csharp
using Volo.Abp.Application.Dtos;

namespace Acme.BookStore.Services.Dtos;

public class GetBooksInput : PagedResultRequestDto
{
    public string? Filter { get; set; }
}
```

ABP checks the rules, such as `[Required]`, before it calls the service.

Now create `Acme.BookStore/Services/BookAppService.cs`:

```csharp
using Acme.BookStore.Entities;
using Acme.BookStore.Permissions;
using Acme.BookStore.Services.Dtos;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;

namespace Acme.BookStore.Services;

[Authorize(BookStorePermissions.Books.Default)]
public class BookAppService : BookStoreAppService
{
    private readonly IRepository<Book, Guid> _bookRepository;

    public BookAppService(IRepository<Book, Guid> bookRepository)
    {
        _bookRepository = bookRepository;
    }

    public async Task<PagedResultDto<BookDto>> GetListAsync(GetBooksInput input)
    {
        var books = (await _bookRepository.GetQueryableAsync())
            .WhereIf(!input.Filter.IsNullOrWhiteSpace(), x => x.Name.Contains(input.Filter!));

        var totalCount = await AsyncExecuter.CountAsync(books);
        var items = await AsyncExecuter.ToListAsync(books
            .OrderBy(x => x.Name)
            .ThenBy(x => x.Id)
            .PageBy(input)
            .Select(x => new BookDto
            {
                Id = x.Id,
                Name = x.Name,
                PublishDate = x.PublishDate,
                Price = x.Price
            }));

        return new PagedResultDto<BookDto>(totalCount, items);
    }

    [Authorize(BookStorePermissions.Books.Create)]
    public async Task CreateAsync(CreateUpdateBookDto input)
    {
        var book = new Book(GuidGenerator.Create(), input.Name, input.PublishDate, input.Price);
        await _bookRepository.InsertAsync(book);
    }

    [Authorize(BookStorePermissions.Books.Edit)]
    public async Task UpdateAsync(Guid id, CreateUpdateBookDto input)
    {
        var book = await _bookRepository.GetAsync(id);
        book.SetName(input.Name);
        book.PublishDate = input.PublishDate;
        book.Price = input.Price;
        await _bookRepository.UpdateAsync(book);
    }

    [Authorize(BookStorePermissions.Books.Delete)]
    public async Task DeleteAsync(Guid id)
    {
        await _bookRepository.DeleteAsync(id);
    }
}
```

* `IRepository<Book, Guid>` reads and writes the books. You don't write this class, ABP [provides it](../../framework/architecture/domain-driven-design/repositories.md).
* `GetListAsync` filters, sorts and pages in the database, so it stays fast when there are many books.
* The `[Authorize]` attribute of the class is valid for all methods. The other methods need one more permission.

## Update the Database

Run these in the `Acme.BookStore/Acme.BookStore` folder. If the backend is running, stop it first:

```bash
dotnet ef migrations add Added_Books
dotnet run --migrate-database
```

The first command creates the migration. The second one updates the database and gives the new permissions to the `admin` role.

## Try the API

Start the backend:

```bash
dotnet run
```

ABP exposes the service as an HTTP API, so you don't write a controller. Open the address that the command shows and add `/swagger` to it. The methods are in the `Book` section:

| Method | HTTP API |
| --- | --- |
| `GetListAsync` | `GET /api/app/book` |
| `CreateAsync` | `POST /api/app/book` |
| `UpdateAsync` | `PUT /api/app/book/{id}` |
| `DeleteAsync` | `DELETE /api/app/book/{id}` |

If you call them now, the answer is `401`, because you have not logged in. You will use them from the React page in the next part.
