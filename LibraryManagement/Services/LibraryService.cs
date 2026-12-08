using System.Text;
using LibraryManagement.Models;

namespace LibraryManagement.Services;

/// <summary>
/// Owns all library data. Books and users are loaded from (and saved back to)
/// Data/Books.csv and Data/Users.csv. Borrowing state is kept in memory only,
/// so it resets when the server stops (allowed by the lab instructions).
///
/// Registered as a singleton in Program.cs, so every page and every browser
/// session sees the same data.
/// </summary>
public class LibraryService
{
    private readonly string _booksPath;
    private readonly string _usersPath;
    private readonly object _lock = new();

    private readonly List<Book> books = new();
    private readonly List<User> users = new();
    private readonly Dictionary<User, List<Book>> borrowedBooks = new();

    public LibraryService(IWebHostEnvironment env)
    {
        var dataDir = Path.Combine(env.ContentRootPath, "Data");
        _booksPath = Path.Combine(dataDir, "Books.csv");
        _usersPath = Path.Combine(dataDir, "Users.csv");

        ReadBooks();
        ReadUsers();
    }

    // Raised after any change, so open pages can refresh.
    public event Action? OnChange;
    private void NotifyChanged() => OnChange?.Invoke();

    // ------------------------------------------------------------------
    // Reading from CSV
    // ------------------------------------------------------------------

