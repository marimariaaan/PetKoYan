using System.ComponentModel.DataAnnotations;

namespace PetKoYan.Models;

public class UserAccount
{
    [Key]
    [MaxLength(128)]
    public string Id { get; set; } = string.Empty;

    [Required]
    [MaxLength(120)]
    public string OwnerName { get; set; } = string.Empty;

    [Required]
    [MaxLength(80)]
    public string Username { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [MaxLength(200)]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string PasswordHash { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.User;

    [MaxLength(500)]
    public string PhotoUrl { get; set; } = "/assets/upload-placeholder.png";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public List<PetPassport> Pets { get; set; } = new();
    public List<SupplyItem> Supplies { get; set; } = new();
    public List<PlaceReview> Reviews { get; set; } = new();
}
