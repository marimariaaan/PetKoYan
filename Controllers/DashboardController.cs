using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetKoYan.Models;
using PetKoYan.Models.ViewModels;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Controllers;

/// <summary>
/// Powers the authenticated Pet Parent Home / Dashboard overview (<c>/Dashboard</c>).
/// Combines the pet passport flip-card pager, month-navigable Care Calendar,
/// Supply List summary, and Health Record preview into a single <see cref="DashboardViewModel"/>.
/// </summary>
[Authorize(Roles = nameof(UserRole.User))]
public class DashboardController : AppControllerBase
{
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
    public async Task<IActionResult> Index(int petIndex = 0, int? year = null, int? month = null)
    {
        var user = await PopulateAppShellAsync(_authService, "dashboard");
        if (user is null) return RedirectToAction("Index", "Auth");

        var pets = await _petService.GetPetsForUserAsync(CurrentUserId);
        var safeIndex = Math.Clamp(petIndex, 0, Math.Max(0, pets.Count - 1));
        var activePet = pets[safeIndex];
        var supplies = await _supplyService.GetSuppliesForUserAsync(CurrentUserId);

        var now = DateTime.Now;
        var calYear = year is >= 2000 and <= 2100 ? year.Value : now.Year;
        var calMonth = month is >= 1 and <= 12 ? month.Value : now.Month;

        var upcoming = activePet.HealthRecords
            .Where(r => r.Status == HealthRecordStatus.Upcoming && r.AppointmentDate.HasValue)
            .OrderBy(r => r.AppointmentDate)
            .ToList();

        var vm = new DashboardViewModel
        {
            Pets = pets,
            ActivePetIndex = safeIndex,
            Supplies = supplies,
            Calendar = new CareCalendarViewModel
            {
                Year = calYear,
                Month = calMonth,
                ActivePetIndex = safeIndex,
                UpcomingRecords = upcoming
            },
            HealthCard = new HealthRecordCardViewModel
            {
                PetId = activePet.Id,
                ActivePetIndex = safeIndex,
                Records = activePet.HealthRecords,
                Editable = false,
                IsEditing = false
            }
        };

        return View(vm);
    }
}
