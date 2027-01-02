```json
//[doc-seo]
{
    "Description": "Add authors to the bookstore: a second entity, a relation between books and authors, a business rule and its message in the React application."
}
```

# Book Store Tutorial with React - Part 4: The Authors

````json
//[doc-nav]
{
  "Previous": {
    "Name": "Part 3: The Tests",
    "Path": "tutorials/book-store-react/part-03"
  }
}
````

In this part, you add the authors and select the author of a book. You also add a business rule: an author who has books can not be deleted.

## The Entities

Create `Acme.BookStore/Entities/Author.cs`:

```csharp
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace Acme.BookStore.Entities;

public class Author : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public const int MaxNameLength = 64;

    public Guid? TenantId { get; private set; }

    public string Name { get; private set; } = null!;

    protected Author()
    {
        // For Entity Framework Core
    }

    public Author(Guid id, string name)
        : base(id)
    {
        SetName(name);
    }

    public void SetName(string name)
    {
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), MaxNameLength);
    }
}
```

Add the author to the properties in `Acme.BookStore/Entities/Book.cs`:

```csharp
public Guid? AuthorId { get; set; }
```

It can be empty, so the books that you have already added stay valid.

In `Acme.BookStore/Data/BookStoreDbContext.cs`, add the `DbSet`:

```csharp
public DbSet<Author> Authors { get; set; }
```

Add the mapping of the author, and the relation, to the end of the `OnModelCreating` method:

```csharp
builder.Entity<Author>(b =>
{
    b.ToTable(DbTablePrefix + "Authors");
    b.ConfigureByConvention();
    b.Property(x => x.Name).IsRequired().HasMaxLength(Author.MaxNameLength);
});

builder.Entity<Book>()
    .HasOne<Author>()
    .WithMany()
    .HasForeignKey(x => x.AuthorId)
    .OnDelete(DeleteBehavior.Restrict);
```

## The Permissions and the Texts

Add the permission names to the class in `Acme.BookStore/Permissions/BookStorePermissions.cs`:

```csharp
public static class Authors
{
    public const string Default = GroupName + ".Authors";
    public const string Create = Default + ".Create";
    public const string Edit = Default + ".Edit";
    public const string Delete = Default + ".Delete";
}
```

Define them in `Acme.BookStore/Permissions/BookStorePermissionDefinitionProvider.cs`, after the book permissions:

```csharp
var authors = group.AddPermission(BookStorePermissions.Authors.Default, L("Permission:Authors"));
authors.AddChild(BookStorePermissions.Authors.Create, L("Permission:Create"));
authors.AddChild(BookStorePermissions.Authors.Edit, L("Permission:Edit"));
authors.AddChild(BookStorePermissions.Authors.Delete, L("Permission:Delete"));
```

Add the texts to `Acme.BookStore/Localization/BookStore/en.json`:

```json
"Permission:Authors": "Authors",
"Authors": "Authors",
"Author": "Author",
"NewAuthor": "New author",
"AuthorDeletionConfirmation": "The author {0} will be deleted.",
"BookStore:AuthorHasBooks": "{name} has books, so this author can not be deleted."
```

The last one is the message of the business rule. Its key is an error code, which you use in the next step.

## The Author Service

Create `Acme.BookStore/Services/Dtos/AuthorDto.cs`:

```csharp
using Volo.Abp.Application.Dtos;

namespace Acme.BookStore.Services.Dtos;

public class AuthorDto : EntityDto<Guid>
{
    public string Name { get; set; } = null!;
}
```

Create `Acme.BookStore/Services/Dtos/CreateUpdateAuthorDto.cs`:

```csharp
using System.ComponentModel.DataAnnotations;
using Acme.BookStore.Entities;

namespace Acme.BookStore.Services.Dtos;

public class CreateUpdateAuthorDto
{
    [Required]
    [StringLength(Author.MaxNameLength)]
    public string Name { get; set; } = null!;
}
```

