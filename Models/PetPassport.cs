using System.ComponentModel.DataAnnotations;

namespace PetKoYan.Models;

public class PetPassport
{
    [Key]
    public long Id { get; set; }

    [Required]
    [MaxLength(128)]
    public string UserId { get; set; } = string.Empty;

    [MaxLength(120)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(80)]
    public string AnimalType { get; set; } = string.Empty;

    [MaxLength(120)]
    public string Breed { get; set; } = string.Empty;

    [MaxLength(32)]
    public string Birthday { get; set; } = string.Empty;

    [MaxLength(120)]
    public string PetParent { get; set; } = string.Empty;

    [MaxLength(40)]
    public string CurrentWeight { get; set; } = string.Empty;

    [MaxLength(300)]
    public string Allergies { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string Notes { get; set; } = string.Empty;

    [MaxLength(500)]
    public string PhotoUrl { get; set; } = "/assets/upload-placeholder.png";

    // Playdate Matcher fields
    public PetEnergyLevel EnergyLevel { get; set; } = PetEnergyLevel.Playful;

    public PetSize Size { get; set; } = PetSize.Medium;

    [MaxLength(120)]
    public string Area { get; set; } = "Metro Manila";

    [MaxLength(300)]
    public string PlaydateBio { get; set; } = string.Empty;

    public bool IsOpenForPlaydates { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public UserAccount? User { get; set; }
    public List<HealthRecord> HealthRecords { get; set; } = new();
}
