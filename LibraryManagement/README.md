# Lab 5 – Library Management System (Blazor Web App, .NET 10)

## Running it on a Mac

1. Install the **.NET 10 SDK** from https://dotnet.microsoft.com/download (choose macOS, Arm64 for Apple Silicon or x64 for Intel). Check it with `dotnet --version` (should print 10.x).
2. Open Terminal in this folder (the one containing `LibraryManagement.csproj`) and run:

   ```bash
   dotnet run
   ```

3. Open the URL it prints (http://localhost:5093). Press `Ctrl+C` in Terminal to stop the server.

You can also open the folder in VS Code (with the C# Dev Kit extension) or JetBrains Rider.

> Changes to books and users are written to `Data/Books.csv` and `Data/Users.csv` in this folder.
> Borrowing records are kept in memory and are cleared when the server stops (allowed by the lab).

---

## Part 1 – Starter Code Analysis

### Data structures in the console app

| Field | Type | Purpose |
|---|---|---|
| `books` | `List<Book>` | The catalogue of books loaded from `Books.csv` (Id, Title, Author, ISBN). In the console app a borrowed book is **removed** from this list and added back when returned. |
| `users` | `List<User>` | Library members loaded from `Users.csv` (Id, Name, Email). |
| `borrowedBooks` | `Dictionary<User, List<Book>>` | Maps each user to the books they currently have checked out. In-memory only. |

### Reading data – `ReadBooks()` / `ReadUsers()`
Each method reads `./Data/*.csv` line by line with `File.ReadLines`, splits every line on `,`, checks the field count (4 for books, 3 for users), parses the Id with `int.Parse`, trims the text fields, and adds an object to the list. Errors are caught and printed.

*Problem found:* `Books.csv` contains quoted titles with commas, e.g. `"Slumber Party Massacre, The"`. `Split(',')` breaks these into extra fields, so the title becomes `"Slumber Party Massacre` and the author becomes `The"` and the ISBN column gets the author's name. The Blazor version uses a quote-aware CSV parser and writer.

### Managing records – `ManageBooks()` / `ManageUsers()`
Each shows a sub-menu (Add, Edit, Delete, List, Back) in a `do…while` loop:
- **Add** – prompts for each field; the new Id is `Max(Id) + 1` (or 1 if empty).
- **Edit** – lists records, asks for an Id, then prompts for each field; a blank answer keeps the current value.
- **Delete** – lists records, asks for an Id, removes the record if found.
- **List** – prints every record (`ListBooks` groups by Id to show "available copies").

*Problem found:* none of these changes are saved back to the CSV files, so all edits are lost when the program exits.

### Borrowing / returning – `BorrowBook()` / `ReturnBook()`
- **Borrow** – lists books, asks for a book Id, lists users, asks for a user Id, creates the user's list in `borrowedBooks` if needed, adds the book to it, and removes the book from `books`.
- **Return** – lists borrowed books, asks for a user Id, shows that user's borrowed books numbered 1..n, asks which one, removes it from the user's list and adds it back to `books`.
- **List Borrowed Books** – prints each user in `borrowedBooks` with their books.

### Console I/O
All input comes from `Console.ReadLine()` with `int.TryParse` for validation; output and error messages ("Book not found!", "Invalid input!") are written with `Console.WriteLine`. Navigation is a numbered text menu.

### Core functionality the Blazor app must replicate
1. Load books and users from CSV at startup.
2. Book management: add, edit, list, delete.
3. User management: add, edit, list, delete.
4. Borrow a book: choose a user and an available book; record it in `borrowedBooks`.
5. Return books: list borrowed books by user and pick which to return.
6. List all borrowed books grouped by user.
7. Input validation and success/error feedback.
8. **New requirement:** persist book/user changes to the CSV files.

---

## Part 2 – How the Blazor app maps to the requirements

| Requirement | Where |
|---|---|
| .NET 10 Blazor Web App | `LibraryManagement.csproj` (`net10.0`), Interactive Server render mode |
| `LibraryService` in a `Services` folder | `Services/LibraryService.cs` |
| `ReadBooks()` / `ReadUsers()` populate `List<Book>` / `List<User>` | `LibraryService` constructor calls both |
| `AddBook` / `EditBook` / `DeleteBook` update the list, then write `Books.csv` | `LibraryService` |
| `AddUser` / `EditUser` / `DeleteUser` update the list, then write `Users.csv` | `LibraryService` |
| Service registered in `Program.cs` | `builder.Services.AddSingleton<LibraryService>();` |
| Service injected into components | `@inject LibraryService Library` in every page |
| Book management component | `Components/Pages/Books.razor` (`/books`) |
| User management component | `Components/Pages/Users.razor` (`/users`) |
| Borrow form updating `borrowedBooks` | `Components/Pages/Borrow.razor` (`/borrow`) |
| Return: borrowed books listed by user, select books to return | `Components/Pages/Return.razor` (`/return`) |
| Models | `Models/Book.cs`, `Models/User.cs` (with validation attributes) |
| Shared UI pieces | `Components/Shared/Pager.razor`, `Components/Shared/StatusMessage.razor` |

### Design decisions
- **Singleton service** – one shared copy of the data for the whole app, so the in-memory `borrowedBooks` dictionary survives page navigation and is shared across browser tabs until the server stops.
- **Borrowed books stay in the `books` list** and are marked unavailable instead of being removed (unlike the console app). Otherwise, saving `Books.csv` while a book was checked out would permanently delete that book from the file.
- **Safety rules** – a borrowed book can't be deleted or borrowed twice, and a user with borrowed books can't be deleted.
- **Edits work on a copy** (`Clone()`), so pressing Cancel doesn't change the stored record.
- **Safe CSV writes** – data is written to a temporary file and then swapped in, and fields containing commas or quotes are quoted.
- **Validation** – `EditForm` + `DataAnnotationsValidator` (required fields, email format, a user and book must be selected).
- **Search and paging** on the book and user lists, since there are 1,000 books.
- **Live updates** – the service raises an `OnChange` event; pages subscribe (and unsubscribe in `Dispose`) so other open tabs refresh.