    public void ReadBooks()
    {
        lock (_lock)
        {
            books.Clear();
            if (!File.Exists(_booksPath)) return;

            foreach (var line in File.ReadLines(_booksPath))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var fields = Csv.ParseLine(line);
                if (fields.Count >= 4 && int.TryParse(fields[0].Trim(), out int id))
                {
                    books.Add(new Book
                    {
                        Id = id,
                        Title = fields[1].Trim(),
                        Author = fields[2].Trim(),
                        ISBN = fields[3].Trim()
                    });
                }
            }
        }
    }

    public void ReadUsers()
    {
        lock (_lock)
        {
            users.Clear();
            if (!File.Exists(_usersPath)) return;

            foreach (var line in File.ReadLines(_usersPath))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var fields = Csv.ParseLine(line);
                if (fields.Count >= 3 && int.TryParse(fields[0].Trim(), out int id))
                {
                    users.Add(new User
                    {
                        Id = id,
                        Name = fields[1].Trim(),
                        Email = fields[2].Trim()
                    });
                }
            }
        }
    }

    // ------------------------------------------------------------------
    // Queries (return copies of the lists so callers can't modify state)
    // ------------------------------------------------------------------

    public List<Book> GetBooks() { lock (_lock) return books.OrderBy(b => b.Id).ToList(); }
    public List<User> GetUsers() { lock (_lock) return users.OrderBy(u => u.Id).ToList(); }

    public Book? GetBook(int id) { lock (_lock) return books.FirstOrDefault(b => b.Id == id); }
    public User? GetUser(int id) { lock (_lock) return users.FirstOrDefault(u => u.Id == id); }

    // ------------------------------------------------------------------
    // Book CRUD — each change updates the list, then rewrites Books.csv
    // ------------------------------------------------------------------

    public Book AddBook(Book book)
    {
        lock (_lock)
        {
            var newBook = new Book
            {
                Id = books.Any() ? books.Max(b => b.Id) + 1 : 1,
                Title = book.Title.Trim(),
                Author = book.Author.Trim(),
                ISBN = book.ISBN.Trim()
            };
            books.Add(newBook);
            WriteBooks();
            NotifyChanged();
            return newBook;
        }
    }

    public void EditBook(Book updated)
    {
        lock (_lock)
        {
            var book = books.FirstOrDefault(b => b.Id == updated.Id)
                ?? throw new InvalidOperationException("Book not found.");

            // Update in place so any borrowed-book references stay in sync.
            book.Title = updated.Title.Trim();
            book.Author = updated.Author.Trim();
            book.ISBN = updated.ISBN.Trim();
            WriteBooks();
            NotifyChanged();
        }
    }

    public void DeleteBook(int bookId)
    {
        lock (_lock)
        {
            var book = books.FirstOrDefault(b => b.Id == bookId)
                ?? throw new InvalidOperationException("Book not found.");

            if (IsBorrowedInternal(book))
                throw new InvalidOperationException("This book is currently borrowed. Return it before deleting.");

            books.Remove(book);
            WriteBooks();
            NotifyChanged();
        }
    }

    // ------------------------------------------------------------------
    // User CRUD — each change updates the list, then rewrites Users.csv
    // ------------------------------------------------------------------

    public User AddUser(User user)
    {
        lock (_lock)
        {
            var newUser = new User
            {
                Id = users.Any() ? users.Max(u => u.Id) + 1 : 1,
                Name = user.Name.Trim(),
                Email = user.Email.Trim()
            };
            users.Add(newUser);
            WriteUsers();
            NotifyChanged();
            return newUser;
        }
    }

    public void EditUser(User updated)
    {
        lock (_lock)
        {
            var user = users.FirstOrDefault(u => u.Id == updated.Id)
                ?? throw new InvalidOperationException("User not found.");

            // Update in place: the User object is the key in borrowedBooks.
            user.Name = updated.Name.Trim();
            user.Email = updated.Email.Trim();
            WriteUsers();
            NotifyChanged();
        }
    }

    public void DeleteUser(int userId)
    {
        lock (_lock)
        {
            var user = users.FirstOrDefault(u => u.Id == userId)
                ?? throw new InvalidOperationException("User not found.");

            if (borrowedBooks.TryGetValue(user, out var list) && list.Count > 0)
                throw new InvalidOperationException($"{user.Name} still has {list.Count} borrowed book(s). Return them before deleting.");

            borrowedBooks.Remove(user);
            users.Remove(user);
            WriteUsers();
            NotifyChanged();
        }
    }

    // ------------------------------------------------------------------
    // Borrowing & returning (in memory only)
    // ------------------------------------------------------------------

    public bool IsBorrowed(int bookId)
    {
        lock (_lock)
        {
            var book = books.FirstOrDefault(b => b.Id == bookId);
            return book != null && IsBorrowedInternal(book);
        }
    }

    /// <summary>Books not currently borrowed by anyone.</summary>
    public List<Book> GetAvailableBooks()
    {
        lock (_lock) return books.Where(b => !IsBorrowedInternal(b)).OrderBy(b => b.Id).ToList();
    }

    /// <summary>Who has the given book, or null if it's on the shelf.</summary>
    public User? GetBorrower(int bookId)
    {
        lock (_lock)
            return borrowedBooks.FirstOrDefault(kv => kv.Value.Any(b => b.Id == bookId)).Key;
    }

    /// <summary>Snapshot of the borrowedBooks dictionary (only users with at least one book).</summary>
    public Dictionary<User, List<Book>> GetBorrowedBooks()
    {
        lock (_lock)
            return borrowedBooks
                .Where(kv => kv.Value.Count > 0)
                .OrderBy(kv => kv.Key.Name)
                .ToDictionary(kv => kv.Key, kv => kv.Value.ToList());
    }

    public List<Book> GetBorrowedBooks(int userId)
    {
        lock (_lock)
        {
            var user = users.FirstOrDefault(u => u.Id == userId);
            return user != null && borrowedBooks.TryGetValue(user, out var list) ? list.ToList() : new List<Book>();
        }
    }

    public void BorrowBook(int userId, int bookId)
    {
        lock (_lock)
        {
            var user = users.FirstOrDefault(u => u.Id == userId)
                ?? throw new InvalidOperationException("User not found.");
            var book = books.FirstOrDefault(b => b.Id == bookId)
                ?? throw new InvalidOperationException("Book not found.");

            if (IsBorrowedInternal(book))
                throw new InvalidOperationException($"\"{book.Title}\" is already borrowed.");

            if (!borrowedBooks.ContainsKey(user))
                borrowedBooks[user] = new List<Book>();

            borrowedBooks[user].Add(book);
            NotifyChanged();
        }
    }

    public void ReturnBook(int userId, int bookId)
    {
        lock (_lock)
        {
            var user = users.FirstOrDefault(u => u.Id == userId)
                ?? throw new InvalidOperationException("User not found.");

            if (!borrowedBooks.TryGetValue(user, out var list))
                throw new InvalidOperationException($"{user.Name} has no borrowed books.");

            var book = list.FirstOrDefault(b => b.Id == bookId)
                ?? throw new InvalidOperationException("That book is not borrowed by this user.");

            list.Remove(book);
            if (list.Count == 0) borrowedBooks.Remove(user);
            NotifyChanged();
        }
    }

    // ------------------------------------------------------------------
    // Writing to CSV
    // ------------------------------------------------------------------

    // Note: the borrowed/available status is NOT stored in the CSV. A borrowed
    // book stays in the books list (it is just flagged as unavailable), so
    // saving the file never drops a book that happens to be checked out.

    private void WriteBooks() =>
        WriteAllLinesSafely(_booksPath, books.OrderBy(b => b.Id)
            .Select(b => Csv.FormatLine(b.Id.ToString(), b.Title, b.Author, b.ISBN)));

    private void WriteUsers() =>
        WriteAllLinesSafely(_usersPath, users.OrderBy(u => u.Id)
            .Select(u => Csv.FormatLine(u.Id.ToString(), u.Name, u.Email)));

    // Write to a temp file first, then swap it in, so a crash mid-write can't corrupt the CSV.
    private static void WriteAllLinesSafely(string path, IEnumerable<string> lines)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllLines(temp, lines, new UTF8Encoding(false));
        File.Move(temp, path, overwrite: true);
    }

    private bool IsBorrowedInternal(Book book) =>
        borrowedBooks.Values.Any(list => list.Any(b => b.Id == book.Id));

    // ------------------------------------------------------------------
    // Minimal CSV helper. The data contains quoted fields with commas,
    // e.g. "Slumber Party Massacre, The", which a plain Split(',') breaks.
    // ------------------------------------------------------------------

    private static class Csv
    {
        public static List<string> ParseLine(string line)
        {
            var fields = new List<string>();
            var current = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (inQuotes)
                {
                    if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { current.Append('"'); i++; }
                    else if (c == '"') inQuotes = false;
                    else current.Append(c);
                }
                else
                {
                    if (c == '"') inQuotes = true;
                    else if (c == ',') { fields.Add(current.ToString()); current.Clear(); }
                    else current.Append(c);
                }
            }
            fields.Add(current.ToString());
            return fields;
        }

        public static string FormatLine(params string[] fields) =>
            string.Join(",", fields.Select(Escape));

        private static string Escape(string value)
        {
            value ??= "";
            // Keep everything on one line.
            value = value.Replace("\r", " ").Replace("\n", " ");
            return value.IndexOfAny(new[] { ',', '"' }) >= 0
                ? "\"" + value.Replace("\"", "\"\"") + "\""
                : value;
        }
    }
}
