```json
//[doc-seo]
{
    "Description": "Create a React page that lists, creates, edits and deletes books with the API of the ABP backend."
}
```

# Book Store Tutorial with React - Part 2: The Book Page

````json
//[doc-nav]
{
  "Previous": {
    "Name": "Part 1: The Backend",
    "Path": "tutorials/book-store-react/part-01"
  },
  "Next": {
    "Name": "Part 3: The Tests",
    "Path": "tutorials/book-store-react/part-03"
  }
}
````

In this part, you create a page to list, create, edit and delete the books.

## The Data

Create `react/src/pages/books/book.ts`:

```ts
export const booksUrl = '/api/app/book'

export interface Book {
  id: string
  name: string
  publishDate: string
  price: number
}
```

## The Form

Create `react/src/pages/books/book-dialog.tsx`. The same form creates and edits a book:

```tsx
import { useForm } from 'react-hook-form'
import { Field } from '@/components/field'
import { FormDialog } from '@/components/form-dialog'
import { api } from '@/lib/api'
import { L } from '@/lib/localization'
import { useSave } from '@/lib/use-save'
import { booksUrl, type Book } from './book'

type BookForm = Omit<Book, 'id'>

interface BookDialogProps {
  /** The book to edit. Empty for a new book. */
  book?: Book
  onClose: () => void
}

export function BookDialog({ book, onClose }: BookDialogProps) {
  const { register, handleSubmit } = useForm<BookForm>({ defaultValues: book })

  const save = useSave({
    url: booksUrl,
    save: (form: BookForm) => (book ? api.put(`${booksUrl}/${book.id}`, form) : api.post(booksUrl, form)),
    onSaved: onClose,
  })

  return (
    <FormDialog
      title={book ? L('AbpUi::Edit') : L('NewBook')}
      isSaving={save.isPending}
      onSubmit={handleSubmit((form) => save.mutate(form))}
      onClose={onClose}
    >
      <Field label={L('Name')} required maxLength={128} {...register('name')} />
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

`useSave` calls the backend, shows a message and loads the list again. If the backend refuses the data, its message is shown to the user.

## The Page

Create `react/src/pages/books/books.tsx`:

```tsx
import { Plus } from 'lucide-react'
import { useState } from 'react'
import { DeleteDialog } from '@/components/delete-dialog'
import { Page } from '@/components/page'
import { PagedTable } from '@/components/paged-table'
import { Button } from '@/components/ui/button'
import { config, isGranted } from '@/lib/config'
import { L } from '@/lib/localization'
import { booksUrl, type Book } from './book'
import { BookDialog } from './book-dialog'

type Dialog = { type: 'create' } | { type: 'edit' | 'delete'; book: Book }

export function BooksPage() {
  const [dialog, setDialog] = useState<Dialog>()
  const close = () => setDialog(undefined)

  return (
    <Page
      title={L('Books')}
      actions={
        isGranted('BookStore.Books.Create') && (
          <Button onClick={() => setDialog({ type: 'create' })}>
            <Plus />
            {L('NewBook')}
          </Button>
        )
      }
    >
      <PagedTable<Book>
        url={booksUrl}
        columns={[
          { header: L('Name'), cell: (book) => book.name },
          { header: L('PublishDate'), cell: (book) => formatDate(book.publishDate) },
          { header: L('Price'), cell: (book) => book.price.toFixed(2) },
        ]}
        actions={[
          {
            text: L('AbpUi::Edit'),
            isVisible: () => isGranted('BookStore.Books.Edit'),
            onSelect: (book) => setDialog({ type: 'edit', book }),
          },
          {
            text: L('AbpUi::Delete'),
            isVisible: () => isGranted('BookStore.Books.Delete'),
            onSelect: (book) => setDialog({ type: 'delete', book }),
          },
        ]}
      />

      {dialog?.type === 'create' && <BookDialog onClose={close} />}
      {dialog?.type === 'edit' && <BookDialog book={dialog.book} onClose={close} />}
      {dialog?.type === 'delete' && (
        <DeleteDialog
          url={booksUrl}
          id={dialog.book.id}
          message={L('BookDeletionConfirmation', dialog.book.name)}
          onClose={close}
        />
      )}
    </Page>
  )
}

function formatDate(date: string) {
  return new Date(`${date}T00:00`).toLocaleDateString(config.localization.currentCulture.name)
}
```

* `PagedTable` loads the books from the address and adds the search box and the page buttons. It sends the `filter`, `skipCount` and `maxResultCount` values that `GetBooksInput` receives.
* `isGranted` hides the buttons that the user is not allowed to use. The backend checks the same permissions again.

## The Address and the Menu

In `react/src/router.tsx`, import the page and add a route next to the other routes:

```tsx
import { BooksPage } from './pages/books/books'
```

```tsx
const books = createRoute({
  getParentRoute: () => app,
  path: '/books',
  component: BooksPage,
  beforeLoad: requirePermission('BookStore.Books'),
})
```

Then add `books` to the list at the end of the file:

```tsx
app.addChildren([home, forbidden, profile, users, roles, tenants, settings, books]),
```

In `react/src/components/menu.ts`, add `BookOpen` to the icons that are imported from `lucide-react`. Then add the menu item after the home page:

```ts
{ text: 'Books', to: '/books', icon: BookOpen, permission: 'BookStore.Books' },
```

## Run the Application

Start the backend with `dotnet run` if it is not running. Then run this in the `react` folder:

```bash
npm run dev
```

Open <http://localhost:5173> and log in as `admin`. The password is in `Acme.BookStore/Data/BookStoreDbMigrationService.cs`. Open *Books* in the menu, then add a few books, edit one and delete one.

Before you continue, check the code:

```bash
npm run build
npm run lint
```
