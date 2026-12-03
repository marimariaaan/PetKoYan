using PetKoYan.Models.Dtos;

namespace PetKoYan.Services.Contracts;

public interface ISearchService
{
    Task<List<SearchResultItem>> SearchAsync(string userId, bool isAdmin, string query);
}
