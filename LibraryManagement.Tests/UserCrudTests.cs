using LibraryManagement.Models;

namespace LibraryManagement.Tests;

/// <summary>Tests for AddUser(), EditUser() and DeleteUser().</summary>
[TestClass]
public class UserCrudTests : LibraryTestBase
{
    // ---------------- AddUser ----------------

    [TestMethod]
    public void AddUser_ValidUser_AssignsNextIdAndAddsToList()
    {
        // Arrange
        var service = CreateService();

        // Act
        var added = service.AddUser(new User { Name = "Carol White", Email = "carol@example.com" });

        // Assert
        Assert.AreEqual(3, added.Id);
        Assert.AreEqual(3, service.GetUsers().Count);
        Assert.AreEqual("Carol White", service.GetUser(3)!.Name);
    }

    [TestMethod]
    public void AddUser_ValidUser_IsWrittenToCsv()
    {
        // Arrange
        var service = CreateService();

        // Act
        service.AddUser(new User { Name = "Carol White", Email = "carol@example.com" });

        // Assert
        var lines = ReadLines(UsersPath);
        Assert.AreEqual(3, lines.Length);
        Assert.AreEqual("3,Carol White,carol@example.com", lines[2]);
        Assert.AreEqual("carol@example.com", ReloadFromDisk().GetUser(3)!.Email);
    }

    [TestMethod]
    public void AddUser_EmptyUserList_AssignsIdOne()
    {
        // Arrange
        var service = CreateService(usersCsv: null);

        // Act
        var added = service.AddUser(new User { Name = "First", Email = "first@example.com" });

        // Assert
        Assert.AreEqual(1, added.Id);
        Assert.IsTrue(File.Exists(UsersPath));
    }

    [TestMethod]
    public void AddUser_NameWithComma_SurvivesSaveAndReload()
    {
        // Arrange
        var service = CreateService();

        // Act
        service.AddUser(new User { Name = "Smith, John", Email = "john@example.com" });

        // Assert
        var reloaded = ReloadFromDisk().GetUser(3)!;
        Assert.AreEqual("Smith, John", reloaded.Name);
        Assert.AreEqual("john@example.com", reloaded.Email);
    }

    [TestMethod]
    public void AddUser_WhitespaceAroundFields_IsTrimmed()
    {
        // Arrange
        var service = CreateService();

        // Act
        var added = service.AddUser(new User { Name = "  Carol  ", Email = "  carol@example.com " });

        // Assert
        Assert.AreEqual("Carol", added.Name);
        Assert.AreEqual("carol@example.com", added.Email);
    }

    [TestMethod]
    public void AddUser_IdSuppliedByCaller_IsIgnored()
    {
        // Arrange
        var service = CreateService();

        // Act
        var added = service.AddUser(new User { Id = 2, Name = "Imposter", Email = "x@example.com" });

        // Assert
        Assert.AreEqual(3, added.Id);
        Assert.AreEqual("Bob Jones", service.GetUser(2)!.Name);
    }

    // ---------------- EditUser ----------------

    [TestMethod]
    public void EditUser_ExistingUser_UpdatesFieldsAndCsv()
    {
        // Arrange
        var service = CreateService();

        // Act
        service.EditUser(new User { Id = 2, Name = "Robert Jones", Email = "robert@example.com" });

        // Assert
        Assert.AreEqual("Robert Jones", service.GetUser(2)!.Name);
        Assert.AreEqual("2,Robert Jones,robert@example.com", ReadLines(UsersPath)[1]);
        Assert.AreEqual("robert@example.com", ReloadFromDisk().GetUser(2)!.Email);
    }

    [TestMethod]
    public void EditUser_UnknownId_ThrowsAndChangesNothing()
    {
        // Arrange
        var service = CreateService();
        var before = File.ReadAllText(UsersPath);

        // Act
        var ex = Assert.ThrowsExactly<InvalidOperationException>(() =>
            service.EditUser(new User { Id = 42, Name = "Nobody", Email = "n@example.com" }));

        // Assert
        Assert.AreEqual("User not found.", ex.Message);
        Assert.AreEqual(before, File.ReadAllText(UsersPath));
    }

    [TestMethod]
    public void EditUser_UserWithBorrowedBooks_KeepsTheirBooks()
    {
        // Arrange: the User object is the key in borrowedBooks, so editing must not lose it
        var service = CreateService();
        service.BorrowBook(userId: 1, bookId: 1);

        // Act
        service.EditUser(new User { Id = 1, Name = "Alice Renamed", Email = "alice@example.com" });

        // Assert
        Assert.AreEqual(1, service.GetBorrowedBooks(1).Count);
        Assert.AreEqual("Alice Renamed", service.GetBorrower(1)!.Name);
    }

    // ---------------- DeleteUser ----------------

    [TestMethod]
    public void DeleteUser_ExistingUser_RemovesFromListAndCsv()
    {
        // Arrange
        var service = CreateService();

        // Act
        service.DeleteUser(1);

        // Assert
        Assert.IsNull(service.GetUser(1));
        Assert.AreEqual(1, ReadLines(UsersPath).Length);
        Assert.IsNull(ReloadFromDisk().GetUser(1));
    }

    [TestMethod]
    public void DeleteUser_UnknownId_Throws()
    {
        // Arrange
        var service = CreateService();

        // Act
        var ex = Assert.ThrowsExactly<InvalidOperationException>(() => service.DeleteUser(0));

        // Assert
        Assert.AreEqual("User not found.", ex.Message);
        Assert.AreEqual(2, service.GetUsers().Count);
    }

    [TestMethod]
    public void DeleteUser_UserWithBorrowedBooks_ThrowsAndKeepsUser()
    {
        // Arrange
        var service = CreateService();
        service.BorrowBook(userId: 2, bookId: 1);
        service.BorrowBook(userId: 2, bookId: 2);

        // Act
        var ex = Assert.ThrowsExactly<InvalidOperationException>(() => service.DeleteUser(2));

        // Assert
        StringAssert.Contains(ex.Message, "2 borrowed book(s)");
        Assert.IsNotNull(service.GetUser(2));
        Assert.AreEqual(2, ReadLines(UsersPath).Length);
    }

    [TestMethod]
    public void DeleteUser_AfterReturningAllBooks_Succeeds()
    {
        // Arrange
        var service = CreateService();
        service.BorrowBook(userId: 2, bookId: 1);
        service.ReturnBook(userId: 2, bookId: 1);

        // Act
        service.DeleteUser(2);

        // Assert
        Assert.IsNull(service.GetUser(2));
    }

    [TestMethod]
    public void DeleteUser_DoesNotAffectBooksCsv()
    {
        // Arrange
        var service = CreateService();
        var booksBefore = File.ReadAllText(BooksPath);

        // Act
        service.DeleteUser(1);

        // Assert
        Assert.AreEqual(booksBefore, File.ReadAllText(BooksPath));
    }
}
