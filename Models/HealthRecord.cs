using System.ComponentModel.DataAnnotations;

namespace PetKoYan.Models;

public class HealthRecord
{
    [Key]
    public long Id { get; set; }

    public long PetId { get; set; }

    [Required]
    [MaxLength(160)]
    public string Name { get; set; } = string.Empty;

    public DateOnly? AppointmentDate { get; set; }

    [MaxLength(200)]
    public string Provider { get; set; } = string.Empty;

    public HealthRecordStatus Status { get; set; } = HealthRecordStatus.Upcoming;

    [MaxLength(1000)]
    public string Notes { get; set; } = string.Empty;

    public PetPassport? Pet { get; set; }
}