Create `Acme.BookStore/Services/Dtos/GetAuthorsInput.cs`:

```csharp
using Volo.Abp.Application.Dtos;

namespace Acme.BookStore.Services.Dtos;

public class GetAuthorsInput : PagedResultRequestDto
{
    public string? Filter { get; set; }
}
```

Create `Acme.BookStore/Services/AuthorAppService.cs`:

```csharp
using Acme.BookStore.Entities;
using Acme.BookStore.Permissions;
using Acme.BookStore.Services.Dtos;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;

namespace Acme.BookStore.Services;

[Authorize(BookStorePermissions.Authors.Default)]
public class AuthorAppService : BookStoreAppService
{
    private readonly IRepository<Author, Guid> _authorRepository;
    private readonly IRepository<Book, Guid> _bookRepository;

    public AuthorAppService(IRepository<Author, Guid> authorRepository, IRepository<Book, Guid> bookRepository)
    {
        _authorRepository = authorRepository;
        _bookRepository = bookRepository;
    }

    public async Task<PagedResultDto<AuthorDto>> GetListAsync(GetAuthorsInput input)
    {
        var authors = (await _authorRepository.GetQueryableAsync())
            .WhereIf(!input.Filter.IsNullOrWhiteSpace(), x => x.Name.Contains(input.Filter!));

        var totalCount = await AsyncExecuter.CountAsync(authors);
        var items = await AsyncExecuter.ToListAsync(authors
            .OrderBy(x => x.Name)
            .ThenBy(x => x.Id)
            .PageBy(input)
            .Select(x => new AuthorDto { Id = x.Id, Name = x.Name }));

        return new PagedResultDto<AuthorDto>(totalCount, items);
    }

    [Authorize(BookStorePermissions.Authors.Create)]
    public async Task CreateAsync(CreateUpdateAuthorDto input)
    {
        await _authorRepository.InsertAsync(new Author(GuidGenerator.Create(), input.Name));
    }

    [Authorize(BookStorePermissions.Authors.Edit)]
    public async Task UpdateAsync(Guid id, CreateUpdateAuthorDto input)
    {
        var author = await _authorRepository.GetAsync(id);
        author.SetName(input.Name);
        await _authorRepository.UpdateAsync(author);
    }

    [Authorize(BookStorePermissions.Authors.Delete)]
    public async Task DeleteAsync(Guid id)
    {
        var author = await _authorRepository.GetAsync(id);
        if (await _bookRepository.AnyAsync(x => x.AuthorId == id))
        {
            throw new BusinessException("BookStore:AuthorHasBooks").WithData("name", author.Name);
        }

        await _authorRepository.DeleteAsync(author);
    }
}
```

`BusinessException` stops the operation. ABP finds the text of the error code in the language of the user and sends it to the React application. See [Exception Handling](../../framework/fundamentals/exception-handling.md) for more.

## The Author of a Book

Add the author to the class in `Acme.BookStore/Services/Dtos/BookDto.cs`:

```csharp
public Guid? AuthorId { get; set; }

public string? AuthorName { get; set; }
```

Add it also to `Acme.BookStore/Services/Dtos/CreateUpdateBookDto.cs`:

```csharp
public Guid? AuthorId { get; set; }
```

