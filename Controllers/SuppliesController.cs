using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetKoYan.Models;
using PetKoYan.Models.ViewModels;
using PetKoYan.Services;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Controllers;

/// <summary>
/// Manages the user's pet Supply Checklist (<c>/Supplies</c>):
/// validated adding, status transitions (Needed / Bought / Running low),
/// transactional inline edit mode (rename, status, remove with full Cancel revert),
/// and default starter item seeding.
/// </summary>
[Authorize(Roles = nameof(UserRole.User))]
public class SuppliesController : AppControllerBase
{
    private readonly IAuthService _authService;
    private readonly ISupplyService _supplyService;

    public SuppliesController(IAuthService authService, ISupplyService supplyService)
    {
        _authService = authService;
        _supplyService = supplyService;
    }

    /// <summary>GET /Supplies?edit=false</summary>
    [HttpGet]
    public async Task<IActionResult> Index(bool edit = false)
    {
        var user = await PopulateAppShellAsync(_authService, "supplies");
        if (user is null) return RedirectToAction("Index", "Auth");

        var vm = await BuildViewModelAsync(edit);
        return View(vm);
    }

    /// <summary>POST /Supplies/Add — Validates and adds a new supply item with status Needed.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add([Bind(Prefix = "NewItem")] AddSupplyInputModel newItem)
    {
        var user = await PopulateAppShellAsync(_authService, "supplies");
        if (user is null) return RedirectToAction("Index", "Auth");

        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .FirstOrDefault() ?? "Please enter a valid supply item name.";

            var vm = await BuildViewModelAsync(isEditing: false, newItem: newItem, validationError: firstError);
            return View(nameof(Index), vm);
        }

        var result = await _supplyService.AddSupplyAsync(CurrentUserId, newItem.Name);
        if (!result.Succeeded)
        {
            var vm = await BuildViewModelAsync(isEditing: false, newItem: newItem, validationError: result.ErrorMessage);
            return View(nameof(Index), vm);
        }

        SetToast("success", $"Added \"{result.Data?.Name}\" to your supply list.");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>POST /Supplies/SetStatus — Immediately updates an item's status when viewing the checklist.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(long id, SupplyStatus status, bool edit = false)
    {
        var result = await _supplyService.UpdateStatusAsync(CurrentUserId, id, status);
        if (!result.Succeeded)
        {
            SetToast("error", result.ErrorMessage ?? "Could not update status.");
        }

        return RedirectToAction(nameof(Index), new { edit });
    }

    /// <summary>
    /// POST /Supplies/SaveEdits — Commits all staged inline edits (renames, status changes, and removals).
    /// Because edits are staged client-side until submission, clicking Cancel leaves the database untouched.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveEdits(List<SupplyEditItem>? items)
    {
        if (items is null || items.Count == 0)
        {
            return RedirectToAction(nameof(Index));
        }

        // Validate all non-deleted items first before applying any mutations
        foreach (var item in items.Where(i => !i.IsDeleted))
        {
            var trimmed = item.Name?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                var user = await PopulateAppShellAsync(_authService, "supplies");
                if (user is null) return RedirectToAction("Index", "Auth");

                var vm = await BuildViewModelAsync(isEditing: true, validationError: "Item name cannot be empty.");
                return View(nameof(Index), vm);
            }

            if (trimmed.Length > SupplyService.MaxNameLength)
            {
                var user = await PopulateAppShellAsync(_authService, "supplies");
                if (user is null) return RedirectToAction("Index", "Auth");

                var vm = await BuildViewModelAsync(
                    isEditing: true,
                    validationError: $"Supply item name must be {SupplyService.MaxNameLength} characters or fewer.");
                return View(nameof(Index), vm);
            }
        }

        foreach (var item in items)
        {
            if (item.IsDeleted)
            {
                await _supplyService.DeleteSupplyAsync(CurrentUserId, item.Id);
                continue;
            }

            await _supplyService.RenameSupplyAsync(CurrentUserId, item.Id, item.Name);
            await _supplyService.UpdateStatusAsync(CurrentUserId, item.Id, item.Status);
        }

        SetToast("success", "Supply list changes saved!");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>POST /Supplies/Delete — Removes a single supply item from the checklist.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(long id)
    {
        var result = await _supplyService.DeleteSupplyAsync(CurrentUserId, id);
        if (!result.Succeeded)
        {
            SetToast("error", result.ErrorMessage ?? "Could not remove supply item.");
        }
        else
        {
            SetToast("info", "Supply item removed.");
        }

        var remaining = await _supplyService.GetSuppliesForUserAsync(CurrentUserId);
        return RedirectToAction(nameof(Index), new { edit = remaining.Count > 0 });
    }

    /// <summary>POST /Supplies/SeedStarter — Seeds default starter supplies when the checklist is empty.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SeedStarter()
    {
        var items = await _supplyService.EnsureStarterSuppliesAsync(CurrentUserId);
        SetToast("success", $"Loaded {items.Count} starter pet essentials.");
        return RedirectToAction(nameof(Index));
    }

    private async Task<SuppliesViewModel> BuildViewModelAsync(
        bool isEditing,
        AddSupplyInputModel? newItem = null,
        string? validationError = null)
    {
        var items = await _supplyService.GetSuppliesForUserAsync(CurrentUserId);
        return new SuppliesViewModel
        {
            Items = items,
            IsEditing = isEditing && items.Count > 0,
            NewItem = newItem ?? new AddSupplyInputModel(),
            ValidationError = validationError
        };
    }
}
