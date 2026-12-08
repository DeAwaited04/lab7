using LibraryManagement.Models;

namespace LibraryManagement.Tests;

/// <summary>Tests for AddBook(), EditBook() and DeleteBook().</summary>
[TestClass]
public class BookCrudTests : LibraryTestBase
{
    // ---------------- AddBook ----------------

    [TestMethod]
    public void AddBook_ValidBook_AssignsNextIdAndAddsToList()
    {
        // Arrange
        var service = CreateService();
        var newBook = new Book { Title = "Emma", Author = "Jane Austen", ISBN = "444-4" };

        // Act
        var added = service.AddBook(newBook);

        // Assert
        Assert.AreEqual(4, added.Id);                       // max existing Id (3) + 1
        Assert.AreEqual(4, service.GetBooks().Count);
        Assert.AreEqual("Emma", service.GetBook(4)!.Title);
    }

    [TestMethod]
    public void AddBook_ValidBook_IsWrittenToCsv()
    {
        // Arrange
        var service = CreateService();

        // Act
        service.AddBook(new Book { Title = "Emma", Author = "Jane Austen", ISBN = "444-4" });

        // Assert: the file has the new row, and a fresh service can read it
        var lines = ReadLines(BooksPath);
        Assert.AreEqual(4, lines.Length);
        Assert.AreEqual("4,Emma,Jane Austen,444-4", lines[3]);
        Assert.AreEqual("Emma", ReloadFromDisk().GetBook(4)!.Title);
    }

    [TestMethod]
    public void AddBook_EmptyLibrary_AssignsIdOne()
    {
        // Arrange
        var service = CreateService(booksCsv: null);

        // Act
        var added = service.AddBook(new Book { Title = "First", Author = "A", ISBN = "1" });

        // Assert
        Assert.AreEqual(1, added.Id);
        Assert.IsTrue(File.Exists(BooksPath));              // file created on first save
    }

    [TestMethod]
    public void AddBook_IdsWithGaps_UsesMaxPlusOne()
    {
        // Arrange
        var service = CreateService(booksCsv: "1,A,A,1\n50,B,B,2\n");

        // Act
        var added = service.AddBook(new Book { Title = "C", Author = "C", ISBN = "3" });

        // Assert
        Assert.AreEqual(51, added.Id);
    }

    [TestMethod]
    public void AddBook_IdSuppliedByCaller_IsIgnored()
    {
        // Arrange
        var service = CreateService();
        var newBook = new Book { Id = 1, Title = "Duplicate Id?", Author = "A", ISBN = "1" };

        // Act
        var added = service.AddBook(newBook);

        // Assert: the service picks the Id, so Id 1 is not duplicated
        Assert.AreEqual(4, added.Id);
        Assert.AreEqual("The Hobbit", service.GetBook(1)!.Title);
    }

    [TestMethod]
    public void AddBook_WhitespaceAroundFields_IsTrimmed()
    {
        // Arrange
        var service = CreateService();

        // Act
        var added = service.AddBook(new Book { Title = "  Emma  ", Author = " Jane Austen ", ISBN = " 444 " });

        // Assert
        Assert.AreEqual("Emma", added.Title);
        Assert.AreEqual("Jane Austen", added.Author);
        Assert.AreEqual("444", added.ISBN);
    }

    [TestMethod]
    public void AddBook_TitleWithCommaAndQuotes_SurvivesSaveAndReload()
    {
        // Arrange
        var service = CreateService();
        var title = "Hello, \"World\"";

        // Act
        service.AddBook(new Book { Title = title, Author = "A", ISBN = "1" });

        // Assert: CSV is quoted/escaped, and reading it back gives the same title
        Assert.AreEqual("4,\"Hello, \"\"World\"\"\",A,1", ReadLines(BooksPath)[3]);
        Assert.AreEqual(title, ReloadFromDisk().GetBook(4)!.Title);
    }

