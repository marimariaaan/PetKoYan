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

/// <summary>POST /Passport/UpdatePet — Saves edited details and optional new photo for the selected pet.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdatePet(
        PetPassport pet,
        IFormFile? photo,
        string? WeightValue,
        string? WeightUnit,
        int petIndex = 0)
    {
        var user = await _authService.GetByIdAsync(CurrentUserId);
        if (user is null) return RedirectToAction("Index", "Auth");

        var pets = await _petService.GetPetsForUserAsync(CurrentUserId);
        var existingPet = pets.FirstOrDefault(p => p.Id == pet.Id);
        if (existingPet is null)
        {
            SetToast("error", "Pet passport not found.");
            return RedirectToAction(nameof(Index), new { petIndex });
        }

        // 1. Required fields: AnimalType (1-40 chars) & server-enforced PetParent
        pet.AnimalType = pet.AnimalType?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(pet.AnimalType))
        {
            SetToast("error", "Animal type is required.");
            return RedirectToAction(nameof(Index), new { petIndex, editPet = true });
        }

        pet.PetParent = user.OwnerName;
        pet.Name = pet.Name?.Trim() ?? string.Empty;
        pet.Breed = pet.Breed?.Trim() ?? string.Empty;
        pet.Notes = pet.Notes?.Trim() ?? string.Empty;
        pet.PhotoUrl = existingPet.PhotoUrl;

        // 2. Birthday or Approximate Age validation (optional)
        pet.Birthday = pet.Birthday?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(pet.Birthday))
        {
            if (DateOnly.TryParseExact(pet.Birthday, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dob))
            {
                if (dob < new DateOnly(1900, 1, 1) || dob > DateOnly.FromDateTime(DateTime.Today))
                {
                    SetToast("error", "Birthday must be a valid date between 01/01/1900 and today.");
                    return RedirectToAction(nameof(Index), new { petIndex, editPet = true });
                }
                pet.Birthday = dob.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
            // Otherwise keep the user's free-text approximate age (e.g., "10 months")
        }

        // 3. Weight validation: optional, numeric 0.01 - 1000 + kg/lbs unit
        if (!string.IsNullOrWhiteSpace(WeightValue))
        {
            if (!decimal.TryParse(WeightValue, NumberStyles.Number, CultureInfo.InvariantCulture, out var numericWeight) ||
                numericWeight < 0.01m || numericWeight > 1000m)
            {
                SetToast("error", "Weight must be between 0.01 and 1000.");
                return RedirectToAction(nameof(Index), new { petIndex, editPet = true });
            }

            var unit = WeightUnit == "lbs" ? "lbs" : "kg";
            pet.CurrentWeight = $"{numericWeight:0.##} {unit}";
        }
        else
        {
            pet.CurrentWeight = string.Empty;
        }

        // 4. Normalize comma-separated allergies
        if (!string.IsNullOrWhiteSpace(pet.Allergies))
        {
            var cleaned = pet.Allergies
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase);
            pet.Allergies = string.Join(", ", cleaned);
        }

        // 5. Optional photo upload (only committed if DB update succeeds)
        string? newPhotoUrl = null;
        string oldPhotoUrl = existingPet.PhotoUrl;

        if (photo is not null && photo.Length > 0)
        {
            var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp" };
            var ext = Path.GetExtension(photo.FileName).ToLowerInvariant();
            if (!allowedExtensions.Contains(ext) || photo.Length > 5 * 1024 * 1024)
            {
                SetToast("error", "Please upload a JPG, PNG, or WebP image under 5 MB.");
                return RedirectToAction(nameof(Index), new { petIndex, editPet = true });
            }

            var upload = await _mediaUpload.SaveImageAsync(photo);
            if (!upload.Succeeded || string.IsNullOrWhiteSpace(upload.Data))
            {
                SetToast("error", upload.ErrorMessage ?? "Photo upload failed.");
                return RedirectToAction(nameof(Index), new { petIndex, editPet = true });
            }

            newPhotoUrl = upload.Data;
            pet.PhotoUrl = newPhotoUrl;
        }

        var result = await _petService.UpdatePetAsync(CurrentUserId, pet);
        if (!result.Succeeded)
        {
            if (newPhotoUrl is not null)
                await _mediaUpload.DeleteImageIfLocalAsync(newPhotoUrl);

            SetToast("error", result.ErrorMessage ?? "Could not save pet details.");
            return RedirectToAction(nameof(Index), new { petIndex, editPet = true });
        }

        if (newPhotoUrl is not null)
            await _mediaUpload.DeleteImageIfLocalAsync(oldPhotoUrl);

        SetToast("success", "Pet passport details saved!");
        return RedirectToAction(nameof(Index), new { petIndex });
    }

    /// <summary>POST /Passport/UploadPhoto — Uploads a new pet photo and removes the old local file.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadPhoto(
        long petId,
        int petIndex,
        IFormFile? photo,
        PetPassport petDetails)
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
        petDetails.Id = petId;
        petDetails.PhotoUrl = upload.Data;

        var update = await _petService.UpdatePetAsync(CurrentUserId, petDetails);
        if (!update.Succeeded)
        {
            await _mediaUpload.DeleteImageIfLocalAsync(upload.Data);
            SetToast("error", update.ErrorMessage ?? "Could not save pet details.");
            return RedirectToAction(nameof(Index), new { petIndex, editPet = true });
        }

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
