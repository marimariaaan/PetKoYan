using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetKoYan.Models;
using PetKoYan.Models.ViewModels;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Controllers;

/// <summary>
/// Powers the authenticated Pet Parent Home / Dashboard overview (<c>/Dashboard</c>).
/// Combines the pet passport flip-card pager (synced with a session cookie),
/// month-navigable Care Calendar, Supply List overview card, and read-only Health Record preview.
/// </summary>
[Authorize(Roles = nameof(UserRole.User))]
public class DashboardController : AppControllerBase
{
    private const string ActivePetCookieName = "PetKoYan.ActivePetIndex";

    private readonly IAuthService _authService;
    private readonly IPetPassportService _petService;
    private readonly ISupplyService _supplyService;

    public DashboardController(
        IAuthService authService,
        IPetPassportService petService,
        ISupplyService supplyService)
    {
        _authService = authService;
        _petService = petService;
        _supplyService = supplyService;
    }

    /// <summary>
    /// GET /Dashboard?petIndex=0&amp;year=2026&amp;month=12
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Index(int? petIndex = null, int? year = null, int? month = null)
    {
        var user = await PopulateAppShellAsync(_authService, "dashboard");
        if (user is null) return RedirectToAction("Index", "Auth");

        var pets = await _petService.GetPetsForUserAsync(CurrentUserId);
        var resolvedIndex = ResolveActivePetIndex(petIndex, pets.Count);
        var activePet = pets.Count > 0 ? pets[resolvedIndex] : null;

        var supplies = await _supplyService.GetSuppliesForUserAsync(CurrentUserId);

        var now = DateTime.Now;
        var calYear = year is >= 2000 and <= 2100 ? year.Value : now.Year;
        var calMonth = month is >= 1 and <= 12 ? month.Value : now.Month;

        var healthRecords = activePet?.HealthRecords ?? new List<HealthRecord>();
        var upcoming = healthRecords
            .Where(r => r.EffectiveStatus != HealthRecordStatus.Completed && r.AppointmentDate.HasValue)
            .OrderBy(r => r.AppointmentDate)
            .ToList();

        var vm = new DashboardViewModel
        {
            Pets = pets,
            ActivePetIndex = resolvedIndex,
            Supplies = supplies,
            Calendar = new CareCalendarViewModel
            {
                Year = calYear,
                Month = calMonth,
                ActivePetIndex = resolvedIndex,
                UpcomingRecords = upcoming
            },
            HealthCard = new HealthRecordCardViewModel
            {
                PetId = activePet?.Id ?? 0,
                ActivePetIndex = resolvedIndex,
                PetName = activePet?.Name ?? string.Empty,
                PetAnimalType = activePet?.AnimalType ?? string.Empty,
                PetBirthday = activePet?.Birthday ?? string.Empty,
                Records = healthRecords,
                Editable = false,
                IsEditing = false
            }
        };

        return View(vm);
    }

    private int ResolveActivePetIndex(int? requestedIndex, int petCount)
    {
        if (petCount <= 0)
        {
            Response.Cookies.Delete(ActivePetCookieName);
            return 0;
        }

        int rawIndex;
        if (requestedIndex.HasValue)
        {
            rawIndex = requestedIndex.Value;
        }
        else if (Request.Cookies.TryGetValue(ActivePetCookieName, out var stored) &&
                 int.TryParse(stored, out var parsedIndex))
        {
            rawIndex = parsedIndex;
        }
        else
        {
            rawIndex = 0;
        }

        var safeIndex = Math.Clamp(rawIndex, 0, petCount - 1);

        Response.Cookies.Append(
            ActivePetCookieName,
            safeIndex.ToString(),
            new CookieOptions
            {
                HttpOnly = true,
                IsEssential = true,
                SameSite = SameSiteMode.Lax,
                Expires = DateTimeOffset.UtcNow.AddDays(7)
            });

        return safeIndex;
    }
}
