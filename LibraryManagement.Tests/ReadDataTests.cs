namespace LibraryManagement.Tests;

/// <summary>Tests for ReadBooks() and ReadUsers() (they run automatically in the constructor).</summary>
[TestClass]
public class ReadDataTests : LibraryTestBase
{
    // ---------------- ReadBooks ----------------

    [TestMethod]
    public void ReadBooks_ValidFile_LoadsAllBooksWithCorrectFields()
    {
        // Arrange + Act (the constructor calls ReadBooks)
        var service = CreateService();

        // Assert
        var books = service.GetBooks();
        Assert.AreEqual(3, books.Count);
        Assert.AreEqual(1, books[0].Id);
        Assert.AreEqual("The Hobbit", books[0].Title);
        Assert.AreEqual("J.R.R. Tolkien", books[0].Author);
        Assert.AreEqual("111-1", books[0].ISBN);
    }

    [TestMethod]
    public void ReadBooks_QuotedTitleContainingComma_IsParsedAsOneField()
    {
        // Arrange + Act
        var service = CreateService();

        // Assert
        var book = service.GetBook(2);
        Assert.IsNotNull(book);
        Assert.AreEqual("Slumber Party Massacre, The", book.Title);
        Assert.AreEqual("Alecia Polycote", book.Author);
        Assert.AreEqual("222-2", book.ISBN);
    }

    [TestMethod]
    public void ReadBooks_EscapedDoubleQuotes_AreUnescaped()
    {
        // Arrange
        var csv = "1,\"The \"\"Best\"\" Book\",Some Author,999\n";

        // Act
        var service = CreateService(booksCsv: csv);

        // Assert
        Assert.AreEqual("The \"Best\" Book", service.GetBook(1)!.Title);
    }

    [TestMethod]
    public void ReadBooks_FieldsWithExtraSpaces_AreTrimmed()
    {
        // Arrange
        var csv = " 7 ,  Spaced Title  ,  Spaced Author ,  123  \n";

        // Act
        var service = CreateService(booksCsv: csv);

        // Assert
        var book = service.GetBook(7);
        Assert.IsNotNull(book);
        Assert.AreEqual("Spaced Title", book.Title);
        Assert.AreEqual("Spaced Author", book.Author);
        Assert.AreEqual("123", book.ISBN);
    }

    [TestMethod]
    public void ReadBooks_MissingFile_ReturnsEmptyListWithoutThrowing()
    {
        // Arrange: no Books.csv on disk
        // Act
        var service = CreateService(booksCsv: null);

        // Assert
        Assert.AreEqual(0, service.GetBooks().Count);
    }

    [TestMethod]
    public void ReadBooks_EmptyFile_ReturnsEmptyList()
    {
        // Arrange + Act
        var service = CreateService(booksCsv: "");

        // Assert
        Assert.AreEqual(0, service.GetBooks().Count);
    }

    [TestMethod]
    public void ReadBooks_BlankLines_AreSkipped()
    {
        // Arrange
        var csv = "1,A,B,C\n\n   \n2,D,E,F\n";

        // Act
        var service = CreateService(booksCsv: csv);

        // Assert
        Assert.AreEqual(2, service.GetBooks().Count);
    }

    [TestMethod]
    public void ReadBooks_RowWithTooFewFields_IsSkipped()
    {
        // Arrange: second row is missing the ISBN column
        var csv = "1,Good Book,Author,111\n2,Bad Book,Author\n";

        // Act
        var service = CreateService(booksCsv: csv);

        // Assert
        Assert.AreEqual(1, service.GetBooks().Count);
        Assert.IsNull(service.GetBook(2));
    }

    [TestMethod]
    public void ReadBooks_NonNumericId_RowIsSkipped()
    {
        // Arrange: a header row and a row with an invalid Id
        var csv = "Id,Title,Author,ISBN\nabc,Bad,Author,000\n5,Good,Author,555\n";

        // Act
        var service = CreateService(booksCsv: csv);

        // Assert: only the valid row is loaded, no exception thrown
        var books = service.GetBooks();
        Assert.AreEqual(1, books.Count);
        Assert.AreEqual(5, books[0].Id);
    }

    [TestMethod]
    public void ReadBooks_CalledAgain_ReloadsWithoutDuplicating()
    {
        // Arrange
        var service = CreateService();
        File.WriteAllText(BooksPath, "10,New Only,Someone,000\n");

        // Act
        service.ReadBooks();

        // Assert: old list replaced, not appended to
        var books = service.GetBooks();
        Assert.AreEqual(1, books.Count);
        Assert.AreEqual(10, books[0].Id);
    }

    // ---------------- ReadUsers ----------------

    [TestMethod]
    public void ReadUsers_ValidFile_LoadsAllUsersWithCorrectFields()
    {
        // Arrange + Act
        var service = CreateService();

        // Assert
        var users = service.GetUsers();
        Assert.AreEqual(2, users.Count);
        Assert.AreEqual(1, users[0].Id);
        Assert.AreEqual("Alice Smith", users[0].Name);
        Assert.AreEqual("alice@example.com", users[0].Email);
    }

    [TestMethod]
    public void ReadUsers_MissingFile_ReturnsEmptyListWithoutThrowing()
    {
        // Arrange + Act
        var service = CreateService(usersCsv: null);

        // Assert
        Assert.AreEqual(0, service.GetUsers().Count);
    }

    [TestMethod]
    public void ReadUsers_MalformedRows_AreSkipped()
    {
        // Arrange: row 2 has too few fields, row 3 has a non-numeric Id
        var csv = "1,Alice,alice@example.com\n2,NoEmail\nx,Bad Id,bad@example.com\n";

        // Act
        var service = CreateService(usersCsv: csv);

        // Assert
        var users = service.GetUsers();
        Assert.AreEqual(1, users.Count);
        Assert.AreEqual("Alice", users[0].Name);
    }

    [TestMethod]
    public void ReadUsers_CalledAgain_ReloadsWithoutDuplicating()
    {
        // Arrange
        var service = CreateService();

        // Act
        service.ReadUsers();

        // Assert
        Assert.AreEqual(2, service.GetUsers().Count);
    }

    // ---------------- Query methods ----------------

    [TestMethod]
    public void GetBooks_ReturnsCopy_ModifyingItDoesNotChangeService()
    {
        // Arrange
        var service = CreateService();
        var list = service.GetBooks();

        // Act
        list.Clear();

        // Assert
        Assert.AreEqual(3, service.GetBooks().Count);
    }

    [TestMethod]
    public void GetBooks_UnsortedFile_ReturnsBooksOrderedById()
    {
        // Arrange
        var csv = "3,C,A,1\n1,A,A,1\n2,B,A,1\n";

        // Act
        var service = CreateService(booksCsv: csv);

        // Assert
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, service.GetBooks().Select(b => b.Id).ToArray());
    }

    [TestMethod]
    public void GetBook_UnknownId_ReturnsNull()
    {
        // Arrange
        var service = CreateService();

        // Act
        var book = service.GetBook(999);

        // Assert
        Assert.IsNull(book);
    }

    [TestMethod]
    public void GetUser_UnknownId_ReturnsNull()
    {
        // Arrange
        var service = CreateService();

        // Act
        var user = service.GetUser(-1);

        // Assert
        Assert.IsNull(user);
    }
}
