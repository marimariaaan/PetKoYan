namespace PetKoYan.Models.ViewModels;

/// <summary>
/// ViewModel for the main authenticated Home/Dashboard overview (<c>Views/Dashboard/Index.cshtml</c>).
/// Combines the user's Pet Passport flip card, Care Calendar, Supply Checklist preview, and Health Record preview.
/// </summary>
public class DashboardViewModel
{
    public List<PetPassport> Pets { get; set; } = new();
    public int ActivePetIndex { get; set; }
    public PetPassport ActivePet => Pets[Math.Clamp(ActivePetIndex, 0, Math.Max(0, Pets.Count - 1))];

    public List<SupplyItem> Supplies { get; set; } = new();
    public CareCalendarViewModel Calendar { get; set; } = new();
    public HealthRecordCardViewModel HealthCard { get; set; } = new();

    public int PreviousPetIndex => Pets.Count <= 1 ? 0 : (ActivePetIndex == 0 ? Pets.Count - 1 : ActivePetIndex - 1);
    public int NextPetIndex => Pets.Count <= 1 ? 0 : (ActivePetIndex + 1) % Pets.Count;
}