    [TestMethod]
    public void AddBook_TitleWithNewLine_IsSavedOnOneLine()
    {
        // Arrange
        var service = CreateService();

        // Act
        service.AddBook(new Book { Title = "Line1\nLine2", Author = "A", ISBN = "1" });

        // Assert: CSV still has exactly one row per book
        Assert.AreEqual(4, ReadLines(BooksPath).Length);
        Assert.AreEqual(4, ReloadFromDisk().GetBooks().Count);
    }

    [TestMethod]
    public void AddBook_ReturnedObject_IsNotTheSameInstanceAsInput()
    {
        // Arrange
        var service = CreateService();
        var input = new Book { Title = "Emma", Author = "A", ISBN = "1" };

        // Act
        var added = service.AddBook(input);
        input.Title = "Changed after adding";

        // Assert: changing the caller's object doesn't change the stored book
        Assert.AreNotSame(input, added);
        Assert.AreEqual("Emma", service.GetBook(added.Id)!.Title);
    }

    [TestMethod]
    public void AddBook_RaisesOnChange()
    {
        // Arrange
        var service = CreateService();
        int changeCount = 0;
        service.OnChange += () => changeCount++;

        // Act
        service.AddBook(new Book { Title = "T", Author = "A", ISBN = "1" });

        // Assert
        Assert.AreEqual(1, changeCount);
    }

    // ---------------- EditBook ----------------

    [TestMethod]
    public void EditBook_ExistingBook_UpdatesAllFields()
    {
        // Arrange
        var service = CreateService();
        var changes = new Book { Id = 3, Title = "Dune Messiah", Author = "F. Herbert", ISBN = "333-X" };

        // Act
        service.EditBook(changes);

        // Assert
        var book = service.GetBook(3)!;
        Assert.AreEqual("Dune Messiah", book.Title);
        Assert.AreEqual("F. Herbert", book.Author);
        Assert.AreEqual("333-X", book.ISBN);
    }

    [TestMethod]
    public void EditBook_ExistingBook_IsWrittenToCsv()
    {
        // Arrange
        var service = CreateService();

        // Act
        service.EditBook(new Book { Id = 3, Title = "Dune Messiah", Author = "Frank Herbert", ISBN = "333-3" });

        // Assert
        Assert.AreEqual("3,Dune Messiah,Frank Herbert,333-3", ReadLines(BooksPath)[2]);
        Assert.AreEqual("Dune Messiah", ReloadFromDisk().GetBook(3)!.Title);
    }

    [TestMethod]
    public void EditBook_OnlyTargetBookChanges()
    {
        // Arrange
        var service = CreateService();

        // Act
        service.EditBook(new Book { Id = 1, Title = "Changed", Author = "Changed", ISBN = "Changed" });

        // Assert
        Assert.AreEqual(3, service.GetBooks().Count);
        Assert.AreEqual("Dune", service.GetBook(3)!.Title);
        Assert.AreEqual("Slumber Party Massacre, The", service.GetBook(2)!.Title);
    }

    [TestMethod]
    public void EditBook_UnknownId_ThrowsAndChangesNothing()
    {
        // Arrange
        var service = CreateService();
        var before = File.ReadAllText(BooksPath);

        // Act
        var ex = Assert.ThrowsExactly<InvalidOperationException>(() =>
            service.EditBook(new Book { Id = 999, Title = "X", Author = "X", ISBN = "X" }));

        // Assert
        Assert.AreEqual("Book not found.", ex.Message);
        Assert.AreEqual(before, File.ReadAllText(BooksPath));
    }

    [TestMethod]
    public void EditBook_WhitespaceAroundFields_IsTrimmed()
    {
        // Arrange
        var service = CreateService();

        // Act
        service.EditBook(new Book { Id = 1, Title = "  Trimmed  ", Author = " A ", ISBN = " 1 " });

        // Assert
        Assert.AreEqual("Trimmed", service.GetBook(1)!.Title);
    }

