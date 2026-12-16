using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PetKoYan.Models;
using PetKoYan.Models.ViewModels;
using PetKoYan.Services;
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

    /// <summary>GET /Passport?petIndex=0&amp;editPet=false&amp;editRecordId=123</summary>
    [HttpGet]
    public async Task<IActionResult> Index(int petIndex = 0, bool editPet = false, bool editHealth = false, long? editRecordId = null)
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
            IsEditingHealth = editHealth || editRecordId.HasValue,
            HealthCard = new HealthRecordCardViewModel
            {
                PetId = activePet.Id,
                ActivePetIndex = safeIndex,
                PetName = activePet.Name,
                PetAnimalType = activePet.AnimalType,
                PetBirthday = activePet.Birthday,
                Records = activePet.HealthRecords,
                Editable = true,
                IsEditing = editHealth,
                EditingRecordId = editRecordId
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

    /// <summary>POST /Passport/AddHealthRecord — Appends a new blank health/vaccination record and opens only that record for editing.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddHealthRecord(long petId, int petIndex = 0)
    {
        var result = await _petService.AddHealthRecordAsync(CurrentUserId, petId, new HealthRecord
        {
            Name = "New health record",
            Status = HealthRecordStatus.Upcoming
        });

        if (!result.Succeeded || result.Data is null)
        {
            SetToast("error", result.ErrorMessage ?? "Could not add health record.");
            return RedirectToAction(nameof(Index), new { petIndex });
        }

        return Redirect(Url.Action(nameof(Index), new { petIndex, editRecordId = result.Data.Id }) + "#health-record");
    }

    /// <summary>POST /Passport/UpdateSingleHealthRecord — Saves edits for a single health/vaccination record.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateSingleHealthRecord(int petIndex, HealthRecordEditItem record)
    {
        DateOnly? parsedDate = null;
        if (!string.IsNullOrWhiteSpace(record.AppointmentDate) &&
            DateOnly.TryParse(record.AppointmentDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
        {
            parsedDate = d;
        }

        var result = await _petService.UpdateHealthRecordAsync(CurrentUserId, new HealthRecord
        {
            Id = record.Id,
            Name = record.Name,
            AppointmentDate = parsedDate,
            Provider = record.Provider,
            VeterinarianName = record.VeterinarianName,
            Status = record.Status,
            Notes = record.Notes
        });

        if (!result.Succeeded)
        {
            SetToast("error", result.ErrorMessage ?? "Could not save health record.");
            return Redirect(Url.Action(nameof(Index), new { petIndex, editRecordId = record.Id }) + "#health-record");
        }

        SetToast("success", "Health record saved!");
        return Redirect(Url.Action(nameof(Index), new { petIndex }) + "#health-record");
    }

    /// <summary>POST /Passport/UpdateHealthRecords — Saves all inline health record edits at once (legacy fallback).</summary>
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
                    VeterinarianName = item.VeterinarianName,
                    Status = item.Status,
                    Notes = item.Notes
                });
            }
        }

        SetToast("success", "Health records saved!");
        return Redirect(Url.Action(nameof(Index), new { petIndex }) + "#health-record");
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

        return Redirect(Url.Action(nameof(Index), new { petIndex }) + "#health-record");
    }

    /// <summary>
    /// POST /Passport/UploadSticker — Uploads a scanned or cropped vaccine sticker photo for a health record.
    /// Supports both standard form POSTs and AJAX fetch uploads from the Sticker Studio cropper.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadSticker(
        long recordId,
        int petIndex,
        IFormFile? stickerPhoto,
        bool returnToEdit = true)
    {
        var isAjax = string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

        if (stickerPhoto is null || stickerPhoto.Length == 0)
        {
            if (isAjax) return BadRequest(new { ok = false, error = "Please scan or pick a vaccine sticker image." });
            SetToast("error", "Please scan or pick a vaccine sticker image.");
            return RedirectToAction(nameof(Index), new { petIndex, editHealth = returnToEdit });
        }

        var upload = await _mediaUpload.SaveImageAsync(stickerPhoto);
        if (!upload.Succeeded || string.IsNullOrWhiteSpace(upload.Data))
        {
            if (isAjax) return BadRequest(new { ok = false, error = upload.ErrorMessage ?? "Sticker photo upload failed." });
            SetToast("error", upload.ErrorMessage ?? "Sticker photo upload failed.");
            return RedirectToAction(nameof(Index), new { petIndex, editHealth = returnToEdit });
        }

        var updated = await _petService.UpdateHealthRecordStickerAsync(CurrentUserId, recordId, upload.Data);
        if (!updated.Succeeded)
        {
            await _mediaUpload.DeleteImageIfLocalAsync(upload.Data);
            if (isAjax) return BadRequest(new { ok = false, error = updated.ErrorMessage ?? "Could not attach sticker photo." });
            SetToast("error", updated.ErrorMessage ?? "Could not attach sticker photo.");
            return RedirectToAction(nameof(Index), new { petIndex, editHealth = returnToEdit });
        }

        if (!string.IsNullOrWhiteSpace(updated.Data))
        {
            await _mediaUpload.DeleteImageIfLocalAsync(updated.Data);
        }

        SetToast("success", "Vaccine sticker saved!");
        if (isAjax)
        {
            return Ok(new { ok = true, stickerUrl = upload.Data });
        }

        return RedirectToAction(nameof(Index), new { petIndex, editHealth = returnToEdit });
    }

    /// <summary>
    /// POST /Passport/RemoveSticker — Detaches and deletes the local vaccine sticker photo from a health record.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveSticker(long recordId, int petIndex = 0, bool returnToEdit = true)
    {
        var updated = await _petService.UpdateHealthRecordStickerAsync(CurrentUserId, recordId, string.Empty);
        if (!updated.Succeeded)
        {
            SetToast("error", updated.ErrorMessage ?? "Could not remove sticker photo.");
            return RedirectToAction(nameof(Index), new { petIndex, editHealth = returnToEdit });
        }

        if (!string.IsNullOrWhiteSpace(updated.Data))
        {
            await _mediaUpload.DeleteImageIfLocalAsync(updated.Data);
        }

        SetToast("info", "Sticker photo removed.");
        return Redirect(Url.Action(nameof(Index), new { petIndex, editRecordId = returnToEdit ? recordId : (long?)null }) + "#health-record");
    }

    /// <summary>
    /// POST /Passport/ScheduleBooster — Creates an Upcoming booster health record based on a previous shot's
    /// date and age-aware interval (or user-adjusted date) so it appears on the Care Calendar and triggers alerts.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ScheduleBooster(
        long petId,
        int petIndex,
        string? boosterName,
        string? nextDueDate,
        string? intervalCode,
        string? baseDate,
        string? provider,
        string? veterinarianName)
    {
        var pets = await _petService.GetPetsForUserAsync(CurrentUserId);
        var pet = pets.FirstOrDefault(p => p.Id == petId);
        if (pet is null)
        {
            SetToast("error", "Pet passport not found.");
            return RedirectToAction(nameof(Index), new { petIndex });
        }

        DateOnly resolvedDate;
        if (!string.IsNullOrWhiteSpace(nextDueDate) &&
            DateOnly.TryParseExact(nextDueDate.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedNext))
        {
            resolvedDate = parsedNext;
        }
        else
        {
            var parsedBase = !string.IsNullOrWhiteSpace(baseDate) &&
                             DateOnly.TryParseExact(baseDate.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                ? d
                : DateOnly.FromDateTime(DateTime.Today);

            resolvedDate = string.IsNullOrWhiteSpace(intervalCode) || intervalCode == "auto"
                ? BoosterScheduleHelper.SuggestNextBooster(pet.AnimalType, pet.Birthday, boosterName, parsedBase).SuggestedDate
                : BoosterScheduleHelper.ApplyInterval(parsedBase, intervalCode);
        }

        var cleanName = string.IsNullOrWhiteSpace(boosterName) ? "Vaccine Booster" : boosterName.Trim();
        var result = await _petService.AddHealthRecordAsync(CurrentUserId, petId, new HealthRecord
        {
            Name = cleanName,
            AppointmentDate = resolvedDate,
            Provider = provider?.Trim() ?? string.Empty,
            VeterinarianName = veterinarianName?.Trim() ?? string.Empty,
            Status = HealthRecordStatus.Upcoming
        });

        if (!result.Succeeded)
        {
            SetToast("error", result.ErrorMessage ?? "Could not schedule booster shot.");
            return RedirectToAction(nameof(Index), new { petIndex });
        }

        SetToast("success", $"Scheduled \"{cleanName}\" for {resolvedDate:MMM dd, yyyy} and added it to your Care Calendar!");
        return Redirect(Url.Action(nameof(Index), new { petIndex }) + "#health-record");
    }

    /// <summary>
    /// GET /Passport/PrintHealthRecord?petIndex=0&amp;category=all&amp;status=all
    /// Renders a clean, printable Pet Vaccination &amp; Health Record document that users can save directly as a PDF.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> PrintHealthRecord(int petIndex = 0, string? category = "all", string? status = "all")
    {
        var user = await _authService.GetByIdAsync(CurrentUserId);
        if (user is null) return RedirectToAction("Index", "Auth");

        var pets = await _petService.GetPetsForUserAsync(CurrentUserId);
        var safeIndex = Math.Clamp(petIndex, 0, Math.Max(0, pets.Count - 1));
        var activePet = pets[safeIndex];

        var normCategory = (category ?? "all").Trim().ToLowerInvariant();
        var normStatus = (status ?? "all").Trim().ToLowerInvariant();

        IEnumerable<HealthRecord> filtered = activePet.HealthRecords;
        if (normCategory is "vaccine" or "deworming" or "preventive" or "other")
        {
            filtered = filtered.Where(r => BoosterScheduleHelper.ClassifyRecordCategory(r.Name) == normCategory);
        }
        else
        {
            normCategory = "all";
        }

        if (normStatus is "completed" or "upcoming" or "overdue")
        {
            filtered = filtered.Where(r => r.EffectiveStatus.ToString().Equals(normStatus, StringComparison.OrdinalIgnoreCase));
        }
        else
        {
            normStatus = "all";
        }

        var catLabel = normCategory switch
        {
            "vaccine" => "Vaccines",
            "deworming" => "Deworming",
            "preventive" => "Preventives",
            "other" => "Checkups & Other",
            _ => "All categories"
        };

        var statLabel = normStatus switch
        {
            "completed" => "Past (Completed)",
            "upcoming" => "Upcoming",
            "overdue" => "Overdue",
            _ => "All statuses"
        };

        var passportHelper = new PassportViewModel { Pets = pets, ActivePetIndex = safeIndex };

        var vm = new PrintHealthRecordViewModel
        {
            Pet = activePet,
            ActivePetIndex = safeIndex,
            OwnerName = string.IsNullOrWhiteSpace(activePet.PetParent) ? user.OwnerName : activePet.PetParent,
            AgeDisplay = passportHelper.BirthdayWithAgeDisplay,
            CategoryFilter = normCategory,
            StatusFilter = normStatus,
            FilterSummary = normCategory == "all" && normStatus == "all"
                ? "Complete Health & Vaccination History"
                : $"{catLabel} · {statLabel}",
            Records = filtered
                .OrderByDescending(r => r.AppointmentDate ?? DateOnly.MinValue)
                .ThenByDescending(r => r.Id)
                .ToList(),
            GeneratedAt = DateTime.Now
        };

        return View(vm);
    }

    /// <summary>
    /// GET /Passport/DownloadCalendarEvent?recordId=123 — Exports an upcoming vaccination/appointment as an
    /// .ics calendar file with 1-day-before and morning-of reminders for Google/Apple/Outlook Calendar.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> DownloadCalendarEvent(long recordId)
    {
        var record = await _petService.GetHealthRecordForUserAsync(CurrentUserId, recordId);
        if (record is null || !record.AppointmentDate.HasValue)
        {
            SetToast("error", "Appointment date not found for calendar export.");
            return RedirectToAction(nameof(Index));
        }

        var petName = string.IsNullOrWhiteSpace(record.Pet?.Name) ? "My Pet" : record.Pet.Name.Trim();
        var date = record.AppointmentDate.Value;
        var nextDay = date.AddDays(1);
        var uid = $"petkoyan-hr-{record.Id}@petkoyan.local";
        var dtStamp = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

        static string EscapeIcs(string value) =>
            (value ?? string.Empty)
                .Replace("\\", "\\\\")
                .Replace(";", "\\;")
                .Replace(",", "\\,")
                .Replace("\r\n", "\\n")
                .Replace("\n", "\\n");

        var summary = EscapeIcs($"{petName} — {record.Name}");
        var location = EscapeIcs(record.Provider);
        var description = EscapeIcs(
            string.IsNullOrWhiteSpace(record.Provider)
                ? $"PetKo'Yan! vaccination/health reminder for {petName}."
                : $"PetKo'Yan! vaccination/health reminder for {petName} at {record.Provider}.");

        var sb = new StringBuilder();
        sb.AppendLine("BEGIN:VCALENDAR");
        sb.AppendLine("VERSION:2.0");
        sb.AppendLine("PRODID:-//PetKoYan//Pet Health Calendar//EN");
        sb.AppendLine("CALSCALE:GREGORIAN");
        sb.AppendLine("METHOD:PUBLISH");
        sb.AppendLine("BEGIN:VEVENT");
        sb.AppendLine($"UID:{uid}");
        sb.AppendLine($"DTSTAMP:{dtStamp}");
        sb.AppendLine($"DTSTART;VALUE=DATE:{date:yyyyMMdd}");
        sb.AppendLine($"DTEND;VALUE=DATE:{nextDay:yyyyMMdd}");
        sb.AppendLine($"SUMMARY:{summary}");
        if (!string.IsNullOrWhiteSpace(location))
        {
            sb.AppendLine($"LOCATION:{location}");
        }
        sb.AppendLine($"DESCRIPTION:{description}");
        sb.AppendLine("BEGIN:VALARM");
        sb.AppendLine("TRIGGER:-P1D");
        sb.AppendLine("ACTION:DISPLAY");
        sb.AppendLine($"DESCRIPTION:Tomorrow: {summary}");
        sb.AppendLine("END:VALARM");
        sb.AppendLine("BEGIN:VALARM");
        sb.AppendLine("TRIGGER:PT9H");
        sb.AppendLine("ACTION:DISPLAY");
        sb.AppendLine($"DESCRIPTION:Today: {summary}");
        sb.AppendLine("END:VALARM");
        sb.AppendLine("END:VEVENT");
        sb.AppendLine("END:VCALENDAR");

        var safeFileName = $"petkoyan-{record.Id}-{date:yyyyMMdd}.ics";
        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/calendar; charset=utf-8", safeFileName);
    }
}
