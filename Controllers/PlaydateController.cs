using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetKoYan.Models;
using PetKoYan.Models.ViewModels;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Controllers;

/// <summary>
/// Powers the localized, swipe-based Playdate Matcher (<c>/Playdate</c>) to connect pets
/// with similar energy levels, sizes, breeds, and neighborhoods for park meetups.
/// </summary>
[Authorize(Roles = nameof(UserRole.User))]
public class PlaydateController : AppControllerBase
{
    private readonly IAuthService _authService;
    private readonly IPetPassportService _petService;
    private readonly IPlaydateService _playdateService;

    public PlaydateController(
        IAuthService authService,
        IPetPassportService petService,
        IPlaydateService playdateService)
    {
        _authService = authService;
        _petService = petService;
        _playdateService = playdateService;
    }

    /// <summary>GET /Playdate?petIndex=0&amp;tab=discover&amp;energy=&amp;size=&amp;area=&amp;breed=</summary>
    [HttpGet]
    public async Task<IActionResult> Index(
        int petIndex = 0,
        string tab = "discover",
        PetEnergyLevel? energy = null,
        PetSize? size = null,
        string? area = null,
        string? breed = null)
    {
        var user = await PopulateAppShellAsync(_authService, "playdate");
        if (user is null) return RedirectToAction("Index", "Auth");

        var myPets = await _petService.GetPetsForUserAsync(CurrentUserId);
        var safeIndex = Math.Clamp(petIndex, 0, Math.Max(0, myPets.Count - 1));
        var activePet = myPets[safeIndex];

        var candidates = await _playdateService.GetDiscoveryCandidatesAsync(
            CurrentUserId, activePet.Id, energy, size, area, breed);
        var matches = await _playdateService.GetMatchesAsync(CurrentUserId, activePet.Id);

        var vm = new PlaydateViewModel
        {
            MyPets = myPets,
            ActivePetIndex = safeIndex,
            Candidates = candidates,
            Matches = matches,
            EnergyFilter = energy,
            SizeFilter = size,
            AreaFilter = string.IsNullOrWhiteSpace(area) ? "all" : area.Trim(),
            BreedQuery = breed?.Trim() ?? string.Empty,
            ActiveTab = tab is "matches" or "profile" ? tab : "discover"
        };

        return View(vm);
    }

    /// <summary>POST /Playdate/Swipe — Records a Pass or Like swipe (supports AJAX or standard POST).</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Swipe(long fromPetId, long toPetId, bool isLike, int petIndex = 0)
    {
        var isAjax = string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);
        var result = await _playdateService.RecordSwipeAsync(CurrentUserId, fromPetId, toPetId, isLike);

        if (!result.Succeeded || result.Data is null)
        {
            if (isAjax) return BadRequest(new { ok = false, error = result.ErrorMessage ?? "Could not record swipe." });
            SetToast("error", result.ErrorMessage ?? "Could not record swipe.");
            return RedirectToAction(nameof(Index), new { petIndex });
        }

        if (isAjax)
        {
            return Ok(new
            {
                ok = true,
                isMutualMatch = result.Data.IsMutualMatch,
                matchedPetName = result.Data.MatchedPetName,
                matchedOwnerUsername = result.Data.MatchedOwnerUsername,
                matchedArea = result.Data.MatchedArea
            });
        }

        if (result.Data.IsMutualMatch)
        {
            SetToast("success", $"It's a Playdate Match with {result.Data.MatchedPetName} (@{result.Data.MatchedOwnerUsername})!");
        }

        return RedirectToAction(nameof(Index), new { petIndex });
    }

    /// <summary>POST /Playdate/SaveProfile — Updates the active pet's energy, size, area, and playdate bio.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveProfile(
        long petId,
        int petIndex,
        PetEnergyLevel energyLevel,
        PetSize size,
        string? area,
        string? playdateBio,
        bool isOpenForPlaydates = false)
    {
        var result = await _playdateService.UpdatePlaydateProfileAsync(
            CurrentUserId, petId, energyLevel, size, area ?? string.Empty, playdateBio ?? string.Empty, isOpenForPlaydates);

        if (!result.Succeeded)
        {
            SetToast("error", result.ErrorMessage ?? "Could not save playdate profile.");
            return RedirectToAction(nameof(Index), new { petIndex, tab = "profile" });
        }

        SetToast("success", "Playdate profile updated!");
        return RedirectToAction(nameof(Index), new { petIndex, tab = "discover" });
    }

    /// <summary>POST /Playdate/ResetPasses — Brings back previously passed pets into the swipe deck.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPasses(long fromPetId, int petIndex = 0)
    {
        await _playdateService.ResetPassesAsync(CurrentUserId, fromPetId);
        SetToast("info", "Passed pets are back in your discovery deck!");
        return RedirectToAction(nameof(Index), new { petIndex, tab = "discover" });
    }

    /// <summary>POST /Playdate/Unmatch — Removes a mutual playdate match.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Unmatch(long fromPetId, long otherPetId, int petIndex = 0)
    {
        await _playdateService.UnmatchAsync(CurrentUserId, fromPetId, otherPetId);
        SetToast("info", "Match removed.");
        return RedirectToAction(nameof(Index), new { petIndex, tab = "matches" });
    }
}
