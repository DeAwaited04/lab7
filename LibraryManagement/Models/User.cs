using System.ComponentModel.DataAnnotations;

namespace LibraryManagement.Models;

public class User
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Name is required.")]
    [StringLength(100)]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    public string Email { get; set; } = "";

    /// <summary>Returns a detached copy so forms can edit without touching the stored object.</summary>
    public User Clone() => new() { Id = Id, Name = Name, Email = Email };
}
