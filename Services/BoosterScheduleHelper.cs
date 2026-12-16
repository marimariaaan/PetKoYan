using System.Globalization;
using System.Text.RegularExpressions;

namespace PetKoYan.Services;

/// <summary>
/// Computes age-aware vaccination / booster next-due-date suggestions based on a pet's
/// birthday (or approximate age string), animal type, vaccine name, and shot date.
/// Always intended as a helpful starting point that pet parents can override to match their vet's card.
/// </summary>
public static partial class BoosterScheduleHelper
{
    public sealed record BoosterSuggestion(
        DateOnly SuggestedDate,
        string IntervalCode,
        string ReasonLabel,
        string SuggestedBoosterName);

    /// <summary>
    /// Parses either an ISO date (yyyy-MM-dd) or approximate age text (e.g. "10 weeks", "4 months", "2 years")
    /// into the pet's approximate age in weeks as of <paramref name="asOfDate"/>.
    /// Returns null if age cannot be determined.
    /// </summary>
    public static int? EstimateAgeInWeeks(string? birthdayOrAge, DateOnly asOfDate)
    {
        if (string.IsNullOrWhiteSpace(birthdayOrAge))
            return null;

        var raw = birthdayOrAge.Trim();

        if (DateOnly.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dob) ||
            DateOnly.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out dob))
        {
            var days = asOfDate.DayNumber - dob.DayNumber;
            return days >= 0 ? days / 7 : 0;
        }

        // Parse approximate age strings like "~10 weeks", "4 months", "1.5 yrs", "6 mos"
        var match = ApproximateAgeRegex().Match(raw);
        if (!match.Success)
            return null;

        if (!double.TryParse(match.Groups[1].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) || value < 0)
            return null;

        var unit = match.Groups[2].Value.ToLowerInvariant();
        return unit switch
        {
            var u when u.StartsWith("d") => (int)Math.Floor(value / 7.0),
            var u when u.StartsWith("w") => (int)Math.Round(value),
            var u when u.StartsWith("m") => (int)Math.Round(value * 4.345),
            var u when u.StartsWith("y") => (int)Math.Round(value * 52.14),
            _ => null
        };
    }

    /// <summary>
    /// Returns an age-aware booster recommendation for a given shot.
    /// </summary>
    public static BoosterSuggestion SuggestNextBooster(
        string? animalType,
        string? birthdayOrAge,
        string? vaccineName,
        DateOnly? shotDate)
    {
        var baseDate = shotDate ?? DateOnly.FromDateTime(DateTime.Today);
        var ageWeeks = EstimateAgeInWeeks(birthdayOrAge, baseDate);
        var name = (vaccineName ?? string.Empty).Trim();
        var lowerName = name.ToLowerInvariant();
        var species = (animalType ?? string.Empty).Trim();
        var lowerSpecies = species.ToLowerInvariant();

        var isPuppyOrKitten = ageWeeks.HasValue && ageWeeks.Value < 16;
        var isVeryYoung = ageWeeks.HasValue && ageWeeks.Value < 12;
        var isJunior = ageWeeks.HasValue && ageWeeks.Value >= 12 && ageWeeks.Value < 26;
        var youngLabel = lowerSpecies.Contains("cat") ? "kitten" : "puppy";

        string intervalCode;
        string reason;

        if (lowerName.Contains("rabies"))
        {
            intervalCode = "1y";
            reason = "Annual anti-rabies booster (+1 yr)";
        }
        else if (lowerName.Contains("deworm") || lowerName.Contains("worm"))
        {
            if (isVeryYoung)
            {
                intervalCode = "2w";
                reason = $"Young {youngLabel} deworming (+2 wks)";
            }
            else if (isJunior)
            {
                intervalCode = "1m";
                reason = $"Junior {youngLabel} deworming (+1 mo)";
            }
            else
            {
                intervalCode = "3m";
                reason = "Adult deworming (+3 mos)";
            }
        }
        else if (lowerName.Contains("bravecto"))
        {
            intervalCode = "3m";
            reason = "Tick & flea preventive (+3 mos)";
        }
        else if (lowerName.Contains("flea") || lowerName.Contains("tick") ||
                 lowerName.Contains("heartworm") || lowerName.Contains("nexgard") ||
                 lowerName.Contains("simparica"))
        {
            intervalCode = "1m";
            reason = "Monthly preventive (+1 mo)";
        }
        else if (lowerName.Contains("5-in-1") || lowerName.Contains("5 in 1") ||
                 lowerName.Contains("6-in-1") || lowerName.Contains("6 in 1") ||
                 lowerName.Contains("8-in-1") || lowerName.Contains("8 in 1") ||
                 lowerName.Contains("4-in-1") || lowerName.Contains("4 in 1") ||
                 lowerName.Contains("3-in-1") || lowerName.Contains("3 in 1") ||
                 lowerName.Contains("dhpp") || lowerName.Contains("dapp") ||
                 lowerName.Contains("parvo") || lowerName.Contains("distemper") ||
                 lowerName.Contains("fvrcp") || lowerName.Contains("tricat"))
        {
            if (isPuppyOrKitten)
            {
                intervalCode = "3w";
                reason = $"Under 16 wks {youngLabel} series (+3 wks)";
            }
            else
            {
                intervalCode = "1y";
                reason = ageWeeks.HasValue
                    ? "Adult annual booster (+1 yr)"
                    : "Annual booster (+1 yr — set birthday for puppy/kitten schedule)";
            }
        }
        else
        {
            if (isPuppyOrKitten)
            {
                intervalCode = "3w";
                reason = $"Young {youngLabel} follow-up (+3 wks)";
            }
            else
            {
                intervalCode = "1y";
                reason = "Standard annual follow-up (+1 yr)";
            }
        }

        var suggestedDate = ApplyInterval(baseDate, intervalCode);
        var boosterName = string.IsNullOrWhiteSpace(name)
            ? "Vaccine Booster"
            : (name.Contains("booster", StringComparison.OrdinalIgnoreCase) ? name : $"{name} (Booster)");

        return new BoosterSuggestion(suggestedDate, intervalCode, reason, boosterName);
    }

    public static DateOnly ApplyInterval(DateOnly baseDate, string? intervalCode) =>
        (intervalCode ?? "1y").ToLowerInvariant() switch
        {
            "2w" => baseDate.AddDays(14),
            "3w" => baseDate.AddDays(21),
            "4w" => baseDate.AddDays(28),
            "1m" => baseDate.AddMonths(1),
            "3m" => baseDate.AddMonths(3),
            "6m" => baseDate.AddMonths(6),
            "1y" => baseDate.AddYears(1),
            _ => baseDate.AddYears(1)
        };

    /// <summary>
    /// Classifies a health record by name into a filterable category:
    /// "deworming", "vaccine", "preventive", or "other".
    /// </summary>
    public static string ClassifyRecordCategory(string? name)
    {
        var lower = (name ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(lower)) return "other";

        if (lower.Contains("deworm") || lower.Contains("worm") || lower.Contains("anthelmintic"))
            return "deworming";

        if (lower.Contains("flea") || lower.Contains("tick") || lower.Contains("heartworm") ||
            lower.Contains("bravecto") || lower.Contains("nexgard") || lower.Contains("simparica") ||
            lower.Contains("preventive"))
            return "preventive";

        if (lower.Contains("rabies") || lower.Contains("vaccin") || lower.Contains("vax") ||
            lower.Contains("shot") || lower.Contains("booster") ||
            lower.Contains("5-in-1") || lower.Contains("5 in 1") ||
            lower.Contains("6-in-1") || lower.Contains("6 in 1") ||
            lower.Contains("8-in-1") || lower.Contains("8 in 1") ||
            lower.Contains("4-in-1") || lower.Contains("4 in 1") ||
            lower.Contains("3-in-1") || lower.Contains("3 in 1") ||
            lower.Contains("dhpp") || lower.Contains("dapp") ||
            lower.Contains("parvo") || lower.Contains("distemper") ||
            lower.Contains("fvrcp") || lower.Contains("tricat") ||
            lower.Contains("bordetella") || lower.Contains("kennel") ||
            lower.Contains("lepto"))
            return "vaccine";

        return "other";
    }

    [GeneratedRegex(@"(\d+(?:\.\d+)?)\s*(days?|d|weeks?|wks?|w|months?|mos?|m|years?|yrs?|y)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ApproximateAgeRegex();
}
