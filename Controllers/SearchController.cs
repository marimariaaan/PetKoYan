using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Controllers;

/// <summary>
/// JSON endpoint backing the Topbar Global Search box (<c>GET /Search/Query?q=...</c>).
/// Returns matching Pet Passports, Health Records, Supply Items, and Map Places.
/// </summary>
[Authorize]
public class SearchController : AppControllerBase
{
    private readonly ISearchService _searchService;

    public SearchController(ISearchService searchService)
    {
        _searchService = searchService;
    }

    [HttpGet]
    public async Task<IActionResult> Query(string? q)
    {
        var results = await _searchService.SearchAsync(CurrentUserId, IsAdmin, q ?? string.Empty);
        return Json(results);
    }
}