    [TestMethod]
    public void EditBook_BorrowedBook_ChangeShowsInBorrowedList()
    {
        // Arrange
        var service = CreateService();
        service.BorrowBook(userId: 1, bookId: 3);

        // Act
        service.EditBook(new Book { Id = 3, Title = "Dune (Revised)", Author = "Frank Herbert", ISBN = "333-3" });

        // Assert: the borrowed list refers to the same book, so it sees the new title
        Assert.AreEqual("Dune (Revised)", service.GetBorrowedBooks(1).Single().Title);
        Assert.IsTrue(service.IsBorrowed(3));
    }

    [TestMethod]
    public void EditBook_UnknownId_DoesNotRaiseOnChange()
    {
        // Arrange
        var service = CreateService();
        int changeCount = 0;
        service.OnChange += () => changeCount++;

        // Act
        Assert.ThrowsExactly<InvalidOperationException>(() =>
            service.EditBook(new Book { Id = 999, Title = "X", Author = "X", ISBN = "X" }));

        // Assert
        Assert.AreEqual(0, changeCount);
    }

    // ---------------- DeleteBook ----------------

    [TestMethod]
    public void DeleteBook_ExistingBook_RemovesFromListAndCsv()
    {
        // Arrange
        var service = CreateService();

        // Act
        service.DeleteBook(2);

        // Assert
        Assert.IsNull(service.GetBook(2));
        Assert.AreEqual(2, service.GetBooks().Count);
        Assert.AreEqual(2, ReadLines(BooksPath).Length);
        Assert.IsNull(ReloadFromDisk().GetBook(2));
    }

    [TestMethod]
    public void DeleteBook_UnknownId_ThrowsAndKeepsAllBooks()
    {
        // Arrange
        var service = CreateService();

        // Act
        var ex = Assert.ThrowsExactly<InvalidOperationException>(() => service.DeleteBook(999));

        // Assert
        Assert.AreEqual("Book not found.", ex.Message);
        Assert.AreEqual(3, service.GetBooks().Count);
    }

    [TestMethod]
    public void DeleteBook_SameBookTwice_SecondCallThrows()
    {
        // Arrange
        var service = CreateService();
        service.DeleteBook(1);

        // Act + Assert
        Assert.ThrowsExactly<InvalidOperationException>(() => service.DeleteBook(1));
    }

    [TestMethod]
    public void DeleteBook_BorrowedBook_ThrowsAndKeepsBook()
    {
        // Arrange
        var service = CreateService();
        service.BorrowBook(userId: 1, bookId: 1);

        // Act
        var ex = Assert.ThrowsExactly<InvalidOperationException>(() => service.DeleteBook(1));

        // Assert
        StringAssert.Contains(ex.Message, "currently borrowed");
        Assert.IsNotNull(service.GetBook(1));
        Assert.AreEqual(3, ReadLines(BooksPath).Length);
    }

    [TestMethod]
    public void DeleteBook_AfterReturn_Succeeds()
    {
        // Arrange
        var service = CreateService();
        service.BorrowBook(userId: 1, bookId: 1);
        service.ReturnBook(userId: 1, bookId: 1);

        // Act
        service.DeleteBook(1);

        // Assert
        Assert.IsNull(service.GetBook(1));
    }

    [TestMethod]
    public void DeleteBook_LastBook_LeavesEmptyList()
    {
        // Arrange
        var service = CreateService(booksCsv: "1,Only,Book,1\n");

        // Act
        service.DeleteBook(1);

        // Assert
        Assert.AreEqual(0, service.GetBooks().Count);
        Assert.AreEqual(0, ReadLines(BooksPath).Length);
    }

    [TestMethod]
    public void DeleteBook_HighestId_NextAddReusesThatId()
    {
        // Arrange: documents current behaviour (Id = max + 1)
        var service = CreateService();
        service.DeleteBook(3);

        // Act
        var added = service.AddBook(new Book { Title = "New", Author = "A", ISBN = "1" });

        // Assert
        Assert.AreEqual(3, added.Id);
    }
}
