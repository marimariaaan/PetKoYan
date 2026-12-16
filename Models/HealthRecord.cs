using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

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

    [MaxLength(160)]
    public string VeterinarianName { get; set; } = string.Empty;

    public HealthRecordStatus Status { get; set; } = HealthRecordStatus.Upcoming;

    [MaxLength(1000)]
    public string Notes { get; set; } = string.Empty;

    [MaxLength(500)]
    public string StickerPhotoUrl { get; set; } = string.Empty;

    public PetPassport? Pet { get; set; }

    /// <summary>
    /// Computed display status evaluated against today's local date.
    /// Completed records always stay Completed; non-completed records scheduled strictly
    /// before today automatically evaluate as Overdue.
    /// </summary>
    [NotMapped]
    public HealthRecordStatus EffectiveStatus => GetEffectiveStatus(DateOnly.FromDateTime(DateTime.Today));

    [NotMapped]
    public bool IsOverdue => EffectiveStatus == HealthRecordStatus.Overdue;

    public HealthRecordStatus GetEffectiveStatus(DateOnly today)
    {
        if (Status == HealthRecordStatus.Completed)
        {
            return HealthRecordStatus.Completed;
        }

        if (AppointmentDate.HasValue && AppointmentDate.Value < today)
        {
            return HealthRecordStatus.Overdue;
        }

        return HealthRecordStatus.Upcoming;
    }
}
