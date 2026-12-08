using LibraryManagement.Models;

namespace LibraryManagement.Tests;

/// <summary>Tests for BorrowBook(), ReturnBook() and the borrowing queries.</summary>
[TestClass]
public class BorrowReturnTests : LibraryTestBase
{
    // ---------------- BorrowBook ----------------

    [TestMethod]
    public void BorrowBook_ValidUserAndBook_RecordsLoan()
    {
        // Arrange
        var service = CreateService();

        // Act
        service.BorrowBook(userId: 1, bookId: 2);

        // Assert
        Assert.IsTrue(service.IsBorrowed(2));
        Assert.AreEqual(2, service.GetBorrowedBooks(1).Single().Id);
        Assert.AreEqual("Alice Smith", service.GetBorrower(2)!.Name);
    }

    [TestMethod]
    public void BorrowBook_ValidLoan_BookStaysInCatalogButNotAvailable()
    {
        // Arrange
        var service = CreateService();

        // Act
        service.BorrowBook(userId: 1, bookId: 2);

        // Assert
        Assert.AreEqual(3, service.GetBooks().Count);                        // still in catalogue
        Assert.AreEqual(2, service.GetAvailableBooks().Count);               // but not on the shelf
        Assert.IsFalse(service.GetAvailableBooks().Any(b => b.Id == 2));
    }

    [TestMethod]
    public void BorrowBook_DoesNotChangeBooksCsv()
    {
        // Arrange: borrowing is in-memory only
        var service = CreateService();
        var before = File.ReadAllText(BooksPath);

        // Act
        service.BorrowBook(userId: 1, bookId: 1);

        // Assert
        Assert.AreEqual(before, File.ReadAllText(BooksPath));
    }

    [TestMethod]
    public void BorrowBook_SameUserSeveralBooks_AllRecorded()
    {
        // Arrange
        var service = CreateService();

        // Act
        service.BorrowBook(1, 1);
        service.BorrowBook(1, 3);

        // Assert
        CollectionAssert.AreEqual(new[] { 1, 3 }, service.GetBorrowedBooks(1).Select(b => b.Id).ToArray());
        Assert.AreEqual(1, service.GetBorrowedBooks().Count);   // one user in the dictionary
    }

    [TestMethod]
    public void BorrowBook_AlreadyBorrowedBySomeoneElse_Throws()
    {
        // Arrange
        var service = CreateService();
        service.BorrowBook(userId: 1, bookId: 1);

        // Act
        var ex = Assert.ThrowsExactly<InvalidOperationException>(() => service.BorrowBook(userId: 2, bookId: 1));

        // Assert: still Alice's
        StringAssert.Contains(ex.Message, "already borrowed");
        Assert.AreEqual(1, service.GetBorrower(1)!.Id);
        Assert.AreEqual(0, service.GetBorrowedBooks(2).Count);
    }

    [TestMethod]
    public void BorrowBook_AlreadyBorrowedBySameUser_Throws()
    {
        // Arrange
        var service = CreateService();
        service.BorrowBook(1, 1);

        // Act + Assert
        Assert.ThrowsExactly<InvalidOperationException>(() => service.BorrowBook(1, 1));
        Assert.AreEqual(1, service.GetBorrowedBooks(1).Count);
    }

    [TestMethod]
    public void BorrowBook_UnknownUser_Throws()
    {
        // Arrange
        var service = CreateService();

        // Act
        var ex = Assert.ThrowsExactly<InvalidOperationException>(() => service.BorrowBook(userId: 99, bookId: 1));

        // Assert
        Assert.AreEqual("User not found.", ex.Message);
        Assert.IsFalse(service.IsBorrowed(1));
    }

    [TestMethod]
    public void BorrowBook_UnknownBook_Throws()
    {
        // Arrange
        var service = CreateService();

        // Act
        var ex = Assert.ThrowsExactly<InvalidOperationException>(() => service.BorrowBook(userId: 1, bookId: 99));

        // Assert
        Assert.AreEqual("Book not found.", ex.Message);
        Assert.AreEqual(0, service.GetBorrowedBooks().Count);
    }

    [TestMethod]
    public void BorrowBook_DeletedBook_Throws()
    {
        // Arrange
        var service = CreateService();
        service.DeleteBook(3);

        // Act + Assert
        Assert.ThrowsExactly<InvalidOperationException>(() => service.BorrowBook(1, 3));
    }

    [TestMethod]
    public void BorrowBook_RaisesOnChange()
    {
        // Arrange
        var service = CreateService();
        int changeCount = 0;
        service.OnChange += () => changeCount++;

        // Act
        service.BorrowBook(1, 1);

        // Assert
        Assert.AreEqual(1, changeCount);
    }

    // ---------------- ReturnBook ----------------

    [TestMethod]
    public void ReturnBook_BorrowedBook_MakesItAvailableAgain()
    {
        // Arrange
        var service = CreateService();
        service.BorrowBook(1, 2);

        // Act
        service.ReturnBook(1, 2);

        // Assert
        Assert.IsFalse(service.IsBorrowed(2));
        Assert.IsNull(service.GetBorrower(2));
        Assert.AreEqual(3, service.GetAvailableBooks().Count);
    }

