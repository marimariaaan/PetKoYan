using PetKoYan.Services.Contracts;

namespace PetKoYan.Models.ViewModels;

public class PlaydateViewModel
{
    public List<PetPassport> MyPets { get; set; } = new();
    public int ActivePetIndex { get; set; }
    public PetPassport ActivePet => MyPets[Math.Clamp(ActivePetIndex, 0, Math.Max(0, MyPets.Count - 1))];

    public List<PlaydateCandidate> Candidates { get; set; } = new();
    public List<PlaydateMatchItem> Matches { get; set; } = new();

    public PetEnergyLevel? EnergyFilter { get; set; }
    public PetSize? SizeFilter { get; set; }
    public string AreaFilter { get; set; } = "all";
    public string BreedQuery { get; set; } = string.Empty;
    public string ActiveTab { get; set; } = "discover"; // "discover" | "matches" | "profile"
}
