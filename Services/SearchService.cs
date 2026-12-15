using Microsoft.EntityFrameworkCore;
using PetKoYan.Data;
using PetKoYan.Models;
using PetKoYan.Models.Dtos;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Services;

/// <summary>
/// Strongly typed search category identifiers shared across the search service and UI.
/// </summary>
public static class SearchCategories
{
    public const string Pets = "Pets";
    public const string HealthRecords = "Health Records";
    public const string Supplies = "Supplies";
    public const string Places = "Places";
}

/// <summary>
/// Powers the Topbar Global Search box by searching across:
///   1. The user's Pet Passports
///   2. The user's Pet Health Records
///   3. The user's Supply Checklist Items
///   4. Pet-Friendly Places (available to both regular users and admins)
/// Enforces strict per-user and admin role scoping.
/// </summary>
public class SearchService : ISearchService
{
    private const int MaxResultsPerCategory = 6;

    private readonly PetKoYanDbContext _db;

    public SearchService(PetKoYanDbContext db)
    {
        _db = db;
    }

    public async Task<List<SearchResultItem>> SearchAsync(string userId, bool isAdmin, string query)
    {
        var normalizedQuery = query?.Trim().ToLowerInvariant() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedQuery))
        {
            return new List<SearchResultItem>();
        }

        var results = new List<SearchResultItem>();

        // Regular users search their own Pets, Health Records, and Supplies
        if (!isAdmin && !string.IsNullOrWhiteSpace(userId))
        {
            await AppendPetAndHealthResultsAsync(userId, normalizedQuery, results);
            await AppendSupplyResultsAsync(userId, normalizedQuery, results);
        }

        // Both regular users and admins can search Pet-Friendly Places
        await AppendPlaceResultsAsync(normalizedQuery, results);

        return results;
    }

    private async Task AppendPetAndHealthResultsAsync(
        string userId,
        string normalizedQuery,
        List<SearchResultItem> results)
    {
        var pets = await _db.Pets
            .Where(p => p.UserId == userId)
            .Include(p => p.HealthRecords)
            .OrderBy(p => p.Id)
            .AsNoTracking()
            .ToListAsync();

        var petMatchesCount = 0;
        var healthMatchesCount = 0;

        for (int i = 0; i < pets.Count; i++)
        {
            var pet = pets[i];
            var petDisplayName = string.IsNullOrWhiteSpace(pet.Name) ? $"Pet {i + 1}" : pet.Name;

            if (petMatchesCount < MaxResultsPerCategory)
            {
                var petMatchedFields = CollectPetMatches(pet, normalizedQuery);
                if (petMatchedFields.Count > 0)
                {
                    var detail = string.Join(" · ", petMatchedFields.Take(2).Select(m => $"{m.Label}: {m.Value}"));
                    results.Add(new SearchResultItem(
                        Id: $"pet-{pet.Id}",
                        Category: SearchCategories.Pets,
                        Title: petDisplayName,
                        Detail: detail,
                        TargetUrl: $"/Passport?petIndex={i}",
                        PetIndex: i));
                    petMatchesCount++;
                }
            }

            if (healthMatchesCount < MaxResultsPerCategory)
            {
                foreach (var record in pet.HealthRecords.OrderByDescending(r => r.AppointmentDate).ThenBy(r => r.Id))
                {
                    if (healthMatchesCount >= MaxResultsPerCategory)
                    {
                        break;
                    }

                    if (!MatchesHealthRecord(record, petDisplayName, normalizedQuery))
                    {
                        continue;
                    }

                    results.Add(new SearchResultItem(
                        Id: $"health-{record.Id}",
                        Category: SearchCategories.HealthRecords,
                        Title: record.Name,
                        Detail: BuildHealthRecordDetail(petDisplayName, record),
                        TargetUrl: $"/Passport?petIndex={i}#health-record",
                        PetIndex: i));
                    healthMatchesCount++;
                }
            }
        }
    }

    private async Task AppendSupplyResultsAsync(
        string userId,
        string normalizedQuery,
        List<SearchResultItem> results)
    {
        var supplies = await _db.SupplyItems
            .Where(s => s.UserId == userId)
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.Id)
            .AsNoTracking()
            .ToListAsync();

        var matchedSupplies = supplies
            .Where(item =>
                ContainsIgnoreCase(item.Name, normalizedQuery) ||
                ContainsIgnoreCase(SupplyService.GetStatusDisplayLabel(item.Status), normalizedQuery) ||
                ContainsIgnoreCase(item.Status.ToString(), normalizedQuery))
            .Take(MaxResultsPerCategory);

        foreach (var item in matchedSupplies)
        {
            var statusLabel = SupplyService.GetStatusDisplayLabel(item.Status);
            results.Add(new SearchResultItem(
                Id: $"supply-{item.Id}",
                Category: SearchCategories.Supplies,
                Title: item.Name,
                Detail: $"Status: {statusLabel}",
                TargetUrl: "/Supplies"));
        }
    }

    private async Task AppendPlaceResultsAsync(
        string normalizedQuery,
        List<SearchResultItem> results)
    {
        var places = await _db.Places
            .OrderBy(p => p.Id)
            .AsNoTracking()
            .ToListAsync();

        var matchedPlaces = places
            .Where(place =>
                ContainsIgnoreCase(place.Name, normalizedQuery) ||
                ContainsIgnoreCase(place.Address, normalizedQuery) ||
                ContainsIgnoreCase(place.Info, normalizedQuery) ||
                ContainsIgnoreCase(place.Type.ToString(), normalizedQuery))
            .Take(MaxResultsPerCategory);

        foreach (var place in matchedPlaces)
        {
            var detail = string.IsNullOrWhiteSpace(place.Address)
                ? place.Type.ToString()
                : $"{place.Type} · {place.Address}";

            results.Add(new SearchResultItem(
                Id: $"place-{place.Id}",
                Category: SearchCategories.Places,
                Title: place.Name,
                Detail: detail,
                TargetUrl: $"/Directory?selectedId={place.Id}"));
        }
    }

    private static List<(string Label, string Value)> CollectPetMatches(PetPassport pet, string normalizedQuery)
    {
        var matches = new List<(string Label, string Value)>();

        void Check(string label, string? value)
        {
            if (ContainsIgnoreCase(value, normalizedQuery))
            {
                matches.Add((label, value!.Trim()));
            }
        }

        Check("Name", pet.Name);
        Check("Animal type", pet.AnimalType);
        Check("Breed", pet.Breed);
        Check("Birthday", pet.Birthday);
        Check("Pet parent", pet.PetParent);
        Check("Weight", pet.CurrentWeight);
        Check("Allergies", pet.Allergies);
        Check("Notes", pet.Notes);

        return matches;
    }

    private static bool MatchesHealthRecord(HealthRecord record, string petName, string normalizedQuery)
    {
        var dateText = record.AppointmentDate?.ToString("yyyy-MM-dd");
        return ContainsIgnoreCase(record.Name, normalizedQuery)
            || ContainsIgnoreCase(record.Provider, normalizedQuery)
            || ContainsIgnoreCase(record.Notes, normalizedQuery)
            || ContainsIgnoreCase(record.EffectiveStatus.ToString(), normalizedQuery)
            || ContainsIgnoreCase(dateText, normalizedQuery)
            || ContainsIgnoreCase(petName, normalizedQuery);
    }

    private static string BuildHealthRecordDetail(string petName, HealthRecord record)
    {
        var parts = new List<string> { petName };

        if (!string.IsNullOrWhiteSpace(record.Provider))
        {
            parts.Add(record.Provider.Trim());
        }

        if (record.AppointmentDate.HasValue)
        {
            parts.Add(record.AppointmentDate.Value.ToString("MMM d, yyyy"));
        }

        parts.Add(record.EffectiveStatus.ToString());
        return string.Join(" · ", parts);
    }

    private static bool ContainsIgnoreCase(string? source, string normalizedQuery)
    {
        return !string.IsNullOrWhiteSpace(source)
            && source.Contains(normalizedQuery, StringComparison.OrdinalIgnoreCase);
    }
}
