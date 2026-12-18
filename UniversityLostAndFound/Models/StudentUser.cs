using System.ComponentModel.DataAnnotations;

namespace UniversityLostAndFound.Models;

public class StudentUser
{
    public int Id { get; set; }

    [Required]
    [StringLength(120)]
    public string FullName { get; set; } = string.Empty;

    /// <summary>
    /// Normalized email or phone number used for code-based authentication.
    /// </summary>
    [Required]
    [StringLength(120)]
    public string Contact { get; set; } = string.Empty;

    [StringLength(30)]
    public string? PhoneNumber { get; set; }

    [Required]
    [StringLength(50)]
    public string BuildingKey { get; set; } = string.Empty;

    [StringLength(120)]
    public string? Institute { get; set; }

    [Required]
    [StringLength(40)]
    public string StudyGroup { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