Replace the content of `Acme.BookStore/Services/BookAppService.cs`:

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
    private readonly IRepository<Author, Guid> _authorRepository;

    public BookAppService(IRepository<Book, Guid> bookRepository, IRepository<Author, Guid> authorRepository)
    {
        _bookRepository = bookRepository;
        _authorRepository = authorRepository;
    }

    public async Task<PagedResultDto<BookDto>> GetListAsync(GetBooksInput input)
    {
        var books = (await _bookRepository.GetQueryableAsync())
            .WhereIf(!input.Filter.IsNullOrWhiteSpace(), x => x.Name.Contains(input.Filter!));
        var authors = await _authorRepository.GetQueryableAsync();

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
                Price = x.Price,
                AuthorId = x.AuthorId,
                AuthorName = authors.Where(a => a.Id == x.AuthorId).Select(a => a.Name).FirstOrDefault()
            }));

        return new PagedResultDto<BookDto>(totalCount, items);
    }

    /* Returns the authors for the book form, also to the users who can not manage the authors. */
    public async Task<ListResultDto<AuthorDto>> GetAuthorLookupAsync()
    {
        var authors = await _authorRepository.GetQueryableAsync();
        return new ListResultDto<AuthorDto>(await AsyncExecuter.ToListAsync(authors
            .OrderBy(x => x.Name)
            .Select(x => new AuthorDto { Id = x.Id, Name = x.Name })));
    }

    [Authorize(BookStorePermissions.Books.Create)]
    public async Task CreateAsync(CreateUpdateBookDto input)
    {
        await CheckAuthorAsync(input.AuthorId);

        var book = new Book(GuidGenerator.Create(), input.Name, input.PublishDate, input.Price)
        {
            AuthorId = input.AuthorId
        };
        await _bookRepository.InsertAsync(book);
    }

    [Authorize(BookStorePermissions.Books.Edit)]
    public async Task UpdateAsync(Guid id, CreateUpdateBookDto input)
    {
        await CheckAuthorAsync(input.AuthorId);

        var book = await _bookRepository.GetAsync(id);
        book.SetName(input.Name);
        book.PublishDate = input.PublishDate;
        book.Price = input.Price;
        book.AuthorId = input.AuthorId;
        await _bookRepository.UpdateAsync(book);
    }

    [Authorize(BookStorePermissions.Books.Delete)]
    public async Task DeleteAsync(Guid id)
    {
        await _bookRepository.DeleteAsync(id);
    }

    /* Fails if there is no such author, or if the author belongs to another tenant. */
    private async Task CheckAuthorAsync(Guid? authorId)
    {
        if (authorId != null)
        {
            await _authorRepository.GetAsync(authorId.Value);
        }
    }
}
```

`GetListAsync` reads the books and the names of their authors in a single query.

Stop the backend and update the database in the `Acme.BookStore/Acme.BookStore` folder:

```bash
dotnet ef migrations add Added_Authors
dotnet run --migrate-database
```

## The Author Page

The author page is like the book page. Create `react/src/pages/authors/author.ts`:

```ts
export const authorsUrl = '/api/app/author'

export interface Author {
  id: string
  name: string
}
```

Create `react/src/pages/authors/author-dialog.tsx`:

```tsx
import { useForm } from 'react-hook-form'
import { Field } from '@/components/field'
import { FormDialog } from '@/components/form-dialog'
import { api } from '@/lib/api'
import { L } from '@/lib/localization'
import { useSave } from '@/lib/use-save'
import { authorsUrl, type Author } from './author'

type AuthorForm = Omit<Author, 'id'>

interface AuthorDialogProps {
  /** The author to edit. Empty for a new author. */
  author?: Author
  onClose: () => void
}

export function AuthorDialog({ author, onClose }: AuthorDialogProps) {
  const { register, handleSubmit } = useForm<AuthorForm>({ defaultValues: author })

  const save = useSave({
    url: authorsUrl,
    save: (form: AuthorForm) =>
      author ? api.put(`${authorsUrl}/${author.id}`, form) : api.post(authorsUrl, form),
    onSaved: onClose,
  })

  return (
    <FormDialog
      title={author ? L('AbpUi::Edit') : L('NewAuthor')}
      isSaving={save.isPending}
      onSubmit={handleSubmit((form) => save.mutate(form))}
      onClose={onClose}
    >
      <Field label={L('Name')} required maxLength={64} {...register('name')} />
    </FormDialog>
  )
}
```

Create `react/src/pages/authors/authors.tsx`:

```tsx
import { Plus } from 'lucide-react'
import { useState } from 'react'
import { DeleteDialog } from '@/components/delete-dialog'
import { Page } from '@/components/page'
import { PagedTable } from '@/components/paged-table'
import { Button } from '@/components/ui/button'
import { isGranted } from '@/lib/config'
import { L } from '@/lib/localization'
import { authorsUrl, type Author } from './author'
import { AuthorDialog } from './author-dialog'

