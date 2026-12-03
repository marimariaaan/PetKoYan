using System.ComponentModel.DataAnnotations;

namespace PetKoYan.Models;

public class PlaceVenue
{
    [Key]
    public long Id { get; set; }

    public PlaceType Type { get; set; } = PlaceType.Clinic;

    [Required]
    [MaxLength(160)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string Info { get; set; } = string.Empty;

    [MaxLength(400)]
    public string Address { get; set; } = string.Empty;

    [MaxLength(500)]
    public string PhotoUrl { get; set; } = string.Empty;

    public double? Latitude { get; set; }

    public double? Longitude { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public List<PlaceReview> Reviews { get; set; } = new();
}
