using PetKoYan.Models;
using PetKoYan.Models.Dtos;

namespace PetKoYan.Services.Contracts;

public interface ISupplyService
{
    Task<List<SupplyItem>> GetSuppliesForUserAsync(string userId);
    Task<ServiceResult<SupplyItem>> AddSupplyAsync(string userId, string name);
    Task<ServiceResult<SupplyItem>> UpdateStatusAsync(string userId, long itemId, SupplyStatus status);
    Task<ServiceResult<SupplyItem>> RenameSupplyAsync(string userId, long itemId, string newName);
    Task<ServiceResult> DeleteSupplyAsync(string userId, long itemId);
    Task<List<SupplyItem>> EnsureStarterSuppliesAsync(string userId);
}