type Dialog = { type: 'create' } | { type: 'edit' | 'delete'; author: Author }

export function AuthorsPage() {
  const [dialog, setDialog] = useState<Dialog>()
  const close = () => setDialog(undefined)

  return (
    <Page
      title={L('Authors')}
      actions={
        isGranted('BookStore.Authors.Create') && (
          <Button onClick={() => setDialog({ type: 'create' })}>
            <Plus />
            {L('NewAuthor')}
          </Button>
        )
      }
    >
      <PagedTable<Author>
        url={authorsUrl}
        columns={[{ header: L('Name'), cell: (author) => author.name }]}
        actions={[
          {
            text: L('AbpUi::Edit'),
            isVisible: () => isGranted('BookStore.Authors.Edit'),
            onSelect: (author) => setDialog({ type: 'edit', author }),
          },
          {
            text: L('AbpUi::Delete'),
            isVisible: () => isGranted('BookStore.Authors.Delete'),
            onSelect: (author) => setDialog({ type: 'delete', author }),
          },
        ]}
      />

      {dialog?.type === 'create' && <AuthorDialog onClose={close} />}
      {dialog?.type === 'edit' && <AuthorDialog author={dialog.author} onClose={close} />}
      {dialog?.type === 'delete' && (
        <DeleteDialog
          url={authorsUrl}
          id={dialog.author.id}
          message={L('AuthorDeletionConfirmation', dialog.author.name)}
          onClose={close}
        />
      )}
    </Page>
  )
}
```

In `react/src/router.tsx`, import the page and add its route:

```tsx
import { AuthorsPage } from './pages/authors/authors'
```

```tsx
const authors = createRoute({
  getParentRoute: () => app,
  path: '/authors',
  component: AuthorsPage,
  beforeLoad: requirePermission('BookStore.Authors'),
})
```

Add `authors` to the list at the end of the file:

```tsx
app.addChildren([home, forbidden, profile, users, roles, tenants, settings, books, authors]),
```

In `react/src/components/menu.ts`, import the `PenLine` icon and add the menu item after the books:

```ts
{ text: 'Authors', to: '/authors', icon: PenLine, permission: 'BookStore.Authors' },
```

## Selecting the Author

Add the author to the `Book` interface in `react/src/pages/books/book.ts`:

```ts
authorId: string | null
authorName: string | null
```

Show the author in the list. Add this column after the name in `react/src/pages/books/books.tsx`:

```tsx
{ header: L('Author'), cell: (book) => book.authorName },
```

Replace the content of `react/src/pages/books/book-dialog.tsx`:

```tsx
import { useQuery } from '@tanstack/react-query'
import { useId } from 'react'
import { useForm } from 'react-hook-form'
import { Field } from '@/components/field'
import { FormDialog } from '@/components/form-dialog'
import { Select } from '@/components/ui/input'
import { api, type ListResult } from '@/lib/api'
import { L } from '@/lib/localization'
import { useSave } from '@/lib/use-save'
import type { Author } from '../authors/author'
import { booksUrl, type Book } from './book'

type BookForm = Omit<Book, 'id' | 'authorName'>

interface BookDialogProps {
  /** The book to edit. Empty for a new book. */
  book?: Book
  onClose: () => void
}

