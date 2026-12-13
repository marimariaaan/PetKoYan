using Microsoft.EntityFrameworkCore;
using PetKoYan.Data;
using PetKoYan.Models;
using PetKoYan.Models.Dtos;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Services;

/// <summary>
/// Powers the Topbar Global Search box by searching across Pet Passports,
/// Health Records, Supply Items, and Pet-Friendly Places in one query.
/// </summary>
public class SearchService : ISearchService
{
    private readonly PetKoYanDbContext _db;

    public SearchService(PetKoYanDbContext db)
    {
        _db = db;
    }

    public async Task<List<SearchResultItem>> SearchAsync(string userId, bool isAdmin, string query)
    {
        var q = query?.Trim().ToLowerInvariant() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(q))
        {
            return new List<SearchResultItem>();
        }

        var results = new List<SearchResultItem>();

        // Regular users search their own Pets, Health Records, and Supplies
        if (!isAdmin)
        {
            var pets = await _db.Pets
                .Where(p => p.UserId == userId)
                .Include(p => p.HealthRecords)
                .OrderBy(p => p.Id)
                .AsNoTracking()
                .ToListAsync();

            for (int i = 0; i < pets.Count; i++)
            {
                var p = pets[i];
                var matches = new List<(string Label, string Value)>();

                void Check(string label, string? val)
                {
                    if (!string.IsNullOrWhiteSpace(val) && val.ToLowerInvariant().Contains(q))
                        matches.Add((label, val));
                }

                Check("Name", p.Name);
                Check("Animal type", p.AnimalType);
                Check("Breed", p.Breed);
                Check("Birthday", p.Birthday);
                Check("Pet parent", p.PetParent);
                Check("Weight", p.CurrentWeight);
                Check("Allergies", p.Allergies);

                foreach (var hr in p.HealthRecords)
                {
                    Check("Health record", hr.Name);
                    Check("Clinic", hr.Provider);
                }

                if (matches.Count > 0)
                {
                    var title = string.IsNullOrWhiteSpace(p.Name) ? $"Pet {i + 1}" : p.Name;
                    var detail = string.Join(" · ", matches.Take(2).Select(m => $"{m.Label}: {m.Value}"));
                    results.Add(new SearchResultItem(
                        Id: $"pet-{p.Id}",
                        Category: "Pet Passport",
                        Title: title,
                        Detail: detail,
                        TargetUrl: $"/Passport?petIndex={i}",
                        PetIndex: i));
                }
            }

            var supplies = await _db.SupplyItems
                .Where(s => s.UserId == userId && s.Name.ToLower().Contains(q))
                .OrderBy(s => s.SortOrder)
                .AsNoTracking()
                .Take(6)
                .ToListAsync();

            foreach (var item in supplies)
            {
                var statusLabel = item.Status == SupplyStatus.Low
                    ? "Running low"
                    : item.Status.ToString();
                results.Add(new SearchResultItem(
                    Id: $"supply-{item.Id}",
                    Category: "Supply List",
                    Title: item.Name,
                    Detail: $"Status: {statusLabel}",
                    TargetUrl: "/Supplies"));
            }
        }

        // Both Users and Admins can search Pet-Friendly Places
        var places = await _db.Places
            .Where(p => p.Name.ToLower().Contains(q) || p.Address.ToLower().Contains(q))
            .OrderBy(p => p.Id)
            .AsNoTracking()
            .Take(6)
            .ToListAsync();

        foreach (var place in places)
        {
            results.Add(new SearchResultItem(
                Id: $"place-{place.Id}",
                Category: "Map",
                Title: place.Name,
                Detail: string.IsNullOrWhiteSpace(place.Address) ? place.Type.ToString() : place.Address,
                TargetUrl: $"/Directory?selectedId={place.Id}"));
        }

        return results;
    }
}
