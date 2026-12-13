using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetKoYan.Models;
using PetKoYan.Models.ViewModels;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Controllers;

/// <summary>
/// Manages the user's pet Supply Checklist (<c>/Supplies</c>):
/// adding items, switching statuses (Needed / Bought / Running low), bulk renaming, and deleting.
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

        var items = await _supplyService.GetSuppliesForUserAsync(CurrentUserId);
        var vm = new SuppliesViewModel
        {
            Items = items,
            IsEditing = edit
        };

        return View(vm);
    }

    /// <summary>POST /Supplies/Add — Adds a new supply item with status Needed.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(string name)
    {
        var result = await _supplyService.AddSupplyAsync(CurrentUserId, name);
        if (!result.Succeeded)
        {
            SetToast("error", result.ErrorMessage ?? "Could not add supply item.");
        }
        else
        {
            SetToast("success", $"Added \"{result.Data?.Name}\" to your supply list.");
        }

        return RedirectToAction(nameof(Index));
    }

    /// <summary>POST /Supplies/SetStatus — Updates an item's status (Needed, Bought, or Low).</summary>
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

    /// <summary>POST /Supplies/SaveRenames — Saves all renamed supply items when exiting edit mode.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveRenames(List<SupplyRenameItem>? items)
    {
        if (items is not null)
        {
            foreach (var item in items)
            {
                if (!string.IsNullOrWhiteSpace(item.Name))
                {
                    await _supplyService.RenameSupplyAsync(CurrentUserId, item.Id, item.Name);
                }
            }
        }

        SetToast("success", "Supply list changes saved!");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>POST /Supplies/Delete — Removes a supply item from the checklist.</summary>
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

        return RedirectToAction(nameof(Index), new { edit = true });
    }
}
