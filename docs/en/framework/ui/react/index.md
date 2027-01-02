```json
//[doc-seo]
{
    "Description": "Develop the React application of an ABP solution: add a page, call the backend, check permissions, localize texts, change the theme and write tests."
}
```

# React UI

This document explains how to develop the React application that the free [`app-react` template](../../../solution-templates/react-application/index.md) creates. All of its code is in your solution and it has no ABP package for React, so you can change every part of it.

> The `--modern` templates have a different React application and an Admin Console. They need an ABP license and are explained in [React UI of the Modern Templates](./modern-templates.md).

## Libraries

| Library | Purpose |
| --- | --- |
| [Vite](https://vite.dev/) | Development server and build |
| [TanStack Router](https://tanstack.com/router) | Pages and their addresses |
| [TanStack Query](https://tanstack.com/query) | Loading and changing data |
| [React Hook Form](https://react-hook-form.com/) | Forms |
| [Tailwind CSS](https://tailwindcss.com/) and [shadcn/ui](https://ui.shadcn.com/) | Styles and components |
| [Vitest](https://vitest.dev/) | Tests |

## Structure

```text
react/src/
├── components/       Components that the pages share, and the menu
│   └── ui/           Buttons, dialogs, inputs and the other shadcn/ui components
├── lib/              Backend calls, user, permissions and texts
├── pages/            One folder for each page
├── index.css         Theme colors
└── router.tsx        Addresses of the pages
```

## Adding a Page

The following example adds a page that lists, creates, edits and deletes products. It uses a `ProductAppService` [application service](../../architecture/domain-driven-design/application-services.md) with the `GetListAsync`, `CreateAsync`, `UpdateAsync` and `DeleteAsync` methods, which ABP exposes at `/api/app/product`.

### 1. Define the Data

Create a `products` folder in `src/pages` and add the `product.ts` file:

```ts
export const productsUrl = '/api/app/product'

export interface Product {
  id: string
  name: string
  price: number
}
```

### 2. Create the Page

Add `products.tsx` to the same folder:

```tsx
import { Plus } from 'lucide-react'
import { useState } from 'react'
import { DeleteDialog } from '@/components/delete-dialog'
import { Page } from '@/components/page'
import { PagedTable } from '@/components/paged-table'
import { Button } from '@/components/ui/button'
import { isGranted } from '@/lib/config'
import { L } from '@/lib/localization'
import { productsUrl, type Product } from './product'
import { ProductDialog } from './product-dialog'

type Dialog = { type: 'create' } | { type: 'edit' | 'delete'; product: Product }

export function ProductsPage() {
  const [dialog, setDialog] = useState<Dialog>()
  const close = () => setDialog(undefined)

  return (
    <Page
      title={L('Products')}
      actions={
        isGranted('BookStore.Products.Create') && (
          <Button onClick={() => setDialog({ type: 'create' })}>
            <Plus />
            {L('NewProduct')}
          </Button>
        )
      }
    >
      <PagedTable<Product>
        url={productsUrl}
        columns={[
          { header: L('ProductName'), cell: (product) => product.name },
          { header: L('Price'), cell: (product) => product.price },
        ]}
        actions={[
          {
            text: L('AbpUi::Edit'),
            isVisible: () => isGranted('BookStore.Products.Edit'),
            onSelect: (product) => setDialog({ type: 'edit', product }),
          },
          {
            text: L('AbpUi::Delete'),
            isVisible: () => isGranted('BookStore.Products.Delete'),
            onSelect: (product) => setDialog({ type: 'delete', product }),
          },
        ]}
      />

      {dialog?.type === 'create' && <ProductDialog onClose={close} />}
      {dialog?.type === 'edit' && <ProductDialog product={dialog.product} onClose={close} />}
      {dialog?.type === 'delete' && (
        <DeleteDialog
          url={productsUrl}
          id={dialog.product.id}
          message={L('ProductDeletionConfirmation', dialog.product.name)}
          onClose={close}
        />
      )}
    </Page>
  )
}
```

`PagedTable` sends `filter`, `skipCount` and `maxResultCount` to the address and expects `items` and `totalCount`. These are the names in ABP's `PagedResultRequestDto` and `PagedResultDto` classes. Add the `Filter` property to your input class and use it in the query, so the search box works.

### 3. Create the Form

Add `product-dialog.tsx`:

```tsx
import { useForm } from 'react-hook-form'
import { Field } from '@/components/field'
import { FormDialog } from '@/components/form-dialog'
import { api } from '@/lib/api'
import { L } from '@/lib/localization'
import { useSave } from '@/lib/use-save'
import { productsUrl, type Product } from './product'

type ProductForm = Omit<Product, 'id'>

interface ProductDialogProps {
  /** The product to edit. Empty for a new product. */
  product?: Product
  onClose: () => void
}

export function ProductDialog({ product, onClose }: ProductDialogProps) {
  const { register, handleSubmit } = useForm<ProductForm>({ defaultValues: product })

  const save = useSave({
    url: productsUrl,
    save: (form: ProductForm) =>
      product ? api.put(`${productsUrl}/${product.id}`, form) : api.post(productsUrl, form),
    onSaved: onClose,
  })

  return (
    <FormDialog
      title={product ? L('AbpUi::Edit') : L('NewProduct')}
      isSaving={save.isPending}
      onSubmit={handleSubmit((form) => save.mutate(form))}
      onClose={onClose}
    >
      <Field label={L('ProductName')} required maxLength={128} {...register('name')} />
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

`useSave` saves the form, shows a message and loads the list again. If the backend refuses the data, its message is shown to the user.

### 4. Add the Address and the Menu Item

Define the route in `src/router.tsx`:

```tsx
const products = createRoute({
  getParentRoute: () => app,
  path: '/products',
  component: ProductsPage,
  beforeLoad: requirePermission('BookStore.Products'),
})
```

Then add `products` to the `app.addChildren([...])` list at the end of the same file. The routes under `app` need a login. Use `root` as the parent for a page that is open to everyone.

Add the menu item to `src/components/menu.ts`. Import its icon from [`lucide-react`](https://lucide.dev/icons/):

```ts
{ text: 'Products', to: '/products', icon: Package, permission: 'BookStore.Products' },
```

### 5. Add the Texts

The page uses `Products`, `NewProduct`, `ProductName`, `Price` and `ProductDeletionConfirmation`. Add them to every language file in the `Localization/BookStore` folder of the backend, for example to `en.json`:

```json
"Products": "Products",
"NewProduct": "New product",
"ProductName": "Name",
"Price": "Price",
"ProductDeletionConfirmation": "The product {0} will be deleted."
```

## Calling the Backend

Use `api` of `src/lib/api.ts` in `useQuery` to load data:

```tsx
const product = useQuery({
  queryKey: [productsUrl, id],
  queryFn: () => api.get<Product>(`${productsUrl}/${id}`),
})
```

Use it in `useMutation` to change data:

```tsx
const queryClient = useQueryClient()
const remove = useMutation({
  mutationFn: (id: string) => api.delete(`${productsUrl}/${id}`),
  onSuccess: () => queryClient.invalidateQueries({ queryKey: [productsUrl] }),
})
```

`api` has the `get`, `post`, `put` and `delete` functions. It adds the anti-forgery token, and the login cookie is sent by the browser.

You don't need to handle errors in the pages. When a call fails, its message is shown to the user. When the session has ended, the login page opens.

The Swagger UI of the backend, at `/swagger`, lists the addresses and the data of all APIs.

## User, Permissions and Settings

The application loads this information once, before the first page is shown. Import it from `src/lib/config.ts`:

```tsx
import { config, isGranted, isSettingEnabled } from '@/lib/config'

const userName = config.currentUser.userName
const tenantName = config.currentTenant.name
const canCreate = isGranted('BookStore.Products.Create')
const canRegister = isSettingEnabled('Abp.Account.IsSelfRegistrationEnabled')
```

Call `reload()` of `src/lib/session.ts` after a change that affects this information.

> `isGranted` only hides what the user can not use. The backend has to check the same permission, for example with the `[Authorize]` attribute. See [Authorization](../../fundamentals/authorization/index.md).

## Localization

Use the `L` function for every text that the user sees:

```tsx
L('Products')
L('AbpUi::Save')
L('ProductDeletionConfirmation', product.name)
```

* A key without a prefix is a text of your application. It comes from the JSON files of the backend, so both sides use the same texts.
* `Resource::Key` is a text of an ABP module.
* The other arguments replace `{0}`, `{1}` and so on.

See [Localization](../../fundamentals/localization.md) for the backend side.

## Theme and Components

The colors are CSS variables in `src/index.css`. The values under `:root` are for the light theme, the ones under `.dark` for the dark theme. For example, change `--primary` in both to change the color of the buttons.

The layout is in `src/components/layout.tsx`.

The components in `src/components/ui` belong to your application too. You can change them, or add new ones with the shadcn/ui tool in the `react` folder:

```bash
npx shadcn@latest add tabs
```

## The Pages of the ABP Modules

The login, profile, user, role, tenant and settings pages are in `src/pages` like your own pages. You can add a column to the users, remove a field or design the login page again.

These pages are not updated when you update the ABP packages, because they are your code. The `tenants` folder is a small example to start from.

## Testing

Write the tests next to the code, in files that end with `.test.ts`, and run them with `npm run test`:

```ts
import { expect, test } from 'vitest'
import { toQueryString } from './api'

test('leaves out the empty values', () => {
  expect(toQueryString({ filter: '', skipCount: 20 })).toBe('?skipCount=20')
})
```

The tests run without a browser. To test components, add [jsdom](https://vitest.dev/guide/environment) and [React Testing Library](https://testing-library.com/react).

Permissions, validation and business rules are in the backend, so test them with the [backend tests](../../../testing/overall.md) of the solution.

## See Also

* [Book Store Tutorial with React](../../../tutorials/book-store-react/index.md)
* [React Application Template](../../../solution-templates/react-application/index.md)
* [React UI of the Modern Templates](./modern-templates.md)
