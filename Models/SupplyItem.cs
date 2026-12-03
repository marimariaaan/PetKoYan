using System.ComponentModel.DataAnnotations;

namespace PetKoYan.Models;

public class SupplyItem
{
    [Key]
    public long Id { get; set; }

    [Required]
    [MaxLength(128)]
    public string UserId { get; set; } = string.Empty;

    [Required]
    [MaxLength(160)]
    public string Name { get; set; } = string.Empty;

    public SupplyStatus Status { get; set; } = SupplyStatus.Needed;

    [MaxLength(32)]
    public string Color { get; set; } = "coral";

    public int SortOrder { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public UserAccount? User { get; set; }
}
