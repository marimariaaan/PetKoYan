using System.Globalization;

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

    /// <summary>Splits comma-separated allergies into trimmed, deduplicated items for individual rounded pills.</summary>
    public IReadOnlyList<string> AllergyItems =>
        string.IsNullOrWhiteSpace(ActivePet.Allergies) ||
        ActivePet.Allergies.Trim().Equals("none", StringComparison.OrdinalIgnoreCase)
            ? Array.Empty<string>()
            : ActivePet.Allergies
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

    /// <summary>Formats Birthday + automatic human-readable age (e.g., "2026-11-30 (2 weeks old)").</summary>
    public string BirthdayWithAgeDisplay
    {
        get
        {
            if (string.IsNullOrWhiteSpace(ActivePet.Birthday))
                return "Not set";

            if (!DateOnly.TryParse(ActivePet.Birthday, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dob))
                return ActivePet.Birthday;

            var today = DateOnly.FromDateTime(DateTime.Today);
            if (dob > today)
                return ActivePet.Birthday;

            var totalDays = today.DayNumber - dob.DayNumber;
            string ageText;

            if (totalDays < 14)
            {
                ageText = totalDays == 1 ? "1 day old" : $"{totalDays} days old";
            }
            else if (totalDays < 60)
            {
                var weeks = totalDays / 7;
                ageText = weeks == 1 ? "1 week old" : $"{weeks} weeks old";
            }
            else
            {
                var years = today.Year - dob.Year;
                var months = today.Month - dob.Month;
                if (today.Day < dob.Day) months--;
                if (months < 0)
                {
                    years--;
                    months += 12;
                }

                if (years <= 0)
                    ageText = months == 1 ? "1 month old" : $"{months} months old";
                else if (months == 0)
                    ageText = years == 1 ? "1 yr old" : $"{years} yrs old";
                else
                    ageText = $"{years} yr{(years > 1 ? "s" : "")}, {months} mo{(months > 1 ? "s" : "")}";
            }

            return $"{dob:yyyy-MM-dd} ({ageText})";
        }
    }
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
    public string VeterinarianName { get; set; } = string.Empty;
    public HealthRecordStatus Status { get; set; } = HealthRecordStatus.Upcoming;
    public string Notes { get; set; } = string.Empty;
}

/// <summary>
/// ViewModel for the printable Save-as-PDF Pet Health Record document.
/// </summary>
public class PrintHealthRecordViewModel
{
    public PetPassport Pet { get; set; } = new();
    public int ActivePetIndex { get; set; }
    public string OwnerName { get; set; } = string.Empty;
    public string AgeDisplay { get; set; } = string.Empty;
    public string CategoryFilter { get; set; } = "all";
    public string StatusFilter { get; set; } = "all";
    public string FilterSummary { get; set; } = "All health records";
    public List<HealthRecord> Records { get; set; } = new();
    public DateTime GeneratedAt { get; set; } = DateTime.Now;
}
