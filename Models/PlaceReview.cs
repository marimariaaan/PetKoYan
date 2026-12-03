using System.ComponentModel.DataAnnotations;

namespace PetKoYan.Models;

public class PlaceReview
{
    [Key]
    public long Id { get; set; }

    public long PlaceId { get; set; }

    [Required]
    [MaxLength(128)]
    public string UserId { get; set; } = string.Empty;

    [Required]
    [MaxLength(80)]
    public string AuthorUsername { get; set; } = string.Empty;

    [Range(1, 5)]
    public int Rating { get; set; }

    [MaxLength(1500)]
    public string Comment { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public PlaceVenue? Place { get; set; }
    public UserAccount? User { get; set; }
}
