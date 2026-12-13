namespace PetKoYan.Models.ViewModels;

/// <summary>
/// ViewModel for the Pet Passport page (<c>Views/Passport/Index.cshtml</c>).
/// Supports switching between multiple pets, editing pet profile details, and editing health/vaccination records.
/// </summary>
public class PassportViewModel
{
    public List<PetPassport> Pets { get; set; } = new();
    public int ActivePetIndex { get; set; }
    public PetPassport ActivePet => Pets[Math.Clamp(ActivePetIndex, 0, Math.Max(0, Pets.Count - 1))];

    public bool IsEditingPet { get; set; }
    public bool IsEditingHealth { get; set; }

    public int PreviousPetIndex => Pets.Count <= 1 ? 0 : (ActivePetIndex == 0 ? Pets.Count - 1 : ActivePetIndex - 1);
    public int NextPetIndex => Pets.Count <= 1 ? 0 : (ActivePetIndex + 1) % Pets.Count;

    public HealthRecordCardViewModel HealthCard { get; set; } = new();
}

/// <summary>
/// Form model submitted when saving all edited Health Records on a pet passport.
/// </summary>
public class HealthRecordEditItem
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? AppointmentDate { get; set; }
    public string Provider { get; set; } = string.Empty;
    public HealthRecordStatus Status { get; set; } = HealthRecordStatus.Upcoming;
}
