using Microsoft.EntityFrameworkCore;
using PetKoYan.Data;
using PetKoYan.Models;
using PetKoYan.Models.Dtos;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Services;

/// <summary>
/// Manages each user's pet supply inventory checklist (add, rename, change status, remove).
/// </summary>
public class SupplyService : ISupplyService
{
    private static readonly string[] Palette = { "coral", "sage", "teal", "yellow" };

    private readonly PetKoYanDbContext _db;

    public SupplyService(PetKoYanDbContext db)
    {
        _db = db;
    }

    public Task<List<SupplyItem>> GetSuppliesForUserAsync(string userId)
    {
        return _db.SupplyItems
            .Where(s => s.UserId == userId)
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.Id)
            .ToListAsync();
    }

    public async Task<ServiceResult<SupplyItem>> AddSupplyAsync(string userId, string name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return ServiceResult<SupplyItem>.Fail("Please enter a supply item name.");
        }

        var count = await _db.SupplyItems.CountAsync(s => s.UserId == userId);
        var item = new SupplyItem
        {
            UserId = userId,
            Name = trimmed,
            Status = SupplyStatus.Needed,
            Color = Palette[count % Palette.Length],
            SortOrder = count,
            UpdatedAt = DateTime.UtcNow
        };

        _db.SupplyItems.Add(item);
        await _db.SaveChangesAsync();
        return ServiceResult<SupplyItem>.Ok(item);
    }

    public async Task<ServiceResult<SupplyItem>> UpdateStatusAsync(string userId, long itemId, SupplyStatus status)
    {
        var item = await _db.SupplyItems.FirstOrDefaultAsync(s => s.Id == itemId && s.UserId == userId);
        if (item is null)
        {
            return ServiceResult<SupplyItem>.Fail("Supply item not found.");
        }

        item.Status = status;
        item.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return ServiceResult<SupplyItem>.Ok(item);
    }

    public async Task<ServiceResult<SupplyItem>> RenameSupplyAsync(string userId, long itemId, string newName)
    {
        var trimmed = newName?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return ServiceResult<SupplyItem>.Fail("Item name cannot be empty.");
        }

        var item = await _db.SupplyItems.FirstOrDefaultAsync(s => s.Id == itemId && s.UserId == userId);
        if (item is null)
        {
            return ServiceResult<SupplyItem>.Fail("Supply item not found.");
        }

        item.Name = trimmed;
        item.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return ServiceResult<SupplyItem>.Ok(item);
    }

    public async Task<ServiceResult> DeleteSupplyAsync(string userId, long itemId)
    {
        var item = await _db.SupplyItems.FirstOrDefaultAsync(s => s.Id == itemId && s.UserId == userId);
        if (item is null)
        {
            return ServiceResult.Fail("Supply item not found.");
        }

        _db.SupplyItems.Remove(item);
        await _db.SaveChangesAsync();
        return ServiceResult.Ok();
    }
}
