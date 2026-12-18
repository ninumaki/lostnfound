using System.ComponentModel.DataAnnotations;

namespace UniversityLostAndFound.Models;

public class Item
{
    public int Id { get; set; }

    [Required]
    public ItemType Type { get; set; }

    public ItemStatus Status { get; set; } = ItemStatus.Active;

    [Required]
    [StringLength(100)]
    public string Title { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Required]
    [StringLength(50)]
    public string CategoryKey { get; set; } = string.Empty;

    [Required]
    [StringLength(50)]
    public string LocationKey { get; set; } = string.Empty;

    [StringLength(150)]
    public string? SecretQuestion { get; set; }

    [Required]
    [StringLength(100)]
    public string ContactInfo { get; set; } = string.Empty;

    [StringLength(260)]
    public string? ImagePath { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? HandedOverAt { get; set; }

    public int? UserId { get; set; }

    [StringLength(120)]
    public string? AuthorName { get; set; }

    [StringLength(40)]
    public string? AuthorGroup { get; set; }
}
