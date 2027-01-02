```json
//[doc-seo]
{
    "Description": "Build a small bookstore application with ABP and React in four short parts: the backend, the book page, the tests and the authors."
}
```

# Book Store Tutorial with React

````json
//[doc-nav]
{
  "Next": {
    "Name": "Part 1: The Backend",
    "Path": "tutorials/book-store-react/part-01"
  }
}
````

In this tutorial, you build a small application to manage books and their authors. It uses the free [React application template](../../solution-templates/react-application/index.md) and has four parts:

* **[Part 1: The Backend](part-01.md)**: the book entity, the database, the permissions and the HTTP API.
* **[Part 2: The Book Page](part-02.md)**: a React page to list, create, edit and delete books.
* **[Part 3: The Tests](part-03.md)**: tests for the permissions, the validation and the tenants.
* **[Part 4: The Authors](part-04.md)**: a second entity, a relation and a business rule.

![The book page](images/books.png)

## Create the Solution

Install the tools in the [Get Started](../../get-started/index.md#start-with-the-abp-cli) document, then create the solution:

```bash
abp new Acme.BookStore -t app-react -csf
```

Open the new `Acme.BookStore` folder in your editor. The file paths in this tutorial start from this folder.

## Working with a Coding Agent

Your [coding agent](../../get-started/index.md#start-with-a-coding-agent) can write all of this code. For example, this request covers the first three parts:

> Add books with a name, publish date and price, and a page to manage them. Write the tests too.

The tutorial is still useful with an agent: it shows how the parts of an ABP application fit together, so you can review what the agent writes.
