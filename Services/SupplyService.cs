using Microsoft.EntityFrameworkCore;
using PetKoYan.Data;
using PetKoYan.Models;
using PetKoYan.Models.Dtos;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Services;

/// <summary>
/// Manages each user's pet supply inventory checklist (per-user CRUD,
/// validated status transitions, and default starter item seeding).
/// </summary>
public class SupplyService : ISupplyService
{
    public const int MaxNameLength = 160;

    private static readonly string[] Palette = { "coral", "sage", "teal", "yellow" };

    private static readonly (string Name, string Color)[] DefaultStarterTemplates =
    {
        ("Pet food", "coral"),
        ("Water bowl", "sage"),
        ("Collar and leash", "teal"),
        ("Pet shampoo", "yellow")
    };

    private readonly PetKoYanDbContext _db;

    public SupplyService(PetKoYanDbContext db)
    {
        _db = db;
    }

    public async Task<List<SupplyItem>> GetSuppliesForUserAsync(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return new List<SupplyItem>();
        }

        return await _db.SupplyItems
            .Where(s => s.UserId == userId)
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.Id)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<ServiceResult<SupplyItem>> AddSupplyAsync(string userId, string name)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return ServiceResult<SupplyItem>.Fail("A valid user session is required.");
        }

        var validationError = ValidateSupplyName(name, out var normalizedName);
        if (validationError is not null)
        {
            return ServiceResult<SupplyItem>.Fail(validationError);
        }

        var nextSortOrder = await _db.SupplyItems
            .Where(s => s.UserId == userId)
            .Select(s => (int?)s.SortOrder)
            .MaxAsync() is int maxOrder
                ? maxOrder + 1
                : 0;

        var existingCount = await _db.SupplyItems.CountAsync(s => s.UserId == userId);

        var item = new SupplyItem
        {
            UserId = userId,
            Name = normalizedName,
            Status = SupplyStatus.Needed,
            Color = Palette[existingCount % Palette.Length],
            SortOrder = nextSortOrder,
            UpdatedAt = DateTime.UtcNow
        };

        _db.SupplyItems.Add(item);
        await _db.SaveChangesAsync();
        return ServiceResult<SupplyItem>.Ok(item);
    }

    public async Task<ServiceResult<SupplyItem>> UpdateStatusAsync(string userId, long itemId, SupplyStatus status)
    {
        if (!Enum.IsDefined(typeof(SupplyStatus), status))
        {
            return ServiceResult<SupplyItem>.Fail("Unsupported supply status.");
        }

        var item = await FindOwnedItemAsync(userId, itemId);
        if (item is null)
        {
            return ServiceResult<SupplyItem>.Fail("Supply item not found.");
        }

        if (item.Status == status)
        {
            return ServiceResult<SupplyItem>.Ok(item);
        }

        item.Status = status;
        item.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return ServiceResult<SupplyItem>.Ok(item);
    }

    public async Task<ServiceResult<SupplyItem>> RenameSupplyAsync(string userId, long itemId, string newName)
    {
        var validationError = ValidateSupplyName(newName, out var normalizedName);
        if (validationError is not null)
        {
            return ServiceResult<SupplyItem>.Fail(validationError);
        }

        var item = await FindOwnedItemAsync(userId, itemId);
        if (item is null)
        {
            return ServiceResult<SupplyItem>.Fail("Supply item not found.");
        }

        if (string.Equals(item.Name, normalizedName, StringComparison.Ordinal))
        {
            return ServiceResult<SupplyItem>.Ok(item);
        }

        item.Name = normalizedName;
        item.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return ServiceResult<SupplyItem>.Ok(item);
    }

    public async Task<ServiceResult> DeleteSupplyAsync(string userId, long itemId)
    {
        var item = await FindOwnedItemAsync(userId, itemId);
        if (item is null)
        {
            return ServiceResult.Fail("Supply item not found.");
        }

        _db.SupplyItems.Remove(item);
        await _db.SaveChangesAsync();
        return ServiceResult.Ok();
    }

    /// <summary>
    /// Seeds default starter supply items if the user currently has no supplies.
    /// Returns the user's current list of supply items.
    /// </summary>
    public async Task<List<SupplyItem>> EnsureStarterSuppliesAsync(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return new List<SupplyItem>();
        }

        var existing = await GetSuppliesForUserAsync(userId);
        if (existing.Count > 0)
        {
            return existing;
        }

        var now = DateTime.UtcNow;
        var starterItems = DefaultStarterTemplates
            .Select((template, index) => new SupplyItem
            {
                UserId = userId,
                Name = template.Name,
                Status = SupplyStatus.Needed,
                Color = template.Color,
                SortOrder = index,
                UpdatedAt = now
            })
            .ToList();

        _db.SupplyItems.AddRange(starterItems);
        await _db.SaveChangesAsync();

        return starterItems;
    }

    public static string GetStatusDisplayLabel(SupplyStatus status) => status switch
    {
        SupplyStatus.Bought => "Bought",
        SupplyStatus.Low => "Running low",
        _ => "Needed"
    };

    private Task<SupplyItem?> FindOwnedItemAsync(string userId, long itemId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Task.FromResult<SupplyItem?>(null);
        }

        return _db.SupplyItems.FirstOrDefaultAsync(s => s.Id == itemId && s.UserId == userId);
    }

    private static string? ValidateSupplyName(string? rawName, out string normalizedName)
    {
        normalizedName = rawName?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(normalizedName))
        {
            return "Please enter a supply item name.";
        }

        if (normalizedName.Length > MaxNameLength)
        {
            return $"Supply item name must be {MaxNameLength} characters or fewer.";
        }

        return null;
    }
}
