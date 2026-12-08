using LibraryManagement.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;

namespace LibraryManagement.Tests;

/// <summary>
/// Minimal IWebHostEnvironment so LibraryService can be created outside the web app.
/// Only ContentRootPath matters: the service reads/writes {ContentRootPath}/Data/*.csv.
/// </summary>
internal sealed class FakeWebHostEnvironment : IWebHostEnvironment
{
    public string ContentRootPath { get; set; } = "";
    public string WebRootPath { get; set; } = "";
    public string EnvironmentName { get; set; } = "Test";
    public string ApplicationName { get; set; } = "LibraryManagement.Tests";
    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}

/// <summary>
/// Base class for all test classes. Each test gets a brand-new temporary folder,
/// so tests never touch the real Data/Books.csv or Data/Users.csv and never affect each other.
/// </summary>
public abstract class LibraryTestBase
{
    protected const string DefaultBooksCsv =
        "1,The Hobbit,J.R.R. Tolkien,111-1\n" +
        "2,\"Slumber Party Massacre, The\",Alecia Polycote,222-2\n" +
        "3,Dune,Frank Herbert,333-3\n";

    protected const string DefaultUsersCsv =
        "1,Alice Smith,alice@example.com\n" +
        "2,Bob Jones,bob@example.com\n";

    protected string RootDir = "";
    protected string DataDir => Path.Combine(RootDir, "Data");
    protected string BooksPath => Path.Combine(DataDir, "Books.csv");
    protected string UsersPath => Path.Combine(DataDir, "Users.csv");

    [TestInitialize]
    public void CreateTempFolder()
    {
        RootDir = Path.Combine(Path.GetTempPath(), "LibraryTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(DataDir);
    }

    [TestCleanup]
    public void DeleteTempFolder()
    {
        if (Directory.Exists(RootDir))
            Directory.Delete(RootDir, recursive: true);
    }

    /// <summary>Writes the given CSV text (null = don't create the file) and builds a service over it.</summary>
    protected LibraryService CreateService(string? booksCsv = DefaultBooksCsv, string? usersCsv = DefaultUsersCsv)
    {
        if (booksCsv != null) File.WriteAllText(BooksPath, booksCsv);
        if (usersCsv != null) File.WriteAllText(UsersPath, usersCsv);
        return new LibraryService(new FakeWebHostEnvironment { ContentRootPath = RootDir });
    }

    /// <summary>A second, independent service reading the same folder: proves data was really saved to disk.</summary>
    protected LibraryService ReloadFromDisk() =>
        new LibraryService(new FakeWebHostEnvironment { ContentRootPath = RootDir });

    protected string[] ReadLines(string path) =>
        File.ReadAllLines(path).Where(l => l.Length > 0).ToArray();
}
