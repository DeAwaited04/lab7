using System.ComponentModel.DataAnnotations;

namespace LibraryManagement.Models;

public class Book
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Title is required.")]
    [StringLength(200)]
    public string Title { get; set; } = "";

    [Required(ErrorMessage = "Author is required.")]
    [StringLength(100)]
    public string Author { get; set; } = "";

    [Required(ErrorMessage = "ISBN is required.")]
    [StringLength(20)]
    public string ISBN { get; set; } = "";

    /// <summary>Returns a detached copy so forms can edit without touching the stored object.</summary>
    public Book Clone() => new() { Id = Id, Title = Title, Author = Author, ISBN = ISBN };
}
