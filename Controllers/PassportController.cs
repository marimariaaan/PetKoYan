using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PetKoYan.Models;
using PetKoYan.Models.ViewModels;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Controllers;

/// <summary>
/// Manages the multi-pet Passport &amp; Health Records feature (<c>/Passport</c>).
/// Supports switching pets, adding/removing pets, editing pet profile details,
/// uploading pet photos, and adding/editing/deleting vaccination &amp; vet records.
/// </summary>
[Authorize(Roles = nameof(UserRole.User))]
public class PassportController : AppControllerBase
{
    private readonly IAuthService _authService;
    private readonly IPetPassportService _petService;
    private readonly IMediaUploadService _mediaUpload;

    public PassportController(
        IAuthService authService,
        IPetPassportService petService,
        IMediaUploadService mediaUpload)
    {
        _authService = authService;
        _petService = petService;
        _mediaUpload = mediaUpload;
    }

    /// <summary>GET /Passport?petIndex=0&amp;editPet=false&amp;editHealth=false</summary>
    [HttpGet]
    public async Task<IActionResult> Index(int petIndex = 0, bool editPet = false, bool editHealth = false)
    {
        var user = await PopulateAppShellAsync(_authService, "passport");
        if (user is null) return RedirectToAction("Index", "Auth");

        var pets = await _petService.GetPetsForUserAsync(CurrentUserId);
        var safeIndex = Math.Clamp(petIndex, 0, Math.Max(0, pets.Count - 1));
        var activePet = pets[safeIndex];

        var vm = new PassportViewModel
        {
            Pets = pets,
            ActivePetIndex = safeIndex,
            IsEditingPet = editPet,
            IsEditingHealth = editHealth,
            HealthCard = new HealthRecordCardViewModel
            {
                PetId = activePet.Id,
                ActivePetIndex = safeIndex,
                Records = activePet.HealthRecords,
                Editable = true,
                IsEditing = editHealth
            }
        };

        return View(vm);
    }

    /// <summary>POST /Passport/CreatePet — Adds a new blank Pet Passport and jumps to it in edit mode.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreatePet()
    {
        var user = await _authService.GetByIdAsync(CurrentUserId);
        await _petService.CreatePetAsync(CurrentUserId, user?.OwnerName ?? string.Empty);

        var pets = await _petService.GetPetsForUserAsync(CurrentUserId);
        SetToast("success", "New pet passport created!");
        return RedirectToAction(nameof(Index), new { petIndex = pets.Count - 1, editPet = true });
    }

    /// <summary>POST /Passport/UpdatePet — Saves edited details for the selected pet.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdatePet(PetPassport pet, int petIndex = 0)
    {
        var result = await _petService.UpdatePetAsync(CurrentUserId, pet);
        if (!result.Succeeded)
        {
            SetToast("error", result.ErrorMessage ?? "Could not save pet details.");
        }
        else
        {
            SetToast("success", "Pet passport details saved!");
        }

        return RedirectToAction(nameof(Index), new { petIndex });
    }

    /// <summary>POST /Passport/UploadPhoto — Uploads a new pet photo and removes the old local file.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadPhoto(long petId, int petIndex, IFormFile? photo)
    {
        if (photo is null)
        {
            SetToast("error", "Please pick an image to upload.");
            return RedirectToAction(nameof(Index), new { petIndex, editPet = true });
        }

        var pets = await _petService.GetPetsForUserAsync(CurrentUserId);
        var currentPet = pets.FirstOrDefault(p => p.Id == petId);
        if (currentPet is null)
        {
            SetToast("error", "Pet passport not found.");
            return RedirectToAction(nameof(Index), new { petIndex });
        }

        var upload = await _mediaUpload.SaveImageAsync(photo);
        if (!upload.Succeeded || string.IsNullOrWhiteSpace(upload.Data))
        {
            SetToast("error", upload.ErrorMessage ?? "Photo upload failed.");
            return RedirectToAction(nameof(Index), new { petIndex, editPet = true });
        }

        var oldPhoto = currentPet.PhotoUrl;
        currentPet.PhotoUrl = upload.Data;
        await _petService.UpdatePetAsync(CurrentUserId, currentPet);
        await _mediaUpload.DeleteImageIfLocalAsync(oldPhoto);

        SetToast("success", "Pet photo updated!");
        return RedirectToAction(nameof(Index), new { petIndex, editPet = true });
    }

    /// <summary>POST /Passport/DeletePet — Deletes the selected pet passport and its health records.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePet(long petId, int petIndex = 0)
    {
        var result = await _petService.DeletePetAsync(CurrentUserId, petId);
        if (!result.Succeeded)
        {
            SetToast("error", result.ErrorMessage ?? "Unable to remove pet.");
            return RedirectToAction(nameof(Index), new { petIndex, editPet = true });
        }

        SetToast("info", "Pet passport removed.");
        return RedirectToAction(nameof(Index), new { petIndex = Math.Max(0, petIndex - 1) });
    }

    /// <summary>POST /Passport/AddHealthRecord — Appends a new blank health/vaccination record.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddHealthRecord(long petId, int petIndex = 0)
    {
        var result = await _petService.AddHealthRecordAsync(CurrentUserId, petId, new HealthRecord
        {
            Name = "New health record",
            Status = HealthRecordStatus.Upcoming
        });

        if (!result.Succeeded)
        {
            SetToast("error", result.ErrorMessage ?? "Could not add health record.");
        }

        return RedirectToAction(nameof(Index), new { petIndex, editHealth = true });
    }

    /// <summary>POST /Passport/UpdateHealthRecords — Saves all inline health record edits at once.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateHealthRecords(
        int petIndex,
        List<HealthRecordEditItem>? records)
    {
        if (records is not null)
        {
            foreach (var item in records)
            {
                DateOnly? parsedDate = null;
                if (!string.IsNullOrWhiteSpace(item.AppointmentDate) &&
                    DateOnly.TryParse(item.AppointmentDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
                {
                    parsedDate = d;
                }

                await _petService.UpdateHealthRecordAsync(CurrentUserId, new HealthRecord
                {
                    Id = item.Id,
                    Name = item.Name,
                    AppointmentDate = parsedDate,
                    Provider = item.Provider,
                    Status = item.Status
                });
            }
        }

        SetToast("success", "Health records saved!");
        return RedirectToAction(nameof(Index), new { petIndex });
    }

    /// <summary>POST /Passport/DeleteHealthRecord — Deletes a single vaccination/appointment record.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteHealthRecord(long recordId, int petIndex = 0)
    {
        var result = await _petService.DeleteHealthRecordAsync(CurrentUserId, recordId);
        if (!result.Succeeded)
        {
            SetToast("error", result.ErrorMessage ?? "Could not delete health record.");
        }
        else
        {
            SetToast("info", "Health record deleted.");
        }

        return RedirectToAction(nameof(Index), new { petIndex, editHealth = true });
    }
}
