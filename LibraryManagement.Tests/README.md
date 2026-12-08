# Lab 6 – Unit Tests for LibraryService

80 MSTest unit tests covering `Services/LibraryService.cs` from the Lab 5 Blazor app.

## Running the tests (Mac)

From the folder that contains `LibraryManagement.slnx`:

```bash
dotnet test
```

The first run downloads MSTest from NuGet automatically. In VS Code (C# Dev Kit) or Rider you can also run the tests from the Test Explorer, which also has a "Run with Coverage" option.

## How the tests are organised

| File | What it tests |
|---|---|
| `ReadDataTests.cs` | `ReadBooks()`, `ReadUsers()`, `GetBooks()`, `GetBook()`, `GetUser()` |
| `BookCrudTests.cs` | `AddBook()`, `EditBook()`, `DeleteBook()` |
| `UserCrudTests.cs` | `AddUser()`, `EditUser()`, `DeleteUser()` |
| `BorrowReturnTests.cs` | `BorrowBook()`, `ReturnBook()`, `IsBorrowed()`, `GetAvailableBooks()`, `GetBorrower()`, `GetBorrowedBooks()` |
| `TestHelpers.cs` | Shared setup: a fake `IWebHostEnvironment` and a base class that gives every test its own temporary `Data` folder |

Every test follows the **3 A's**, marked with comments:
- **Arrange** – write a small, known CSV to a temp folder and create the service (plus any extra setup, e.g. borrowing a book first).
- **Act** – call the one method being tested.
- **Assert** – check the result: the in-memory list, the CSV file on disk, the exception thrown, etc.

The tests never touch the real `Data/Books.csv` / `Data/Users.csv`. Each test's temp folder is deleted in `[TestCleanup]`, so tests are independent and can run in parallel. Many tests also create a **second** service over the same folder (`ReloadFromDisk()`) to prove data was really written to the file, not just kept in memory.

## Path coverage

Each branch (path) through each method has at least one test.

| Method | Path | Test(s) |
|---|---|---|
| `ReadBooks()` | File missing → empty list | `ReadBooks_MissingFile_ReturnsEmptyListWithoutThrowing` |
| | Empty file | `ReadBooks_EmptyFile_ReturnsEmptyList` |
| | Blank line → skipped | `ReadBooks_BlankLines_AreSkipped` |
| | Fewer than 4 fields → skipped | `ReadBooks_RowWithTooFewFields_IsSkipped` |
| | Non-numeric Id (e.g. header row) → skipped | `ReadBooks_NonNumericId_RowIsSkipped` |
| | Valid row → added (plain / quoted comma / escaped quotes / extra spaces) | `ReadBooks_ValidFile_…`, `ReadBooks_QuotedTitleContainingComma_…`, `ReadBooks_EscapedDoubleQuotes_…`, `ReadBooks_FieldsWithExtraSpaces_…` |
| | Called again → list replaced, not duplicated | `ReadBooks_CalledAgain_ReloadsWithoutDuplicating` |
| `ReadUsers()` | File missing / malformed rows / valid / reload | `ReadUsers_*` (4 tests) |
| `AddBook()` | Empty list → Id 1 (and file created) | `AddBook_EmptyLibrary_AssignsIdOne` |
| | Non-empty list → max Id + 1 (incl. gaps) | `AddBook_ValidBook_AssignsNextId…`, `AddBook_IdsWithGaps_UsesMaxPlusOne` |
| | Saved to CSV; comma/quote/newline escaping | `AddBook_ValidBook_IsWrittenToCsv`, `AddBook_TitleWithCommaAndQuotes_…`, `AddBook_TitleWithNewLine_…` |
| | Caller's Id ignored; input trimmed; stored copy independent | `AddBook_IdSuppliedByCaller_IsIgnored`, `AddBook_WhitespaceAroundFields_IsTrimmed`, `AddBook_ReturnedObject_…` |
| `EditBook()` | Id not found → exception, file unchanged | `EditBook_UnknownId_ThrowsAndChangesNothing`, `EditBook_UnknownId_DoesNotRaiseOnChange` |
| | Found → fields updated and saved | `EditBook_ExistingBook_UpdatesAllFields`, `EditBook_ExistingBook_IsWrittenToCsv`, `EditBook_OnlyTargetBookChanges`, `EditBook_WhitespaceAroundFields_IsTrimmed` |
| | Found while borrowed → loan sees the change | `EditBook_BorrowedBook_ChangeShowsInBorrowedList` |
| `DeleteBook()` | Id not found → exception | `DeleteBook_UnknownId_…`, `DeleteBook_SameBookTwice_…` |
| | Book is borrowed → exception, book kept | `DeleteBook_BorrowedBook_ThrowsAndKeepsBook` |
| | Success → removed from list and CSV | `DeleteBook_ExistingBook_…`, `DeleteBook_AfterReturn_Succeeds`, `DeleteBook_LastBook_…`, `DeleteBook_HighestId_…` |
| `AddUser()` | Empty list → Id 1; non-empty → max + 1; saved; escaping; trimming; caller Id ignored | `AddUser_*` (6 tests) |
| `EditUser()` | Not found → exception; found → saved; user with loans keeps them | `EditUser_*` (3 tests) |
| `DeleteUser()` | Not found → exception | `DeleteUser_UnknownId_Throws` |
| | Has borrowed books → exception, user kept | `DeleteUser_UserWithBorrowedBooks_ThrowsAndKeepsUser` |
| | Success → removed from list and CSV only | `DeleteUser_ExistingUser_…`, `DeleteUser_AfterReturningAllBooks_…`, `DeleteUser_DoesNotAffectBooksCsv` |
| `BorrowBook()` | User not found → exception | `BorrowBook_UnknownUser_Throws` |
| | Book not found (or deleted) → exception | `BorrowBook_UnknownBook_Throws`, `BorrowBook_DeletedBook_Throws` |
| | Book already borrowed (other user / same user) → exception | `BorrowBook_AlreadyBorrowedBySomeoneElse_Throws`, `BorrowBook_AlreadyBorrowedBySameUser_Throws` |
| | User's first loan → new list created | `BorrowBook_ValidUserAndBook_RecordsLoan` |
| | User already has loans → appended | `BorrowBook_SameUserSeveralBooks_AllRecorded` |
| `ReturnBook()` | User not found → exception | `ReturnBook_UnknownUser_Throws` |
| | User has no loans → exception | `ReturnBook_UserWithNoLoans_Throws`, `ReturnBook_SameBookTwice_…` |
| | Book not in this user's loans → exception | `ReturnBook_BookBorrowedByDifferentUser_…` |
| | Returns one of several → others remain | `ReturnBook_OneOfSeveral_OthersStayBorrowed` |
| | Returns last book → user removed from dictionary | `ReturnBook_LastBook_RemovesUserFromBorrowedDictionary` |

Other checks: `OnChange` fires on success and not on failure; query methods return copies so callers can't change the service's data; borrowing never changes `Books.csv`.

### Checking the tests catch real bugs
As a sanity check, two bugs were deliberately introduced into `LibraryService` (new Id = `Count + 1` instead of `Max + 1`, and removing the "already borrowed" check). 3 tests failed as expected, and all 80 passed again once the code was restored.