    [TestMethod]
    public void ReturnBook_LastBook_RemovesUserFromBorrowedDictionary()
    {
        // Arrange
        var service = CreateService();
        service.BorrowBook(1, 2);

        // Act
        service.ReturnBook(1, 2);

        // Assert
        Assert.AreEqual(0, service.GetBorrowedBooks().Count);
    }

    [TestMethod]
    public void ReturnBook_OneOfSeveral_OthersStayBorrowed()
    {
        // Arrange
        var service = CreateService();
        service.BorrowBook(1, 1);
        service.BorrowBook(1, 2);
        service.BorrowBook(1, 3);

        // Act
        service.ReturnBook(1, 2);

        // Assert
        CollectionAssert.AreEqual(new[] { 1, 3 }, service.GetBorrowedBooks(1).Select(b => b.Id).ToArray());
    }

    [TestMethod]
    public void ReturnBook_ThenBorrowAgain_Succeeds()
    {
        // Arrange
        var service = CreateService();
        service.BorrowBook(1, 1);
        service.ReturnBook(1, 1);

        // Act
        service.BorrowBook(2, 1);

        // Assert
        Assert.AreEqual(2, service.GetBorrower(1)!.Id);
    }

    [TestMethod]
    public void ReturnBook_UnknownUser_Throws()
    {
        // Arrange
        var service = CreateService();

        // Act
        var ex = Assert.ThrowsExactly<InvalidOperationException>(() => service.ReturnBook(userId: 99, bookId: 1));

        // Assert
        Assert.AreEqual("User not found.", ex.Message);
    }

    [TestMethod]
    public void ReturnBook_UserWithNoLoans_Throws()
    {
        // Arrange
        var service = CreateService();

        // Act
        var ex = Assert.ThrowsExactly<InvalidOperationException>(() => service.ReturnBook(userId: 1, bookId: 1));

        // Assert
        StringAssert.Contains(ex.Message, "no borrowed books");
    }

    [TestMethod]
    public void ReturnBook_BookBorrowedByDifferentUser_ThrowsAndLeavesLoanAlone()
    {
        // Arrange: Bob has a loan, but book 1 belongs to Alice
        var service = CreateService();
        service.BorrowBook(userId: 1, bookId: 1);
        service.BorrowBook(userId: 2, bookId: 2);

        // Act
        var ex = Assert.ThrowsExactly<InvalidOperationException>(() => service.ReturnBook(userId: 2, bookId: 1));

        // Assert
        StringAssert.Contains(ex.Message, "not borrowed by this user");
        Assert.AreEqual(1, service.GetBorrower(1)!.Id);
    }

    [TestMethod]
    public void ReturnBook_SameBookTwice_SecondCallThrows()
    {
        // Arrange
        var service = CreateService();
        service.BorrowBook(1, 1);
        service.ReturnBook(1, 1);

        // Act + Assert
        Assert.ThrowsExactly<InvalidOperationException>(() => service.ReturnBook(1, 1));
    }

    [TestMethod]
    public void ReturnBook_Failure_DoesNotRaiseOnChange()
    {
        // Arrange
        var service = CreateService();
        int changeCount = 0;
        service.OnChange += () => changeCount++;

        // Act
        Assert.ThrowsExactly<InvalidOperationException>(() => service.ReturnBook(1, 1));

        // Assert
        Assert.AreEqual(0, changeCount);
    }

    // ---------------- Borrowing queries ----------------

    [TestMethod]
    public void IsBorrowed_UnknownBook_ReturnsFalse()
    {
        // Arrange
        var service = CreateService();

        // Act
        var result = service.IsBorrowed(999);

        // Assert
        Assert.IsFalse(result);
    }

    [TestMethod]
    public void GetBorrowedBooksForUser_UnknownUser_ReturnsEmptyList()
    {
        // Arrange
        var service = CreateService();

        // Act
        var result = service.GetBorrowedBooks(userId: 999);

        // Assert
        Assert.IsNotNull(result);
        Assert.AreEqual(0, result.Count);
    }

    [TestMethod]
    public void GetBorrowedBooks_ReturnsSnapshot_ModifyingItDoesNotChangeService()
    {
        // Arrange
        var service = CreateService();
        service.BorrowBook(1, 1);
        var snapshot = service.GetBorrowedBooks();

        // Act
        snapshot.Values.Single().Clear();

        // Assert
        Assert.IsTrue(service.IsBorrowed(1));
    }

    [TestMethod]
    public void GetBorrowedBooks_SeveralUsers_GroupedByUserAndSortedByName()
    {
        // Arrange
        var service = CreateService();
        service.BorrowBook(userId: 2, bookId: 1);   // Bob
        service.BorrowBook(userId: 1, bookId: 2);   // Alice
        service.BorrowBook(userId: 1, bookId: 3);   // Alice

        // Act
        var result = service.GetBorrowedBooks();

        // Assert
        CollectionAssert.AreEqual(new[] { "Alice Smith", "Bob Jones" }, result.Keys.Select(u => u.Name).ToArray());
        Assert.AreEqual(2, result.First().Value.Count);
    }

    [TestMethod]
    public void GetAvailableBooks_NoLoans_ReturnsEveryBook()
    {
        // Arrange
        var service = CreateService();

        // Act
        var available = service.GetAvailableBooks();

        // Assert
        Assert.AreEqual(service.GetBooks().Count, available.Count);
    }
}