export function BookDialog({ book, onClose }: BookDialogProps) {
  const authorFieldId = useId()
  const { register, handleSubmit } = useForm<BookForm>({ defaultValues: book })

  const authorsUrl = `${booksUrl}/author-lookup`
  const authors = useQuery({
    queryKey: [authorsUrl],
    queryFn: () => api.get<ListResult<Author>>(authorsUrl),
  })

  const save = useSave({
    url: booksUrl,
    save: (form: BookForm) => {
      const input = { ...form, authorId: form.authorId || null }
      return book ? api.put(`${booksUrl}/${book.id}`, input) : api.post(booksUrl, input)
    },
    onSaved: onClose,
  })

  // The form opens when the authors are ready, so the author of the book is selected.
  if (!authors.data) {
    return null
  }

  return (
    <FormDialog
      title={book ? L('AbpUi::Edit') : L('NewBook')}
      isSaving={save.isPending}
      onSubmit={handleSubmit((form) => save.mutate(form))}
      onClose={onClose}
    >
      <Field label={L('Name')} required maxLength={128} {...register('name')} />
      <div className="grid gap-1.5">
        <label htmlFor={authorFieldId} className="text-sm font-medium">
          {L('Author')}
        </label>
        <Select id={authorFieldId} {...register('authorId')}>
          <option value="">-</option>
          {authors.data.items.map((author) => (
            <option key={author.id} value={author.id}>
              {author.name}
            </option>
          ))}
        </Select>
      </div>
      <Field label={L('PublishDate')} type="date" required {...register('publishDate')} />
      <Field
        label={L('Price')}
        type="number"
        step="0.01"
        min="0"
        required
        {...register('price', { valueAsNumber: true })}
      />
    </FormDialog>
  )
}
```

![Selecting the author of a book](images/new-book.png)

## The Test of the Rule

Create `Acme.BookStore.Tests/AuthorTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using Acme.BookStore.Services.Dtos;
using Shouldly;
using Volo.Abp.Application.Dtos;
using Xunit;

namespace Acme.BookStore;

public class AuthorTests : BookStoreTestBase
{
    private const string Url = "/api/app/author";

    [Fact]
    public async Task Should_Delete_An_Author_Only_Without_Books()
    {
        await LoginAsync();
        await Client.PostAsJsonAsync(Url, new CreateUpdateAuthorDto { Name = "George Orwell" });
        await Client.PostAsJsonAsync(Url, new CreateUpdateAuthorDto { Name = "Frank Herbert" });
        var authors = (await Client.GetFromJsonAsync<PagedResultDto<AuthorDto>>(Url))!.Items;
        var orwell = authors.Single(x => x.Name == "George Orwell");
        var herbert = authors.Single(x => x.Name == "Frank Herbert");

        var book = new CreateUpdateBookDto
        {
            Name = "1984",
            PublishDate = new DateOnly(1949, 6, 8),
            Price = 20,
            AuthorId = orwell.Id
        };
        (await Client.PostAsJsonAsync("/api/app/book", book)).IsSuccessStatusCode.ShouldBeTrue();

        var orwellResponse = await Client.DeleteAsync($"{Url}/{orwell.Id}");
        var herbertResponse = await Client.DeleteAsync($"{Url}/{herbert.Id}");

        orwellResponse.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await orwellResponse.Content.ReadAsStringAsync()).ShouldContain("George Orwell has books");
        herbertResponse.IsSuccessStatusCode.ShouldBeTrue();
    }
}
```

Run `dotnet test` in the solution folder, then `npm run build` and `npm run lint` in the `react` folder.

## Try It

Start the backend and the React application again. Add an author, select the author in a book, then try to delete the author. The message of your business rule appears in the page, and you have not written any code for it in React.

![The message of the business rule](images/author-has-books.png)

## What Is Next

You have built an application with two related entities, permissions, validation, a business rule and tests. To continue:

* Use the same steps to add a feature of your own, or [describe it to your coding agent](../../get-started/index.md#start-with-a-coding-agent).
* Learn more about the page components in [React UI](../../framework/ui/react/index.md).
* [Publish the application](../../solution-templates/react-application/index.md#publishing).
