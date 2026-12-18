using System.ComponentModel.DataAnnotations;

namespace UniversityLostAndFound.Models;

public class AuthCode
{
    public int Id { get; set; }

    [Required]
    [StringLength(120)]
    public string Contact { get; set; } = string.Empty;

    [Required]
    [StringLength(10)]
    public string Code { get; set; } = string.Empty;

    public DateTime ExpiresAt { get; set; }

    public bool IsUsed { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
